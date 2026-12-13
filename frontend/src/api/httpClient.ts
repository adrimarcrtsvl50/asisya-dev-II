import axios from "axios";
import { endSession, readSession } from "../services/session";

const LOGIN_PATH = "/Auth/login";

/** Cliente HTTP. La base es /api: Vite en desarrollo y nginx en Docker, sin dirección fija en la SPA. */
export const httpClient = axios.create({ baseURL: import.meta.env.VITE_API_URL || "/api" });

// Añade el token mientras la sesión siga vigente.
httpClient.interceptors.request.use((config) => {
  const session = readSession();
  if (session) config.headers.set("Authorization", `Bearer ${session.token}`);
  return config;
});

// Si la API rechaza el token, la sesión termina y el guard lleva al login.
httpClient.interceptors.response.use(
  (response) => response,
  (error: unknown) => {
    const rejected =
      axios.isAxiosError(error) && error.response?.status === 401 && !error.config?.url?.includes(LOGIN_PATH);
    if (rejected) endSession();
    return Promise.reject(error);
  }
);
