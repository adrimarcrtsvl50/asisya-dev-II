import { useEffect, useState } from "react";
import { Link, useParams } from "react-router-dom";
import type { ProductDetail } from "../../services/types";
import { money, problemMessage } from "../../shared/format";
import { productService } from "./productService";

export function ProductDetailPage() {
  const { id } = useParams();
  const [product, setProduct] = useState<ProductDetail | null>(null);
  const [error, setError] = useState("");

  useEffect(() => {
    if (!id) {
      return;
    }
    productService.detail(id).then(setProduct).catch((error: unknown) => setError(problemMessage(error)));
  }, [id]);

  if (error) {
    return <section><p className="error">{error}</p><Link className="button ghost" to="/productos">Volver al listado</Link></section>;
  }
  if (!product) {
    return <p>Cargando ficha...</p>;
  }

  return (
    <section className="detail">
      <img src={product.categoryPicture} alt={`Foto de ${product.categoryName}`} />
      <div>
        <p className="eyebrow">{product.categoryName}</p>
        <h2>{product.productName}</h2>
        <p>{product.quantityPerUnit} · {product.supplierName}</p>
        <dl>
          <div><dt>Precio</dt><dd>{money(product.unitPrice)}</dd></div>
          <div><dt>Stock</dt><dd>{product.unitsInStock}</dd></div>
          <div><dt>Pedidos</dt><dd>{product.unitsOnOrder}</dd></div>
          <div><dt>Reorden</dt><dd>{product.reorderLevel}</dd></div>
          <div><dt>Estado</dt><dd>{product.discontinued ? "Descontinuado" : "Activo"}</dd></div>
        </dl>
        <div className="row-actions"><Link className="button ghost" to="/productos">Volver al listado</Link><Link className="button" to={`/productos/${product.productId}/editar`}>Editar</Link></div>
      </div>
    </section>
  );
}
