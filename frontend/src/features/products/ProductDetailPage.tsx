import { useEffect, useState } from "react";
import { Link, useParams } from "react-router-dom";
import { useAuth } from "../../auth/authContext";
import type { ProductDetail } from "../../services/types";
import { Breadcrumb } from "../../shared/Breadcrumb";
import { isCancelled, problemMessage } from "../../shared/format";
import { productService } from "./productService";
import { ProductSheet } from "./ProductSheet";

export function ProductDetailPage() {
  const { id } = useParams();
  const { can } = useAuth();
  const [product, setProduct] = useState<ProductDetail | null>(null);
  const [error, setError] = useState("");

  useEffect(() => {
    if (!id) return;
    const controller = new AbortController();
    productService
      .detail(id, controller.signal)
      .then((loaded) => setProduct(loaded.product))
      .catch((reason: unknown) => {
        if (!isCancelled(reason)) setError(problemMessage(reason));
      });
    return () => controller.abort();
  }, [id]);

  if (error) {
    return (
      <section>
        <p className="error" role="alert">
          {error}
        </p>
        <Link className="button ghost" to="/productos">
          Volver al listado
        </Link>
      </section>
    );
  }

  if (!product) return <output>Cargando ficha...</output>;

  return (
    <section className="detail-page">
      <Breadcrumb items={[{ label: "Inventario" }, { label: "Productos", to: "/productos" }, { label: "Ficha" }]} />
      <div className="card product-page">
        <div className="modal-bar">
          <span className="badge badge-category">{product.categoryName}</span>
          <div className="row-actions">
            <Link className="button ghost" to="/productos">
              Volver al listado
            </Link>
            {can("catalog.write") ? (
              <Link className="button" to={`/productos/${product.productId}/editar`}>
                Editar
              </Link>
            ) : null}
          </div>
        </div>
        <ProductSheet product={product} inventory />
      </div>
    </section>
  );
}
