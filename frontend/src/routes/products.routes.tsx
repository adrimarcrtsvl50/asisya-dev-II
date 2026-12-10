import type { RouteObject } from "react-router-dom";
import { Navigate, useParams } from "react-router-dom";
import { BulkLoadPage } from "../features/products/BulkLoadPage";
import { ProductDetailPage } from "../features/products/ProductDetailPage";
import { ProductFormPage } from "../features/products/ProductFormPage";
import { ProductListPage } from "../features/products/ProductListPage";

function legacy(to: (id: string) => string) {
  return function LegacyRedirect() {
    const { id = "" } = useParams();
    return <Navigate to={to(id)} replace />;
  };
}

const LegacyProductDetail = legacy((id) => `/productos/${id}`);
const LegacyProductEdit = legacy((id) => `/productos/${id}/editar`);

export const productRoutes: RouteObject[] = [
  { path: "productos", element: <ProductListPage /> },
  { path: "productos/nuevo", element: <ProductFormPage mode="create" /> },
  { path: "productos/carga", element: <BulkLoadPage /> },
  { path: "productos/:id", element: <ProductDetailPage /> },
  { path: "productos/:id/editar", element: <ProductFormPage mode="edit" /> },
  { path: "products", element: <Navigate to="/productos" replace /> },
  { path: "products/new", element: <Navigate to="/productos/nuevo" replace /> },
  { path: "products/:id", element: <LegacyProductDetail /> },
  { path: "products/:id/edit", element: <LegacyProductEdit /> }
];
