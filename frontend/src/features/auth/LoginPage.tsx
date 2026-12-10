import { useRef, useState, type FormEvent } from "react";
import { Navigate, useLocation, useNavigate } from "react-router-dom";
import { useAuth } from "../../auth/authContext";
import { statusOf } from "../../shared/format";

type LoginLocationState = { from?: string } | null;

export function LoginPage() {
  const { isAuthenticated, login } = useAuth();
  const navigate = useNavigate();
  const location = useLocation();
  const passwordRef = useRef<HTMLInputElement>(null);
  const [username, setUsername] = useState("");
  const [password, setPassword] = useState("");
  const [error, setError] = useState("");
  const [pending, setPending] = useState(false);

  // Tras iniciar sesión se vuelve a la página que el guard interrumpió.
  const destination = (location.state as LoginLocationState)?.from ?? "/productos";

  if (isAuthenticated) {
    return <Navigate to={destination} replace />;
  }

  async function onSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setPending(true);
    setError("");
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
        <p className="brand-kicker">Asisya · Dev II</p>
        <h2>El catálogo cabe en una sesión.</h2>
        <p>Inicia sesión con tu cuenta para gestionar el inventario de SERVIDORES y CLOUD.</p>
      </div>
      <form className="card login-form" onSubmit={onSubmit} noValidate>
        <h3>Ingreso</h3>
        <label>
          <span>Usuario</span>
          <input
            value={username}
            onChange={(event) => setUsername(event.target.value)}
            autoComplete="username"
            required
          />
        </label>
        <label>
          <span>Contraseña</span>
          <input
            ref={passwordRef}
            type="password"
            value={password}
            onChange={(event) => setPassword(event.target.value)}
            autoComplete="current-password"
            required
          />
        </label>
        {error ? (
          <p className="error" role="alert">
            {error}
          </p>
        ) : null}
        <button type="submit" disabled={pending || !username.trim() || !password}>
          {pending ? "Ingresando..." : "Iniciar sesión"}
        </button>
        <p className="hint">Cuentas de demostración: admin, editor, lector y servicio.</p>
      </form>
    </section>
  );
}

function loginErrorMessage(error: unknown): string {
  const status = statusOf(error);
  if (status === undefined) {
    return "No se pudo conectar. Revisa tu conexión e inténtalo de nuevo.";
  }

  if (status === 429) {
    return "Demasiados intentos. Espera un minuto antes de volver a probar.";
  }

  return "Usuario o contraseña incorrectos.";
}
