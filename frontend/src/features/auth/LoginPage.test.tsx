import { screen, waitFor } from "@testing-library/react";
import { http, HttpResponse } from "msw";
import { describe, expect, it } from "vitest";
import { EXPIRES_KEY, TOKEN_KEY, USER_KEY } from "../../services/session";
import { renderApp } from "../../test/render";
import { api, server } from "../../test/server";

const expiresAt = new Date(Date.now() + 2 * 60 * 60 * 1000).toISOString();

function loginSucceeds(role = "Admin") {
  let received: unknown;
  server.use(
    http.post(api("/Auth/login"), async ({ request }) => {
      received = await request.json();
      return HttpResponse.json({ accessToken: "jwt-emitido", expiresAt, tokenType: "Bearer", username: "admin", role });
    })
  );
  return () => received;
}

async function fillAndSubmit(user: ReturnType<typeof renderApp>["user"], username: string, password: string) {
  await user.type(await screen.findByLabelText("Usuario"), username);
  await user.type(screen.getByLabelText("Contraseña"), password);
  await user.click(screen.getByRole("button", { name: "Iniciar sesión" }));
}

describe("inicio de sesión", () => {
  it("obtiene el token de la API, lo guarda en localStorage y entra al listado", async () => {
    const received = loginSucceeds();
    const { user, router } = renderApp("/login");

    await fillAndSubmit(user, " admin ", "Admin123!");

    expect(await screen.findByRole("heading", { name: "Productos" })).toBeInTheDocument();
    expect(received()).toEqual({ username: "admin", password: "Admin123!" });
    expect(localStorage.getItem(TOKEN_KEY)).toBe("jwt-emitido");
    expect(localStorage.getItem(EXPIRES_KEY)).toBe(expiresAt);
    expect(JSON.parse(localStorage.getItem(USER_KEY)!)).toEqual({ username: "admin", role: "Admin" });
    expect(router.state.location.pathname).toBe("/productos");
  });

  it("vuelve a la página que el guard había interrumpido", async () => {
    loginSucceeds();
    const { user, router } = renderApp("/productos/nuevo");

    await fillAndSubmit(user, "admin", "Admin123!");

    expect(await screen.findByRole("heading", { name: "Nuevo producto" })).toBeInTheDocument();
    expect(router.state.location.pathname).toBe("/productos/nuevo");
  });

  it("muestra un error y limpia la contraseña cuando las credenciales no valen", async () => {
    server.use(
      http.post(api("/Auth/login"), () =>
        HttpResponse.json({ detail: "Usuario o contraseña incorrectos." }, { status: 401 })
      )
    );
    const { user } = renderApp("/login");

    await fillAndSubmit(user, "admin", "mala");

    expect(await screen.findByRole("alert")).toHaveTextContent(
      "Usuario o contraseña incorrectos. Vuelve a escribir la contraseña."
    );
    expect(screen.getByLabelText("Contraseña")).toHaveValue("");
    expect(screen.getByLabelText("Contraseña")).toHaveFocus();
    expect(localStorage.getItem(TOKEN_KEY)).toBeNull();
  });

  it("explica el bloqueo por demasiados intentos y la falta de conexión", async () => {
    server.use(http.post(api("/Auth/login"), () => new HttpResponse(null, { status: 429 })));
    const { user } = renderApp("/login");

    await fillAndSubmit(user, "admin", "mala");
    expect(await screen.findByRole("alert")).toHaveTextContent("Demasiados intentos");

    server.use(http.post(api("/Auth/login"), () => HttpResponse.error()));
    await user.type(screen.getByLabelText("Contraseña"), "otra");
    await user.click(screen.getByRole("button", { name: "Iniciar sesión" }));
    await waitFor(() => expect(screen.getByRole("alert")).toHaveTextContent("No se pudo conectar"));
  });

  it("pide usuario y contraseña si el formulario se envía vacío", async () => {
    const { user } = renderApp("/login");

    await user.click(await screen.findByRole("button", { name: "Iniciar sesión" }));

    expect(screen.getByRole("alert")).toHaveTextContent("Escribe el usuario y la contraseña.");
    expect(screen.getByLabelText("Usuario")).toHaveFocus();
  });
});
