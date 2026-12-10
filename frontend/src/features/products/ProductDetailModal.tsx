import { useEffect, useState } from "react";
import type { ProductDetail } from "../../services/types";
import { money, problemMessage } from "../../shared/format";
import { productService } from "./productService";

export function ProductDetailModal({ productId, onClose }: { productId: string; onClose: () => void }) {
  const [product, setProduct] = useState<ProductDetail | null>(null);
  const [error, setError] = useState("");

  useEffect(() => {
    const onKey = (event: KeyboardEvent) => { if (event.key === "Escape") onClose(); };
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
  }, [onClose]);

  useEffect(() => {
    productService.detail(productId).then(setProduct).catch((error: unknown) => setError(problemMessage(error)));
  }, [productId]);

  const picture = product?.categoryPicture || (product?.categoryPictureBase64 ? `data:image/png;base64,${product.categoryPictureBase64}` : "");

  return (
    <div className="modal-backdrop">
      <button type="button" className="backdrop-dismiss" aria-label="Cerrar" onClick={onClose} />
      <div className="modal card" role="dialog" aria-modal="true" aria-labelledby="product-detail-title" tabIndex={-1}>
        <div className="page-head"><p className="eyebrow">{product?.categoryName ?? "Detalle"}</p><button type="button" className="ghost" onClick={onClose}>Cerrar</button></div>
        {error ? <p className="error">{error}</p> : null}
        {!product && !error ? <p>Cargando ficha...</p> : null}
        {product ? (
          <div className="detail">
            {picture ? <img src={picture} alt={`Foto de ${product.categoryName}`} /> : null}
            <div>
              <h2 id="product-detail-title">{product.productName}</h2>
              <p>{product.quantityPerUnit} · {product.supplierName}</p>
              <dl>
                <div><dt>Precio</dt><dd>{money(product.unitPrice)}</dd></div>
                <div><dt>Stock</dt><dd>{product.unitsInStock}</dd></div>
                <div><dt>Estado</dt><dd>{product.discontinued ? "Descontinuado" : "Activo"}</dd></div>
              </dl>
            </div>
          </div>
        ) : null}
      </div>
    </div>
  );
}
