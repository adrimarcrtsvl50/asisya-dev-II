import "@testing-library/jest-dom/vitest";
import { cleanup } from "@testing-library/react";
import { afterAll, afterEach, beforeAll } from "vitest";
import { server } from "./server";

// jsdom no implementa showModal()/close(); basta con reflejar el atributo open.
HTMLDialogElement.prototype.showModal ??= function (this: HTMLDialogElement) {
  this.setAttribute("open", "");
};
HTMLDialogElement.prototype.close ??= function (this: HTMLDialogElement) {
  this.removeAttribute("open");
};

// Una solicitud sin respuesta simulada es un error de la prueba, no algo que deba salir a la red.
beforeAll(() => server.listen({ onUnhandledFrame: "error" }));

afterEach(() => (cleanup(), server.resetHandlers(), localStorage.clear()));

afterAll(() => server.close());
