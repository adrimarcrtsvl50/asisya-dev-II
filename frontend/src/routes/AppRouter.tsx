import { createBrowserRouter, Navigate, RouterProvider } from "react-router-dom";
import { AuthGuard } from "../auth/AuthGuard";
import { LoginPage } from "../features/auth/LoginPage";
import { AppShell } from "../shared/AppShell";
import { productRoutes } from "./products.routes";

const router = createBrowserRouter([
  { path: "/login", element: <LoginPage /> },
  {
    element: <AuthGuard />,
    children: [
      {
        element: <AppShell />,
        children: productRoutes
      }
    ]
  },
  { path: "*", element: <Navigate to="/productos" replace /> }
]);

export function AppRouter() {
  return <RouterProvider router={router} />;
}
