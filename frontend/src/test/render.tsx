import { render } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { createMemoryRouter, RouterProvider } from "react-router-dom";
import { AuthProvider } from "../auth/AuthProvider";
import { routes } from "../routes/routes";
import { saveSession } from "../services/session";

export const TEST_TOKEN = "token-de-prueba";

/** Deja una sesión vigente en localStorage, como si el usuario ya hubiera iniciado sesión. */
export function signIn(role: string, username = "prueba", expiresInMs = 60 * 60 * 1000) {
  const expiresAt = new Date(Date.now() + expiresInMs).toISOString();
  saveSession({ token: TEST_TOKEN, user: { username, role }, expiresAt });
}

/** Monta la aplicación completa (proveedor de sesión y rutas reales) en la dirección indicada. */
export function renderApp(path: string) {
  const router = createMemoryRouter(routes, { initialEntries: [path] });
  const view = render(
    <AuthProvider>
      <RouterProvider router={router} />
    </AuthProvider>
  );
  return { ...view, router, user: userEvent.setup() };
}
