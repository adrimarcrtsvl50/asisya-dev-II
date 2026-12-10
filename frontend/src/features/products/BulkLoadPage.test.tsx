import { screen, waitFor } from "@testing-library/react";
import { http, HttpResponse } from "msw";
import { describe, expect, it } from "vitest";
import type { BulkJob, BulkResult } from "../../services/types";
import { renderApp, signIn } from "../../test/render";
import { api, categories, server } from "../../test/server";

const JOB_ID = "7a298f58-fff8-4209-9d94-ef11f8bffc7e";

function result(overrides: Partial<BulkResult> = {}): BulkResult {
  return {
    status: "Completed",
    requestedCount: 1000,
    insertedCount: 1000,
    elapsedMilliseconds: 52,
    strategy: "postgresql-binary-copy",
    jobId: null,
    ...overrides
  };
}

function job(overrides: Partial<BulkJob> = {}): BulkJob {
  return {
    id: JOB_ID,
    status: "Completed",
    requestedCount: 20000,
    insertedCount: 20000,
    elapsedMilliseconds: 700,
    error: null,
    ...overrides
  };
}

describe("carga masiva", () => {
  it("genera productos en SERVIDORES y CLOUD y muestra el resultado", async () => {
    signIn("Admin");
    let received: unknown;
    server.use(
      http.post(api("/Product"), async ({ request }) => {
        received = await request.json();
        return HttpResponse.json(result({ requestedCount: 5000, insertedCount: 5000 }));
      })
    );
    const { user } = renderApp("/productos/carga");
    const count = await screen.findByLabelText("Cantidad");

    await user.clear(count);
    await user.type(count, "5000");
    await user.click(screen.getByRole("button", { name: "Generar productos" }));

    expect(await screen.findByText(/Se generaron 5\.000 productos en 52 ms\./)).toBeInTheDocument();
    expect(received).toEqual({ count: 5000, categories: ["SERVIDORES", "CLOUD"], mode: "sync" });
    expect(screen.getByRole("link", { name: "Ver el listado" })).toHaveAttribute("href", "/productos");
  });

  it("no deja pedir cantidades fuera de 1 a 100.000", async () => {
    signIn("Admin");
    const { user } = renderApp("/productos/carga");
    const count = await screen.findByLabelText("Cantidad");

    await user.clear(count);
    await user.type(count, "100001");
    expect(screen.getByRole("alert")).toHaveTextContent("La cantidad debe estar entre 1 y 100.000.");
    expect(screen.getByRole("button", { name: "Generar productos" })).toBeDisabled();

    await user.clear(count);
    expect(screen.getByRole("button", { name: "Generar productos" })).toBeDisabled();

    await user.type(count, "100000");
    expect(screen.getByRole("button", { name: "Generar productos" })).toBeEnabled();
  });

  it("muestra el motivo cuando la API rechaza la carga", async () => {
    signIn("Admin");
    server.use(
      http.post(api("/Product"), () =>
        HttpResponse.json(
          { detail: "Crea primero las categorías SERVIDORES y CLOUD con POST /Category." },
          { status: 400 }
        )
      )
    );
    const { user } = renderApp("/productos/carga");

    await user.click(await screen.findByRole("button", { name: "Generar productos" }));

    expect(await screen.findByRole("alert")).toHaveTextContent("Crea primero las categorías SERVIDORES y CLOUD");
  });

  it("encola la carga en segundo plano y sigue el trabajo hasta que termina", async () => {
    signIn("Service");
    let polls = 0;
    server.use(
      http.post(api("/Product"), () =>
        HttpResponse.json(result({ status: "Queued", requestedCount: 20000, insertedCount: 0, jobId: JOB_ID }), {
          status: 202
        })
      ),
      http.get(api("/Product/jobs/:id"), () => {
        polls++;
        return HttpResponse.json(polls === 1 ? job({ status: "Running", insertedCount: 0 }) : job());
      })
    );
    const { user } = renderApp("/productos/carga");

    await user.selectOptions(await screen.findByLabelText("Cómo generarlo"), "async");
    await user.click(screen.getByRole("button", { name: "Generar productos" }));

    expect(await screen.findByText(/Carga en segundo plano de 20\.000 productos: en cola\./)).toBeInTheDocument();
    expect(await screen.findByText(/en curso\./, undefined, { timeout: 4000 })).toBeInTheDocument();
    expect(
      await screen.findByText(/Se generaron 20\.000 productos en segundo plano\./, undefined, { timeout: 4000 })
    ).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Ver el listado" })).toBeInTheDocument();
  }, 15_000);

  it("muestra el error de un trabajo que falla", async () => {
    signIn("Admin");
    server.use(
      http.post(api("/Product"), () =>
        HttpResponse.json(result({ status: "Queued", insertedCount: 0, jobId: JOB_ID }), { status: 202 })
      ),
      http.get(api("/Product/jobs/:id"), () =>
        HttpResponse.json(job({ status: "Failed", insertedCount: 0, error: "No hay proveedores registrados." }))
      )
    );
    const { user } = renderApp("/productos/carga");

    await user.selectOptions(await screen.findByLabelText("Cómo generarlo"), "async");
    await user.click(screen.getByRole("button", { name: "Generar productos" }));

    expect(
      await screen.findByText("No hay proveedores registrados.", undefined, { timeout: 4000 })
    ).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Ver el listado" })).not.toBeInTheDocument();
  }, 15_000);

  it("crea solo las categorías que faltan", async () => {
    signIn("Admin");
    const created: string[] = [];
    server.use(
      http.get(api("/Category"), () => HttpResponse.json(categories.filter((category) => category.name === "CLOUD"))),
      http.post(api("/Category"), async ({ request }) => {
        const body = (await request.json()) as { name: string };
        created.push(body.name);
        return HttpResponse.json({ ...categories[1], name: body.name }, { status: 201 });
      })
    );
    const { user } = renderApp("/productos/carga");

    await user.click(await screen.findByRole("button", { name: "Crear SERVIDORES y CLOUD" }));

    expect(await screen.findByText("Las categorías SERVIDORES y CLOUD ya están listas.")).toBeInTheDocument();
    expect(created).toEqual(["SERVIDORES"]);
  });

  it("no ofrece crear categorías a quien solo puede cargar", async () => {
    signIn("Service");

    renderApp("/productos/carga");
    await screen.findByRole("heading", { name: "Carga masiva" });

    await waitFor(() =>
      expect(screen.queryByRole("button", { name: "Crear SERVIDORES y CLOUD" })).not.toBeInTheDocument()
    );
  });
});
