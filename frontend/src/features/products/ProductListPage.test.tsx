import { screen, waitFor, within } from "@testing-library/react";
import { http, HttpResponse } from "msw";
import { describe, expect, it } from "vitest";
import { renderApp, signIn } from "../../test/render";
import { api, CLOUD_ID, page, product, PRODUCT_ID, server } from "../../test/server";

/** Registra los parámetros de cada consulta al listado y responde con la página indicada. */
function trackListRequests(respond: (params: URLSearchParams) => ReturnType<typeof page>) {
  const requests: URLSearchParams[] = [];
  server.use(
    http.get(api("/Products"), ({ request }) => {
      const params = new URL(request.url).searchParams;
      requests.push(params);
      return HttpResponse.json(respond(params));
    })
  );
  return requests;
}

function openList(role = "Admin") {
  signIn(role);
  return renderApp("/productos");
}

describe("listado de productos", () => {
  it("muestra los productos con su categoría, proveedor, precio, stock y estado", async () => {
    server.use(
      http.get(api("/Products"), () =>
        HttpResponse.json(
          page([
            product(),
            product({ productId: "2", productName: "Atlas madrid-2", categoryName: "CLOUD", discontinued: true })
          ])
        )
      )
    );
    openList();
    const row = (await screen.findByText("ProLiant bogota-1")).closest("tr")!;
    for (const text of ["SERVIDORES", "Andes Rack", "1U rack", "25", "Activo"]) {
      expect(within(row).getByText(text)).toBeInTheDocument();
    }
    expect(within(screen.getByText("Atlas madrid-2").closest("tr")!).getByText("Descontinuado")).toBeInTheDocument();
    expect(screen.getByText(/2 registros — página 1 de 1/)).toBeInTheDocument();
  });

  it("escribe el total en singular y con separador de miles", async () => {
    server.use(http.get(api("/Products"), () => HttpResponse.json(page([product()], { totalCount: 1 }))));
    const single = openList("Reader");
    expect(await screen.findByText(/1 registro — página 1 de 1/)).toBeInTheDocument();
    single.unmount();
    server.use(
      http.get(api("/Products"), () => HttpResponse.json(page([product()], { totalCount: 203000, totalPages: 20300 })))
    );
    openList("Reader");
    expect(await screen.findByText(/203\.000 registros — página 1 de 20\.300/)).toBeInTheDocument();
  });

  it("resume activos y descontinuados con los totales de la API y el stock bajo solo de lo visible", async () => {
    server.use(
      http.get(api("/Products"), () =>
        HttpResponse.json(
          page([product({ unitsInStock: 3 })], {
            totalCount: 103048,
            totalPages: 10305,
            activeCount: 97000,
            discontinuedCount: 6048
          })
        )
      )
    );
    openList("Reader");
    const summary = await screen.findByRole("list", { name: "Resumen" });
    await waitFor(() => expect(summary).toHaveTextContent("Total productos103.048Según los filtros"));
    expect(summary).toHaveTextContent("Activos97.000Según los filtros");
    expect(summary).toHaveTextContent("Descontinuados6.048Según los filtros");
    expect(summary).toHaveTextContent("Stock bajo1Solo esta página");
  });

  it("cuenta el stock bajo sobre todos los productos filtrados cuando la API lo informa", async () => {
    server.use(
      http.get(api("/Products"), () =>
        HttpResponse.json(
          page([product()], { totalCount: 103048, activeCount: 97000, discontinuedCount: 6048, lowStockCount: 4521 })
        )
      )
    );
    openList("Reader");
    const summary = await screen.findByRole("list", { name: "Resumen" });
    await waitFor(() => expect(summary).toHaveTextContent("Stock bajo4.521Según los filtros"));
    expect(screen.getByTitle("Productos con existencias iguales o menores a su punto de reorden.")).toBeInTheDocument();
  });

  it("pide la primera página ordenada por nombre y avanza de página", async () => {
    const requests = trackListRequests((params) =>
      page([product({ productName: `Producto de la página ${params.get("page")}` })], {
        page: Number(params.get("page")),
        totalCount: 25,
        totalPages: 3
      })
    );
    const { user } = openList();
    await screen.findByText("Producto de la página 1");
    expect(Object.fromEntries(requests[0]!)).toEqual({
      page: "1",
      pageSize: "10",
      sortBy: "name",
      descending: "false"
    });
    expect(screen.getByRole("button", { name: "Página anterior" })).toBeDisabled();
    await user.click(screen.getByRole("button", { name: "Página siguiente" }));
    expect(await screen.findByText("Producto de la página 2")).toBeInTheDocument();
    await user.click(screen.getByRole("button", { name: "Última página" }));
    expect(await screen.findByText("Producto de la página 3")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Página siguiente" })).toBeDisabled();
    await user.click(screen.getByRole("button", { name: "Primera página" }));
    expect(await screen.findByText("Producto de la página 1")).toBeInTheDocument();
  });

  it("busca, filtra y cambia el tamaño de página volviendo siempre a la primera", async () => {
    const requests = trackListRequests(() => page([product()], { totalCount: 40, totalPages: 4 }));
    const { user } = openList();
    await screen.findByText("ProLiant bogota-1");
    const last = () => Object.fromEntries(requests.at(-1)!);
    await user.click(screen.getByRole("button", { name: "Página siguiente" }));
    await waitFor(() => expect(last().page).toBe("2"));
    await user.type(screen.getByLabelText("Buscar"), "  atlas  ");
    await user.click(screen.getByRole("button", { name: "Buscar" }));
    await waitFor(() => expect(last()).toMatchObject({ search: "atlas", page: "1" }));
    await screen.findByRole("option", { name: "CLOUD" });
    await user.selectOptions(screen.getByLabelText("Categoría"), CLOUD_ID);
    await waitFor(() => expect(last()).toMatchObject({ categoryId: CLOUD_ID, search: "atlas", page: "1" }));
    await user.selectOptions(screen.getByLabelText("Estado"), "true");
    await waitFor(() => expect(last().discontinued).toBe("true"));
    await user.selectOptions(screen.getByLabelText("Registros por página"), "50");
    await waitFor(() => expect(last()).toMatchObject({ pageSize: "50", page: "1" }));
  });

  it("no consulta con menos de tres letras o números seguidos y lo explica", async () => {
    const requests = trackListRequests(() => page([product()]));
    const { user } = openList("Reader");
    await screen.findByText("ProLiant bogota-1");
    const hint = "Escribe al menos 3 letras o números seguidos para buscar.";
    for (const text of ["1U", "a-b", "%%%"]) {
      await user.clear(screen.getByLabelText("Buscar"));
      await user.type(screen.getByLabelText("Buscar"), text);
      await user.click(screen.getByRole("button", { name: "Buscar" }));
      expect(await screen.findByText(hint)).toBeInTheDocument();
    }
    expect(requests).toHaveLength(1);
    await user.clear(screen.getByLabelText("Buscar"));
    await user.type(screen.getByLabelText("Buscar"), "señal");
    await user.click(screen.getByRole("button", { name: "Buscar" }));
    await waitFor(() => expect(requests.at(-1)!.get("search")).toBe("señal"));
    expect(screen.queryByText(hint)).not.toBeInTheDocument();
  });

  it("avisa cuando no hay resultados y cuando la consulta falla", async () => {
    server.use(http.get(api("/Products"), () => HttpResponse.json(page([]))));
    const empty = openList();
    expect(await screen.findByText("No hay productos con esos filtros.")).toBeInTheDocument();
    empty.unmount();
    server.use(
      http.get(api("/Products"), () => HttpResponse.json({ detail: "Ocurrió un error inesperado." }, { status: 500 }))
    );
    openList();
    expect(await screen.findByRole("alert")).toHaveTextContent("Ocurrió un error inesperado.");
  });

  it("abre la ficha con la foto de la categoría y la cierra", async () => {
    const { user } = openList("Reader");
    await user.click(await screen.findByRole("button", { name: "Ver" }));
    const dialog = await screen.findByRole("dialog");
    const picture = await within(dialog).findByRole("img", { name: "Foto de la categoría SERVIDORES" });
    expect(picture).toHaveAttribute("src", "data:image/svg+xml;base64,PHN2Zy8+");
    expect(within(dialog).getByRole("heading", { name: "ProLiant bogota-1" })).toBeInTheDocument();
    await user.keyboard("{Escape}");
    await waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument());
  });

  it("elimina un producto tras confirmar y recarga el listado", async () => {
    let deleted = "";
    let remaining = [product()];
    server.use(
      http.get(api("/Products"), () => HttpResponse.json(page(remaining))),
      http.delete(api("/Products/:id"), ({ params }) => {
        deleted = String(params.id);
        remaining = [];
        return new HttpResponse(null, { status: 204 });
      })
    );
    const { user } = openList("Editor");
    await user.click(await screen.findByRole("button", { name: "Eliminar" }));
    const dialog = screen.getByRole("dialog");
    expect(dialog).toHaveTextContent("¿Eliminar ProLiant bogota-1? Esta acción no se puede deshacer.");
    await user.click(within(dialog).getByRole("button", { name: "Eliminar" }));
    expect(await screen.findByText("No hay productos con esos filtros.")).toBeInTheDocument();
    expect(deleted).toBe(PRODUCT_ID);
  });

  it("cancela la eliminación sin llamar a la API y muestra el error si la API la rechaza", async () => {
    let calls = 0;
    server.use(
      http.delete(api("/Products/:id"), () => {
        calls++;
        return HttpResponse.json({ detail: "El producto tiene pedidos asociados." }, { status: 409 });
      })
    );
    const { user } = openList();
    await user.click(await screen.findByRole("button", { name: "Eliminar" }));
    await user.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Cancelar" }));
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
    expect(calls).toBe(0);
    await user.click(screen.getByRole("button", { name: "Eliminar" }));
    await user.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Eliminar" }));
    expect(await screen.findByRole("alert")).toHaveTextContent("El producto tiene pedidos asociados.");
    expect(calls).toBe(1);
  });

  it("no ofrece acciones de escritura ni de carga a un lector", async () => {
    openList("Reader");
    await screen.findByText("ProLiant bogota-1");
    expect(screen.getByRole("button", { name: "Ver" })).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Editar" })).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Eliminar" })).not.toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Crear producto" })).not.toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Carga masiva" })).not.toBeInTheDocument();
  });

  it("ofrece crear, editar, eliminar y cargar a un administrador", async () => {
    openList();
    await screen.findByText("ProLiant bogota-1");
    expect(screen.getByRole("link", { name: "Editar" })).toHaveAttribute("href", `/productos/${PRODUCT_ID}/editar`);
    expect(screen.getByRole("button", { name: "Eliminar" })).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Crear producto" })).toHaveAttribute("href", "/productos/nuevo");
    expect(screen.getAllByRole("link", { name: "Carga masiva" })).not.toHaveLength(0);
  });
});
