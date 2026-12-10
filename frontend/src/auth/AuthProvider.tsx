import { useCallback, useEffect, useMemo, useState, type ReactNode } from "react";
import { httpClient } from "../api/httpClient";
import { endSession, onSessionEnded, readSession, saveSession, type Session } from "../services/session";
import type { LoginResponse } from "../services/types";
import { AuthContext, type AuthContextValue } from "./authContext";
import { can, type Permission } from "./permissions";

// setTimeout no admite esperas de más de 2^31-1 ms.
const MAX_TIMER_MS = 2_147_483_647;

export function AuthProvider({ children }: { children: ReactNode }) {
  const [session, setSession] = useState<Session | null>(() => readSession());

  // La sesión puede terminar fuera de React (por ejemplo, cuando la API responde 401).
  useEffect(() => onSessionEnded(() => setSession(null)), []);

  // Cierra la sesión en el momento en que vence el token, sin esperar a la siguiente solicitud.
  useEffect(() => {
    if (!session) {
      return;
    }

    const remaining = Date.parse(session.expiresAt) - Date.now();
    const timer = window.setTimeout(endSession, Math.min(Math.max(remaining, 0), MAX_TIMER_MS));
    return () => window.clearTimeout(timer);
  }, [session]);

  const login = useCallback(async (username: string, password: string) => {
    const { data } = await httpClient.post<LoginResponse>("/Auth/login", { username, password });
    const next: Session = {
      token: data.accessToken,
      user: { username: data.username, role: data.role },
      expiresAt: data.expiresAt
    };

    saveSession(next);
    setSession(next);
  }, []);

  const value = useMemo<AuthContextValue>(
    () => ({
      user: session?.user ?? null,
      isAuthenticated: session !== null,
      login,
      logout: endSession,
      can: (permission: Permission) => can(session?.user.role, permission)
    }),
    [session, login]
  );

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}
