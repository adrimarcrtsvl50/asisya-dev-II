import axios from "axios";
import type { Problem } from "../services/types";

const fallback = "No se pudo completar la operación.";

const byStatus: Record<number, string> = {
  403: "Tu rol no permite esta acción.",
  412: "Otra persona modificó este registro. Recarga para ver la última versión.",
  429: "Demasiadas solicitudes. Espera un momento antes de reintentar."
};

/** Mensaje para mostrar al usuario a partir de un error de la API (application/problem+json). */
export function problemMessage(error: unknown): string {
  if (!axios.isAxiosError(error)) {
    return fallback;
  }

  if (!error.response) {
    return "No se pudo conectar con el servidor. Revisa tu conexión e inténtalo de nuevo.";
  }

  const problem = error.response.data as Problem | undefined;
  const fieldMessages = problem?.errors ? Object.values(problem.errors).flat() : [];
  if (fieldMessages.length > 0) {
    return fieldMessages.join(" ");
  }

  return byStatus[error.response.status] ?? problem?.detail ?? fallback;
}

export function statusOf(error: unknown): number | undefined {
  return axios.isAxiosError(error) ? error.response?.status : undefined;
}

export function isCancelled(error: unknown): boolean {
  return axios.isCancel(error);
}

// Siempre con dos decimales, para que los precios de una columna se lean alineados.
const currency = new Intl.NumberFormat("es-CO", {
  style: "currency",
  currency: "COP",
  minimumFractionDigits: 2,
  maximumFractionDigits: 2
});

/** Número entero con separador de miles. */
export function count(value: number): string {
  return value.toLocaleString("es-CO");
}

export function money(value: number): string {
  return currency.format(value);
}
