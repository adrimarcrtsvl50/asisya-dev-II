import { Navigate, Outlet, useLocation } from "react-router-dom";
import { useAuth } from "./authContext";

/** Protege las rutas privadas: sin sesión vigente se vuelve al login y se recuerda a dónde se iba. */
export function AuthGuard() {
  const { isAuthenticated } = useAuth();
  const location = useLocation();

  if (!isAuthenticated) {
    return <Navigate to="/login" state={{ from: location.pathname }} replace />;
  }

  return <Outlet />;
}
