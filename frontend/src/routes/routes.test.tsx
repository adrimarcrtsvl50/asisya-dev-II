import { screen, waitFor } from "@testing-library/react";
import { http, HttpResponse } from "msw";
import { describe, expect, it } from "vitest";
import { TOKEN_KEY } from "../services/session";
import { renderApp, signIn } from "../test/render";
import { api, server } from "../test/server";

describe("AuthGuard", () => {
  it("lleva al inicio de sesión a quien no tiene sesión", async () => {
    const { router } = renderApp("/productos");

    expect(await screen.findByRole("heading", { name: "Ingreso" })).toBeInTheDocument();
    expect(router.state.location.pathname).toBe("/login");
  });

  it("no deja pasar con un token vencido", async () => {
    signIn("Admin", "admin", -1000);

    const { router } = renderApp("/productos/nuevo");

    expect(await screen.findByRole("heading", { name: "Ingreso" })).toBeInTheDocument();
    expect(router.state.location.pathname).toBe("/login");
    expect(localStorage.getItem(TOKEN_KEY)).toBeNull();
  });

  it("muestra las rutas de productos a quien tiene sesión vigente", async () => {
    signIn("Reader", "lector");

    renderApp("/productos");

    expect(await screen.findByRole("heading", { name: "Productos" })).toBeInTheDocument();
    expect(await screen.findByText("ProLiant bogota-1")).toBeInTheDocument();
    expect(screen.getByText("lector · Reader")).toBeInTheDocument();
  });

  it("devuelve al inicio de sesión cuando la API rechaza el token", async () => {
    signIn("Admin");
    server.use(http.get(api("/Products"), () => new HttpResponse(null, { status: 401 })));

    const { router } = renderApp("/productos");

    expect(await screen.findByRole("heading", { name: "Ingreso" })).toBeInTheDocument();
    expect(router.state.location.pathname).toBe("/login");
  });

  it("cierra la sesión desde el botón y borra el token", async () => {
    signIn("Admin");
    const { user, router } = renderApp("/productos");

    await user.click(await screen.findByRole("button", { name: "Cerrar sesión" }));

    await waitFor(() => expect(router.state.location.pathname).toBe("/login"));
    expect(localStorage.getItem(TOKEN_KEY)).toBeNull();
  });

  it("envía las direcciones desconocidas al listado", async () => {
    signIn("Admin");

    const { router } = renderApp("/no-existe");

    expect(await screen.findByRole("heading", { name: "Productos" })).toBeInTheDocument();
    expect(router.state.location.pathname).toBe("/productos");
  });
});

describe("RoleGuard", () => {
  it.each(["/productos/nuevo", "/productos/carga", "/productos/0b0b3f6e-2b1f-4d0c-9f2a-1c2d3e4f5a6b/editar"])(
    "devuelve al lector al listado con un aviso al abrir %s",
    async (path) => {
      signIn("Reader");

      const { router } = renderApp(path);

      expect(await screen.findByText("Tu rol no permite esa acción.")).toBeInTheDocument();
      expect(router.state.location.pathname).toBe("/productos");
    }
  );

  it("retira el aviso cuando la persona sigue usando el listado", async () => {
    signIn("Reader");
    const { user } = renderApp("/productos/nuevo");
    expect(await screen.findByText("Tu rol no permite esa acción.")).toBeInTheDocument();

    await user.click(screen.getByRole("button", { name: "Buscar" }));

    await waitFor(() => expect(screen.queryByText("Tu rol no permite esa acción.")).not.toBeInTheDocument());
  });

  it("deja crear productos al editor pero no abrir la carga masiva", async () => {
    signIn("Editor");
    const form = renderApp("/productos/nuevo");
    expect(await screen.findByRole("heading", { name: "Nuevo producto" })).toBeInTheDocument();
    form.unmount();

    const { router } = renderApp("/productos/carga");
    expect(await screen.findByText("Tu rol no permite esa acción.")).toBeInTheDocument();
    expect(router.state.location.pathname).toBe("/productos");
  });

  it("deja abrir la carga masiva a la cuenta de servicio", async () => {
    signIn("Service");

    renderApp("/productos/carga");

    expect(await screen.findByRole("heading", { name: "Carga masiva" })).toBeInTheDocument();
  });
});

describe("menú según el rol", () => {
  it.each([
    ["Admin", true, true],
    ["Editor", true, false],
    ["Service", false, true],
    ["Reader", false, false]
  ])("el rol %s ve «Nuevo producto»=%s y «Carga masiva»=%s", async (role, canWrite, canLoad) => {
    signIn(role);

    renderApp("/productos");
    await screen.findByRole("heading", { name: "Productos" });
    const menu = screen.getByRole("navigation", { name: "Principal" });

    expect(menu.textContent?.includes("Nuevo producto")).toBe(canWrite);
    expect(menu.textContent?.includes("Carga masiva")).toBe(canLoad);
  });
});
