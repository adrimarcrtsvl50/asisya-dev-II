import { NavLink, Outlet, useLocation } from "react-router-dom";
import { useAuth } from "../auth/AuthContext";

export function AppShell() {
  const { user, logout } = useAuth();
  const { pathname } = useLocation();
  const onNew = pathname === "/productos/nuevo";
  const onBulk = pathname === "/productos/carga";
  const onCatalog = pathname.startsWith("/productos") && !onNew && !onBulk;

  return (
    <div className="shell">
      <aside className="rail">
        <p className="brand-kicker">Finanzautos</p>
        <h1>Asisya</h1>
        <p className="brand-copy">Catálogo de servidores y servicios cloud.</p>
        <nav>
          <div><NavLink to="/productos" end className={() => (onCatalog ? "active" : "")}>Productos</NavLink></div>
          <div><NavLink to="/productos/nuevo" end>Nuevo producto</NavLink></div>
          <div><NavLink to="/productos/carga" end>Carga masiva</NavLink></div>
        </nav>
      </aside>
      <div className="workspace">
        <header className="topbar">
          <span>{user?.username} · {user?.role}</span>
          <button type="button" className="ghost" onClick={logout}>Cerrar sesión</button>
        </header>
        <main>
          <Outlet />
        </main>
      </div>
    </div>
  );
}
