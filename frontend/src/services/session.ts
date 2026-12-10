// Sesión del usuario en localStorage: token JWT, datos de la cuenta y fecha de vencimiento.

export const TOKEN_KEY = "asisya_token";
export const USER_KEY = "asisya_user";
export const EXPIRES_KEY = "asisya_expires_at";

export type SessionUser = {
  username: string;
  role: string;
};

export type Session = {
  token: string;
  user: SessionUser;
  expiresAt: string;
};

type Listener = () => void;

const listeners = new Set<Listener>();

export function saveSession(session: Session): void {
  localStorage.setItem(TOKEN_KEY, session.token);
  localStorage.setItem(USER_KEY, JSON.stringify(session.user));
  localStorage.setItem(EXPIRES_KEY, session.expiresAt);
}

export function clearSession(): void {
  localStorage.removeItem(TOKEN_KEY);
  localStorage.removeItem(USER_KEY);
  localStorage.removeItem(EXPIRES_KEY);
}

/** Devuelve la sesión guardada. Si falta algún dato o el token ya venció, la borra y devuelve null. */
export function readSession(now: number = Date.now()): Session | null {
  const token = localStorage.getItem(TOKEN_KEY);
  const expiresAt = localStorage.getItem(EXPIRES_KEY);
  const user = parseUser(localStorage.getItem(USER_KEY));
  if (!token || !expiresAt || !user) {
    return null;
  }

  const expires = Date.parse(expiresAt);
  if (Number.isNaN(expires) || expires <= now) {
    clearSession();
    return null;
  }

  return { token, user, expiresAt };
}

/** Avisa cuando la sesión termina (cierre manual, token vencido o rechazado por la API). */
export function onSessionEnded(listener: Listener): () => void {
  listeners.add(listener);
  return () => {
    listeners.delete(listener);
  };
}

export function endSession(): void {
  clearSession();
  listeners.forEach((listener) => listener());
}

function parseUser(raw: string | null): SessionUser | null {
  if (!raw) {
    return null;
  }

  try {
    const value: unknown = JSON.parse(raw);
    if (isSessionUser(value)) {
      return { username: value.username, role: value.role };
    }
  } catch {
    // Dato corrupto: se trata como si no hubiera sesión.
  }

  return null;
}

function isSessionUser(value: unknown): value is SessionUser {
  return (
    typeof value === "object" &&
    value !== null &&
    typeof (value as SessionUser).username === "string" &&
    typeof (value as SessionUser).role === "string"
  );
}
