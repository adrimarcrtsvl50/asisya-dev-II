import axios from "axios";
import { clearSession, readToken, TOKEN_KEY } from "../services/session";

export const TOKEN_STORAGE_KEY = TOKEN_KEY;

export const httpClient = axios.create({
  baseURL: import.meta.env.VITE_API_URL || "http://localhost:8080",
  headers: {
    "Content-Type": "application/json"
  }
});

httpClient.interceptors.request.use((config) => {
  const token = readToken();
  if (token) {
    config.headers.Authorization = `Bearer ${token}`;
  }

  return config;
});

httpClient.interceptors.response.use(
  (response) => response,
  (error: unknown) => {
    if (axios.isAxiosError(error) && error.response?.status === 401) {
      const url = error.config?.url ?? "";
      const isLogin = url.includes("/Auth/login") || url.includes("/auth/login");
      if (!isLogin) {
        clearSession();
        if (!window.location.pathname.startsWith("/login")) {
          window.location.assign("/login");
        }
      }
    }

    return Promise.reject(error);
  }
);

export const api = httpClient;
