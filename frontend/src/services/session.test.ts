import { describe, expect, it, vi } from "vitest";
import {
  clearSession,
  endSession,
  EXPIRES_KEY,
  onSessionEnded,
  readSession,
  saveSession,
  TOKEN_KEY,
  USER_KEY,
  type Session
} from "./session";

const now = Date.parse("2026-12-09T15:00:00Z");

const session: Session = {
  token: "abc.def.ghi",
  user: { username: "admin", role: "Admin" },
  expiresAt: "2026-12-09T17:00:00Z"
};

describe("sesión en localStorage", () => {
  it("guarda el token, el usuario y el vencimiento", () => {
    saveSession(session);

    expect(localStorage.getItem(TOKEN_KEY)).toBe("abc.def.ghi");
    expect(JSON.parse(localStorage.getItem(USER_KEY)!)).toEqual({ username: "admin", role: "Admin" });
    expect(localStorage.getItem(EXPIRES_KEY)).toBe("2026-12-09T17:00:00Z");
    expect(readSession(now)).toEqual(session);
  });

  it("no devuelve sesión cuando no hay nada guardado", () => {
    expect(readSession(now)).toBeNull();
  });

  it("descarta y borra un token vencido", () => {
    saveSession(session);

    expect(readSession(Date.parse("2026-12-09T17:00:00Z"))).toBeNull();
    expect(localStorage.getItem(TOKEN_KEY)).toBeNull();
  });

  it.each([
    ["sin vencimiento", () => localStorage.removeItem(EXPIRES_KEY)],
    ["con vencimiento ilegible", () => localStorage.setItem(EXPIRES_KEY, "mañana")],
    ["con usuario corrupto", () => localStorage.setItem(USER_KEY, "{no es json")],
    ["con usuario incompleto", () => localStorage.setItem(USER_KEY, JSON.stringify({ username: "admin" }))]
  ])("no acepta una sesión %s", (_caso, corromper) => {
    saveSession(session);
    corromper();

    expect(readSession(now)).toBeNull();
  });

  it("borra todos los datos al limpiar", () => {
    saveSession(session);

    clearSession();

    expect(localStorage).toHaveLength(0);
  });

  it("avisa a los suscriptores cuando la sesión termina, hasta que se dan de baja", () => {
    const listener = vi.fn();
    const unsubscribe = onSessionEnded(listener);
    saveSession(session);

    endSession();
    expect(listener).toHaveBeenCalledTimes(1);
    expect(localStorage.getItem(TOKEN_KEY)).toBeNull();

    unsubscribe();
    endSession();
    expect(listener).toHaveBeenCalledTimes(1);
  });
});
