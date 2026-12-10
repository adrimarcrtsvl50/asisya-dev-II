import { Navigate, Outlet } from "react-router-dom";
import { useAuth } from "./authContext";
import type { Permission } from "./permissions";

/** Deja pasar solo a los roles con el permiso indicado; al resto lo devuelve al listado con un aviso. */
export function RoleGuard({ permission }: { permission: Permission }) {
  const { can } = useAuth();

  if (!can(permission)) {
    return <Navigate to="/productos" state={{ denied: true }} replace />;
  }

  return <Outlet />;
}
