import { Navigate, type RouteObject } from "react-router-dom";
import { AuthGuard } from "../auth/AuthGuard";
import { AppShell } from "../shared/AppShell";
import { PageLoading } from "../shared/PageLoading";
import { productRoutes } from "./products.routes";

// Árbol de rutas de la aplicación: el login es público y todo lo demás queda detrás del AuthGuard.
export const routes: RouteObject[] = [
  {
    HydrateFallback: PageLoading,
    children: [
      {
        path: "/login",
        lazy: () => import("../features/auth/LoginPage").then((module) => ({ Component: module.LoginPage }))
      },
      {
        element: <AuthGuard />,
        children: [{ element: <AppShell />, children: productRoutes }]
      },
      { path: "*", element: <Navigate to="/productos" replace /> }
    ]
  }
];
