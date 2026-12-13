import { useRef, useState, type SubmitEvent } from "react";
import { Navigate, useLocation, useNavigate } from "react-router-dom";
import { useAuth } from "../../auth/authContext";
import { statusOf } from "../../shared/format";

type LoginLocationState = { from?: string } | null;

export function LoginPage() {
  const { isAuthenticated, login } = useAuth();
  const navigate = useNavigate();
  const location = useLocation();
  const usernameRef = useRef<HTMLInputElement>(null);
  const passwordRef = useRef<HTMLInputElement>(null);
  const [username, setUsername] = useState("");
  const [password, setPassword] = useState("");
  const [showPassword, setShowPassword] = useState(false);
  const [error, setError] = useState("");
  const [pending, setPending] = useState(false);
  // Tras iniciar sesión se vuelve a la página que el guard interrumpió.
  const destination = (location.state as LoginLocationState)?.from ?? "/productos";
  if (isAuthenticated) return <Navigate to={destination} replace />;

  async function onSubmit(event: SubmitEvent<HTMLFormElement>) {
    event.preventDefault();
    setError("");
    if (!username.trim() || !password) {
      setError("Escribe el usuario y la contraseña.");
      (username.trim() ? passwordRef : usernameRef).current?.focus();
      return;
    }
    setPending(true);
    try {
      await login(username.trim(), password);
      await navigate(destination, { replace: true });
    } catch (reason: unknown) {
      setPassword("");
      setError(loginErrorMessage(reason));
      passwordRef.current?.focus();
    } finally {
      setPending(false);
    }
  }

  return (
    <section className="login">
      <div className="login-panel">
        <svg className="login-mark" viewBox="0 0 64 64" aria-hidden="true">
          <path
            d="M24 28h7.5a7 7 0 0 0 13.8-2 9 9 0 0 0-17.3-3.2A7.5 7.5 0 0 0 24 28z"
            fill="none"
            stroke="currentColor"
            strokeWidth="2"
          />
          <rect x="10" y="34" width="44" height="8" rx="2" fill="none" stroke="currentColor" strokeWidth="2" />
          <rect x="10" y="46" width="44" height="8" rx="2" fill="none" stroke="currentColor" strokeWidth="2" />
          <circle cx="18" cy="38" r="1.4" fill="currentColor" />
          <circle cx="18" cy="50" r="1.4" fill="currentColor" />
        </svg>
        <p className="brand-kicker">Asisya</p>
        <h2>Entra al catálogo.</h2>
        <p>Gestiona el inventario de SERVIDORES y CLOUD.</p>
      </div>
      <form className="card login-form" onSubmit={onSubmit} noValidate>
        <h3>Ingreso</h3>
        <div className="field">
          <label htmlFor="username">Usuario</label>
          <input
            id="username"
            ref={usernameRef}
            value={username}
            onChange={(event) => setUsername(event.target.value)}
            autoComplete="username"
            required
          />
        </div>
        <div className="field">
          <label htmlFor="password">Contraseña</label>
          <span className="password-field">
            <input
              id="password"
              ref={passwordRef}
              type={showPassword ? "text" : "password"}
              value={password}
              onChange={(event) => setPassword(event.target.value)}
              autoComplete="current-password"
              required
            />
            <button type="button" aria-pressed={showPassword} onClick={() => setShowPassword((current) => !current)}>
              {showPassword ? "Ocultar" : "Mostrar"}
            </button>
          </span>
        </div>
        {error ? (
          <p className="error" role="alert">
            {error}
          </p>
        ) : null}
        <button type="submit" disabled={pending}>
          {pending ? "Ingresando…" : "Iniciar sesión"}
        </button>
      </form>
    </section>
  );
}

function loginErrorMessage(error: unknown): string {
  const status = statusOf(error);
  if (status === undefined) return "No se pudo conectar. Revisa tu conexión e inténtalo de nuevo.";
  if (status === 429) return "Demasiados intentos. Espera un minuto antes de volver a probar.";
  return "Usuario o contraseña incorrectos. Vuelve a escribir la contraseña.";
}
