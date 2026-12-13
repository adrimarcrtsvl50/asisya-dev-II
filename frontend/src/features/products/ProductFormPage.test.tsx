import { screen, waitFor } from "@testing-library/react";
import { http, HttpResponse } from "msw";
import { describe, expect, it } from "vitest";
import { renderApp, signIn } from "../../test/render";
import { api, CLOUD_ID, detail, PRODUCT_ID, server, SERVERS_ID, SUPPLIER_ID } from "../../test/server";

type User = ReturnType<typeof renderApp>["user"];

async function fillValidProduct(user: User) {
  await screen.findByRole("option", { name: "CLOUD" });
  await user.type(screen.getByLabelText("Nombre"), "Atlas bogota-7");
  await user.clear(screen.getByLabelText("Cantidad por unidad"));
  await user.type(screen.getByLabelText("Cantidad por unidad"), "1 instancia / hora");
  await user.selectOptions(screen.getByLabelText("Categoría"), CLOUD_ID);
  await user.selectOptions(screen.getByLabelText("Proveedor"), SUPPLIER_ID);
  await user.clear(screen.getByLabelText("Precio"));
  await user.type(screen.getByLabelText("Precio"), "19.5");
  await user.clear(screen.getByLabelText("Stock"));
  await user.type(screen.getByLabelText("Stock"), "12");
}

function openNew(role = "Admin") {
  signIn(role);
  return renderApp("/productos/nuevo");
}

function openEdit(role = "Admin") {
  signIn(role);
  return renderApp(`/productos/${PRODUCT_ID}/editar`);
}

function openDetail(role: string) {
  signIn(role);
  return renderApp(`/productos/${PRODUCT_ID}`);
}

describe("formulario de alta", () => {
  it("valida cada campo antes de enviar nada a la API", async () => {
    let posted = false;
    server.use(
      http.post(api("/Products"), () => {
        posted = true;
        return HttpResponse.json(detail(), { status: 201 });
      })
    );
    const { user } = openNew();
    await screen.findByRole("heading", { name: "Nuevo producto" });
    await user.clear(screen.getByLabelText("Cantidad por unidad"));
    await user.clear(screen.getByLabelText("Precio"));
    await user.clear(screen.getByLabelText("Stock"));
    await user.type(screen.getByLabelText("Stock"), "-3");
    await user.clear(screen.getByLabelText("Punto de reorden"));
    await user.type(screen.getByLabelText("Punto de reorden"), "1.5");
    await user.click(screen.getByRole("button", { name: "Guardar" }));
    expect(await screen.findByText("El nombre debe tener al menos 2 caracteres.")).toBeInTheDocument();
    expect(screen.getByText("Indica la cantidad por unidad.")).toBeInTheDocument();
    expect(screen.getByText("Selecciona una categoría.")).toBeInTheDocument();
    expect(screen.getByText("Selecciona un proveedor.")).toBeInTheDocument();
    expect(screen.getByText("El precio es obligatorio.")).toBeInTheDocument();
    expect(screen.getByText("El stock no puede ser negativo.")).toBeInTheDocument();
    expect(screen.getByText("El punto de reorden debe ser un número entero.")).toBeInTheDocument();
    expect(posted).toBe(false);
  });

  it("rechaza una cantidad por unidad negativa", async () => {
    const { user } = openNew();
    await fillValidProduct(user);
    await user.clear(screen.getByLabelText("Cantidad por unidad"));
    await user.type(screen.getByLabelText("Cantidad por unidad"), "-1102 unidad");
    await user.click(screen.getByRole("button", { name: "Guardar" }));
    expect(await screen.findByText("La cantidad por unidad no puede ser negativa.")).toBeInTheDocument();
  });

  it("rechaza un precio negativo", async () => {
    const { user } = openNew();
    await fillValidProduct(user);
    await user.clear(screen.getByLabelText("Precio"));
    await user.type(screen.getByLabelText("Precio"), "-1");
    await user.click(screen.getByRole("button", { name: "Guardar" }));
    expect(await screen.findByText("El precio no puede ser negativo.")).toBeInTheDocument();
  });

  it("crea el producto con los datos del formulario y abre su ficha", async () => {
    let received: unknown;
    server.use(
      http.post(api("/Products"), async ({ request }) => {
        received = await request.json();
        return HttpResponse.json(detail({ productName: "Atlas bogota-7" }), { status: 201 });
      }),
      http.get(api("/Products/:id"), () => HttpResponse.json(detail({ productName: "Atlas bogota-7" })))
    );
    const { user, router } = openNew("Editor");
    await fillValidProduct(user);
    await user.click(screen.getByLabelText("Descontinuado"));
    await user.click(screen.getByRole("button", { name: "Guardar" }));
    expect(await screen.findByRole("heading", { name: "Atlas bogota-7" })).toBeInTheDocument();
    expect(router.state.location.pathname).toBe(`/productos/${PRODUCT_ID}`);
    expect(received).toEqual({
      productName: "Atlas bogota-7",
      supplierId: SUPPLIER_ID,
      categoryId: CLOUD_ID,
      quantityPerUnit: "1 instancia / hora",
      unitPrice: 19.5,
      unitsInStock: 12,
      unitsOnOrder: 0,
      reorderLevel: 0,
      discontinued: true
    });
  });

  it("muestra los errores de validación que devuelve la API", async () => {
    server.use(
      http.post(api("/Products"), () =>
        HttpResponse.json({ status: 400, errors: { categoryId: ["La categoría no existe."] } }, { status: 400 })
      )
    );
    const { user } = openNew();
    await fillValidProduct(user);
    await user.click(screen.getByRole("button", { name: "Guardar" }));
    expect(await screen.findByText("La categoría no existe.")).toBeInTheDocument();
  });
});

describe("formulario de edición", () => {
  it("carga los valores actuales y guarda enviando la versión leída en If-Match", async () => {
    let ifMatch: string | null = null;
    let received: { productName?: string } = {};
    server.use(
      http.put(api("/Products/:id"), async ({ request }) => {
        ifMatch = request.headers.get("If-Match");
        received = (await request.json()) as { productName?: string };
        return HttpResponse.json(detail({ productName: "ProLiant renovado" }));
      })
    );
    const { user, router } = openEdit();
    const name = await screen.findByDisplayValue("ProLiant bogota-1");
    expect(screen.getByRole("heading", { name: "Editar producto" })).toBeInTheDocument();
    expect(screen.getByLabelText("Precio")).toHaveValue(3450);
    await waitFor(() => expect(screen.getByLabelText("Categoría")).toHaveValue(SERVERS_ID));
    await user.clear(name);
    await user.type(name, "ProLiant renovado");
    await user.click(screen.getByRole("button", { name: "Guardar" }));
    await waitFor(() => expect(router.state.location.pathname).toBe(`/productos/${PRODUCT_ID}`));
    expect(ifMatch).toBe('"712"');
    expect(received.productName).toBe("ProLiant renovado");
  });

  it("avisa si otra persona cambió el producto y permite recargar la última versión", async () => {
    let version = 712;
    server.use(
      http.get(api("/Products/:id"), () =>
        HttpResponse.json(
          detail({ productName: version === 712 ? "ProLiant bogota-1" : "Cambiado por otra persona" }),
          { headers: { ETag: `"${version}"` } }
        )
      ),
      http.put(api("/Products/:id"), () => {
        version = 713;
        return HttpResponse.json({ status: 412, detail: "El producto cambió." }, { status: 412 });
      })
    );
    const { user } = openEdit();
    await screen.findByDisplayValue("ProLiant bogota-1");
    await user.click(screen.getByRole("button", { name: "Guardar" }));
    expect(await screen.findByRole("alert")).toHaveTextContent(
      "Otra persona modificó este registro. Recarga para ver la última versión."
    );
    await user.click(screen.getByRole("button", { name: "Recargar" }));
    expect(await screen.findByDisplayValue("Cambiado por otra persona")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Recargar" })).not.toBeInTheDocument();
  });

  it("muestra el error cuando el producto no existe", async () => {
    server.use(
      http.get(api("/Products/:id"), () => HttpResponse.json({ detail: "El producto no existe." }, { status: 404 }))
    );
    openEdit();
    expect(await screen.findByRole("alert")).toHaveTextContent("El producto no existe.");
  });
});

describe("ficha del producto", () => {
  it("muestra los datos y la foto de la categoría", async () => {
    openDetail("Reader");
    expect(await screen.findByRole("heading", { name: "ProLiant bogota-1" })).toBeInTheDocument();
    expect(screen.getByRole("img", { name: "Foto de la categoría SERVIDORES" })).toHaveAttribute(
      "src",
      "data:image/svg+xml;base64,PHN2Zy8+"
    );
    expect(screen.getByText("1U rack · Andes Rack")).toBeInTheDocument();
    expect(screen.getByText("Activo")).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Editar" })).not.toBeInTheDocument();
  });

  it("ofrece editar a quien puede escribir y avisa si el producto no existe", async () => {
    const found = openDetail("Editor");
    expect(await screen.findByRole("link", { name: "Editar" })).toHaveAttribute(
      "href",
      `/productos/${PRODUCT_ID}/editar`
    );
    found.unmount();
    server.use(
      http.get(api("/Products/:id"), () => HttpResponse.json({ detail: "El producto no existe." }, { status: 404 }))
    );
    openDetail("Editor");
    expect(await screen.findByRole("alert")).toHaveTextContent("El producto no existe.");
  });
});
