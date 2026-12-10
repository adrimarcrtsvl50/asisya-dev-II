import { useEffect, useState } from "react";
import { Link } from "react-router-dom";
import { httpClient } from "../../api/httpClient";
import type { BulkJob, BulkResult } from "../../services/types";
import { problemMessage } from "../../shared/format";
import { productService } from "./productService";

function loadMessage(result: BulkResult, job: BulkJob | null) {
  const amount = (job ?? result).created.toLocaleString("es-CO");
  if (job?.status === "Failed") {
    return job.error || "No se pudo completar la carga.";
  }
  if (job && job.status !== "Completed") {
    return `Generando productos: ${amount} de ${job.quantity.toLocaleString("es-CO")}.`;
  }
  return `Se generaron ${amount} productos.`;
}

export function BulkLoadPage() {
  const [count, setCount] = useState(1000);
  const [mode, setMode] = useState("sync");
  const [result, setResult] = useState<BulkResult | null>(null);
  const [job, setJob] = useState<BulkJob | null>(null);
  const [error, setError] = useState("");
  const [pending, setPending] = useState(false);
  const [note, setNote] = useState("");

  useEffect(() => {
    const jobId = result?.jobId;
    if (!jobId) {
      return;
    }
    const timer = window.setInterval(() => {
      productService.bulkJob(jobId).then((jobState) => {
        setJob(jobState);
        if (jobState.status === "Completed" || jobState.status === "Failed") {
          window.clearInterval(timer);
        }
      }).catch((error: unknown) => setError(problemMessage(error)));
    }, 1500);
    return () => window.clearInterval(timer);
  }, [result?.jobId]);

  async function ensureCategories() {
    setError("");
    const names = new Set((await productService.categories()).map((category) => category.name.toUpperCase()));
    for (const name of ["SERVIDORES", "CLOUD"]) {
      if (!names.has(name)) {
        await httpClient.post("/Category", { name, description: name === "SERVIDORES" ? "Infraestructura física" : "Servicios elásticos" });
      }
    }
    setNote("Las categorías SERVIDORES y CLOUD ya están listas.");
  }

  async function submit() {
    setPending(true);
    setError("");
    setResult(null);
    setJob(null);
    try {
      setResult(await productService.bulk(count, mode));
    } catch (error: unknown) {
      setError(problemMessage(error));
    } finally {
      setPending(false);
    }
  }

  return (
    <section className="center-sheet">
      <p className="eyebrow">Inventario</p>
      <h2>Carga masiva</h2>
      <p className="lead">Genera productos de ejemplo y repártelos entre SERVIDORES y CLOUD.</p>
      <div className="card stack bulk-card">
        <button type="button" className="ghost" onClick={() => { void ensureCategories().catch((error: unknown) => setError(problemMessage(error))); }}>Crear SERVIDORES y CLOUD</button>
        {note ? <p className="ok">{note}</p> : null}
        <label><span>Cantidad</span><input type="number" min={1} max={100000} value={count} onChange={(event) => setCount(Number(event.target.value))} /></label>
        <label><span>Cómo generarlo</span><select value={mode} onChange={(event) => setMode(event.target.value)}><option value="sync">Esperar el resultado</option><option value="async">En segundo plano</option></select></label>
        <button type="button" onClick={() => { void submit(); }} disabled={pending}>{pending ? "Generando..." : "Generar productos"}</button>
        {error ? <p className="error">{error}</p> : null}
        {result ? <p className={job?.status === "Failed" ? "error" : "ok"}>{loadMessage(result, job)}</p> : null}
        {result && job?.status !== "Failed" && (!result.jobId || job?.status === "Completed") ? <Link className="button" to="/productos">Volver al listado</Link> : null}
      </div>
    </section>
  );
}
