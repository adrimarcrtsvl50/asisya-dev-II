import type { ComponentType } from "react";
import type { RouteObject } from "react-router-dom";
import type { Permission } from "../auth/permissions";
import { RoleGuard } from "../auth/RoleGuard";

// Rutas del módulo de productos. Cada página se descarga solo cuando se visita (carga diferida),
// y las de escritura y carga masiva exigen además el permiso correspondiente.
export function page<M extends Record<string, ComponentType>>(
  path: string,
  load: () => Promise<M>,
  name: keyof M
): RouteObject {
  return { path, lazy: () => load().then((module) => ({ Component: module[name] })) };
}

function guarded(permission: Permission, children: RouteObject[]): RouteObject {
  return { element: <RoleGuard permission={permission} />, children };
}

export const productRoutes: RouteObject[] = [
  page("productos", () => import("../features/products/ProductListPage"), "ProductListPage"),
  guarded("catalog.write", [
    page("productos/nuevo", () => import("../features/products/ProductFormPage"), "ProductCreatePage"),
    page("productos/:id/editar", () => import("../features/products/ProductFormPage"), "ProductEditPage")
  ]),
  guarded("catalog.bulk", [page("productos/carga", () => import("../features/products/BulkLoadPage"), "BulkLoadPage")]),
  page("productos/:id", () => import("../features/products/ProductDetailPage"), "ProductDetailPage")
];
