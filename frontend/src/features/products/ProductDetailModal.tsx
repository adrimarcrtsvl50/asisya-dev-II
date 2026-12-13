import { useEffect, useState } from "react";
import type { ProductDetail } from "../../services/types";
import { isCancelled, problemMessage } from "../../shared/format";
import { useModalDialog } from "../../shared/useModalDialog";
import { productService } from "./productService";
import { ProductSheet } from "./ProductSheet";

export function ProductDetailModal({ productId, onClose }: Readonly<{ productId: string; onClose: () => void }>) {
  const dialogRef = useModalDialog(onClose);
  const [product, setProduct] = useState<ProductDetail | null>(null);
  const [error, setError] = useState("");

  useEffect(() => {
    const onKey = (event: KeyboardEvent) => {
      if (event.key === "Escape") onClose();
    };
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
  }, [onClose]);

  useEffect(() => {
    const controller = new AbortController();
    productService
      .detail(productId, controller.signal)
      .then((loaded) => setProduct(loaded.product))
      .catch((reason: unknown) => {
        if (!isCancelled(reason)) setError(problemMessage(reason));
      });
    return () => controller.abort();
  }, [productId]);

  return (
    <dialog ref={dialogRef} className="modal card product-modal" aria-labelledby="product-detail-title">
      <div className="modal-bar">
        <span className="badge badge-category">{product?.categoryName ?? "Detalle"}</span>
        <button type="button" className="ghost" onClick={onClose}>
          Cerrar
        </button>
      </div>
      {error ? (
        <p className="error" role="alert">
          {error}
        </p>
      ) : null}
      {!product && !error ? <output>Cargando ficha...</output> : null}
      {product ? <ProductSheet product={product} titleId="product-detail-title" /> : null}
    </dialog>
  );
}
