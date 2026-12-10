import { createContext, useContext, useMemo, useState, type ReactNode } from "react";
import { httpClient } from "../api/httpClient";
import { clearSession, readToken, readUser, saveSession, type SessionUser } from "../services/session";
import type { LoginResponse } from "../services/types";

type AuthContextValue = {
  token: string | null;
  user: SessionUser | null;
  login: (username: string, password: string) => Promise<void>;
  logout: () => void;
};

const AuthContext = createContext<AuthContextValue | null>(null);

export function AuthProvider({ children }: { children: ReactNode }) {
  const [token, setToken] = useState<string | null>(() => readToken());
  const [user, setUser] = useState<SessionUser | null>(() => readUser());

  const value = useMemo<AuthContextValue>(() => ({
    token,
    user,
    async login(username, password) {
      const { data } = await httpClient.post<LoginResponse>("/api/auth/login", { username, password });
      const jwt = data.accessToken || data.token;
      if (!jwt) {
        throw new Error("La API no devolvió un token.");
      }

      const nextUser = { username: data.username, role: data.role };
      saveSession(jwt, nextUser);
      setToken(jwt);
      setUser(nextUser);
    },
    logout() {
      clearSession();
      setToken(null);
      setUser(null);
    }
  }), [token, user]);

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}

export function useAuth() {
  const value = useContext(AuthContext);
  if (!value) {
    throw new Error("useAuth debe usarse dentro de AuthProvider.");
  }

  return value;
}
