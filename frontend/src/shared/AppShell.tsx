import { NavLink, Outlet } from "react-router-dom";
import { useAuth } from "../auth/authContext";

export function AppShell() {
  const { user, logout, can } = useAuth();
  const account = `${user?.username ?? ""} · ${user?.role ?? ""}`;
  return (
    <div className="shell">
      <aside className="rail">
        <p className="brand-kicker">Finanzautos</p>
        <h1>Asisya</h1>
        <p className="brand-copy">Catálogo de servidores y servicios cloud.</p>
        <nav aria-label="Principal">
          <NavLink to="/productos" end>
            Productos
          </NavLink>
          {can("catalog.write") ? <NavLink to="/productos/nuevo">Nuevo producto</NavLink> : null}
          {can("catalog.bulk") ? <NavLink to="/productos/carga">Carga masiva</NavLink> : null}
        </nav>
      </aside>
      <div className="workspace">
        <header className="topbar">
          <span>{account}</span>
          <button type="button" className="ghost" onClick={logout}>
            Cerrar sesión
          </button>
        </header>
        <main>
          <Outlet />
        </main>
      </div>
    </div>
  );
}
