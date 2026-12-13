import { useEffect, useState } from "react";
import { Link } from "react-router-dom";
import { useAuth } from "../../auth/authContext";
import type { BulkJob, BulkMode, BulkResult } from "../../services/types";
import { Breadcrumb } from "../../shared/Breadcrumb";
import { isCancelled, problemMessage } from "../../shared/format";
import { DEFAULT_CATEGORIES, productService } from "./productService";

const POLL_INTERVAL_MS = 1500;
const MAX_PRODUCTS = 100_000;
const descriptions: Record<string, string> = { SERVIDORES: "Infraestructura física", CLOUD: "Servicios elásticos" };

const isFinished = (job: BulkJob | null): boolean => job?.status === "Completed" || job?.status === "Failed";

function resultMessage(result: BulkResult, job: BulkJob | null): string {
  if (!result.jobId) {
    return `Se generaron ${result.insertedCount.toLocaleString("es-CO")} productos en ${result.elapsedMilliseconds.toLocaleString("es-CO")} ms.`;
  }
  if (job?.status === "Failed") return job.error ?? "No se pudo completar la carga.";
  if (job?.status === "Completed") {
    return `Se generaron ${job.insertedCount.toLocaleString("es-CO")} productos en segundo plano.`;
  }
  const progress = job?.status === "Running" ? "en curso" : "en cola";
  return `Carga en segundo plano de ${result.requestedCount.toLocaleString("es-CO")} productos: ${progress}.`;
}

export function BulkLoadPage() {
  const { can } = useAuth();
  const [count, setCount] = useState(1000);
  const [mode, setMode] = useState<BulkMode>("sync");
  const [result, setResult] = useState<BulkResult | null>(null);
  const [job, setJob] = useState<BulkJob | null>(null);
  const [error, setError] = useState("");
  const [note, setNote] = useState("");
  const [pending, setPending] = useState(false);
  const jobId = result?.jobId ?? null;
  const finished = result !== null && (jobId === null || isFinished(job));
  const failed = job?.status === "Failed";
  const validCount = Number.isInteger(count) && count >= 1 && count <= MAX_PRODUCTS;

  // Mientras el trabajo siga en cola o en curso, se consulta su estado cada cierto tiempo.
  useEffect(() => {
    if (!jobId) return;
    const controller = new AbortController();
    const timer = window.setInterval(() => {
      productService
        .job(jobId, controller.signal)
        .then((state) => {
          setJob(state);
          if (isFinished(state)) window.clearInterval(timer);
        })
        .catch((reason: unknown) => {
          if (!isCancelled(reason)) {
            setError(problemMessage(reason));
            window.clearInterval(timer);
          }
        });
    }, POLL_INTERVAL_MS);
    return () => {
      window.clearInterval(timer);
      controller.abort();
    };
  }, [jobId]);

  async function ensureCategories() {
    setError("");
    setNote("");
    try {
      const existing = new Set((await productService.categories()).map((category) => category.name.toUpperCase()));
      const missing = DEFAULT_CATEGORIES.filter((name) => !existing.has(name));
      await Promise.all(missing.map((name) => productService.createCategory(name, descriptions[name] ?? name)));
      setNote("Las categorías SERVIDORES y CLOUD ya están listas.");
    } catch (reason: unknown) {
      setError(problemMessage(reason));
    }
  }

  async function submit() {
    setPending(true);
    setError("");
    setResult(null);
    setJob(null);
    try {
      setResult(await productService.generate(count, mode));
    } catch (reason: unknown) {
      setError(problemMessage(reason));
    } finally {
      setPending(false);
    }
  }

  return (
    <section className="center-sheet">
      <Breadcrumb items={[{ label: "Inventario" }, { label: "Carga masiva" }]} />
      <h2>Carga masiva</h2>
      <p className="lead">Genera productos de ejemplo y repártelos entre SERVIDORES y CLOUD.</p>
      <div className="card stack bulk-card">
        {can("catalog.write") ? (
          <div className="bulk-setup">
            <p>Los productos se reparten entre las categorías SERVIDORES y CLOUD. Créalas si aún no existen.</p>
            <button type="button" className="ghost" onClick={() => void ensureCategories()}>
              Crear SERVIDORES y CLOUD
            </button>
          </div>
        ) : null}
        {note ? <output className="ok">{note}</output> : null}
        <label>
          <span>Cantidad</span>
          <input
            type="number"
            min={1}
            max={MAX_PRODUCTS}
            value={Number.isNaN(count) ? "" : count}
            onChange={(event) => setCount(event.target.valueAsNumber)}
          />
          {validCount ? null : (
            <small role="alert">La cantidad debe estar entre 1 y {MAX_PRODUCTS.toLocaleString("es-CO")}.</small>
          )}
        </label>
        <label>
          <span>Cómo generarlo</span>
          <select value={mode} onChange={(event) => setMode(event.target.value as BulkMode)}>
            <option value="sync">Esperar el resultado</option>
            <option value="async">En segundo plano</option>
          </select>
        </label>
        <button type="button" onClick={() => void submit()} disabled={pending || !validCount}>
          {pending ? "Generando..." : "Generar productos"}
        </button>
        {error ? (
          <p className="error" role="alert">
            {error}
          </p>
        ) : null}
        {result ? <output className={failed ? "error" : "ok"}>{resultMessage(result, job)}</output> : null}
        {finished && !failed ? (
          <Link className="button" to="/productos">
            Ver el listado
          </Link>
        ) : null}
      </div>
    </section>
  );
}
