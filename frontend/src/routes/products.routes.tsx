import type { RouteObject } from "react-router-dom";
import { RoleGuard } from "../auth/RoleGuard";

// Rutas del módulo de productos. Cada página se descarga solo cuando se visita (carga diferida),
// y las de escritura y carga masiva exigen además el permiso correspondiente.
export const productRoutes: RouteObject[] = [
  {
    path: "productos",
    lazy: () => import("../features/products/ProductListPage").then((module) => ({ Component: module.ProductListPage }))
  },
  {
    element: <RoleGuard permission="catalog.write" />,
    children: [
      {
        path: "productos/nuevo",
        lazy: () =>
          import("../features/products/ProductFormPage").then((module) => ({ Component: module.ProductCreatePage }))
      },
      {
        path: "productos/:id/editar",
        lazy: () =>
          import("../features/products/ProductFormPage").then((module) => ({ Component: module.ProductEditPage }))
      }
    ]
  },
  {
    element: <RoleGuard permission="catalog.bulk" />,
    children: [
      {
        path: "productos/carga",
        lazy: () => import("../features/products/BulkLoadPage").then((module) => ({ Component: module.BulkLoadPage }))
      }
    ]
  },
  {
    path: "productos/:id",
    lazy: () =>
      import("../features/products/ProductDetailPage").then((module) => ({ Component: module.ProductDetailPage }))
  }
];
