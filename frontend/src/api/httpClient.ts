import axios from "axios";
import { endSession, readSession } from "../services/session";

const LOGIN_PATH = "/Auth/login";

/**
 * Cliente HTTP de la API. La URL base es relativa (/api): en desarrollo la atiende el proxy de Vite
 * y en Docker el de nginx, así que la SPA no lleva ninguna dirección fija dentro.
 */
export const httpClient = axios.create({
  baseURL: import.meta.env.VITE_API_URL || "/api"
});

// Interceptor de salida: añade el token a cada solicitud mientras la sesión siga vigente.
httpClient.interceptors.request.use((config) => {
  const session = readSession();
  if (session) {
    config.headers.set("Authorization", `Bearer ${session.token}`);
  }

  return config;
});

// Interceptor de entrada: si la API rechaza el token, la sesión termina y el guard lleva al login.
httpClient.interceptors.response.use(
  (response) => response,
  (error: unknown) => {
    const rejectedToken =
      axios.isAxiosError(error) && error.response?.status === 401 && !error.config?.url?.includes(LOGIN_PATH);
    if (rejectedToken) {
      endSession();
    }

    return Promise.reject(error);
  }
);
