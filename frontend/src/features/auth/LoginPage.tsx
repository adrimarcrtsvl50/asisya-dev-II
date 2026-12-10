import { useRef, useState, type SubmitEvent } from "react";
import axios from "axios";
import { Navigate, useNavigate } from "react-router-dom";
import { useAuth } from "../../auth/AuthContext";

export function LoginPage() {
  const { token, login } = useAuth();
  const navigate = useNavigate();
  const passwordRef = useRef<HTMLInputElement>(null);
  const [username, setUsername] = useState("admin");
  const [password, setPassword] = useState("");
  const [error, setError] = useState("");
  const [pending, setPending] = useState(false);

  if (token) {
    return <Navigate to="/productos" replace />;
  }

  async function onSubmit(event: SubmitEvent<HTMLFormElement>) {
    event.preventDefault();
    setPending(true);
    setError("");
    try {
      await login(username, password);
      await navigate("/productos", { replace: true });
    } catch (error: unknown) {
      setPassword("");
      setError(loginErrorMessage(error));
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
      <form className="card login-form" onSubmit={onSubmit}>
        <h3>Ingreso</h3>
        <label><span>Usuario</span><input value={username} onChange={(event) => setUsername(event.target.value)} autoComplete="username" required /></label>
        <label><span>Contraseña</span><input ref={passwordRef} type="password" value={password} onChange={(event) => setPassword(event.target.value)} autoComplete="current-password" required /></label>
        {error && <p className="error">{error}</p>}
        <button type="submit" disabled={pending}>{pending ? "Ingresando..." : "Ingresar sesión"}</button>
        <p className="hint">Ingresa con el usuario de prueba admin y la contraseña asignada.</p>
      </form>
    </section>
  );
}

function loginErrorMessage(error: unknown) {
  if (axios.isAxiosError(error) && !error.response) {
    return "No se pudo conectar. Revisa tu conexión e inténtalo de nuevo.";
  }

  return "Usuario o contraseña incorrectos.";
}
