import axios from "axios";

export function problemMessage(error: unknown) {
  if (!axios.isAxiosError(error)) {
    return "No se pudo completar la operación.";
  }

  const data = error.response?.data as { detail?: string; errors?: Record<string, string[]> } | undefined;
  const messages = data?.errors ? Object.values(data.errors).flat() : [];
  if (messages.length > 0) {
    return messages.join(" ");
  }

  return data?.detail ?? "No se pudo completar la operación.";
}

export function money(value: number) {
  return new Intl.NumberFormat("es-CO", {
    style: "currency",
    currency: "COP",
    maximumFractionDigits: 2
  }).format(value);
}
