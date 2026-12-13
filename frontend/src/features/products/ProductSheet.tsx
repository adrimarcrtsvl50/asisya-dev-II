import type { ReactNode } from "react";
import type { ProductDetail } from "../../services/types";
import { money } from "../../shared/format";

type ProductSheetProps = {
  product: ProductDetail;
  titleId?: string;
  /** Añade pedidos y punto de reorden, que solo caben en la ficha como página. */
  inventory?: boolean;
};

export function StatusBadge({ discontinued }: Readonly<{ discontinued: boolean }>) {
  return (
    <span className={discontinued ? "badge badge-off" : "badge badge-on"}>
      {discontinued ? "Descontinuado" : "Activo"}
    </span>
  );
}

export function ProductSheet({ product, titleId, inventory = false }: Readonly<ProductSheetProps>) {
  const metrics: { label: string; value: ReactNode }[] = [
    { label: "Precio", value: money(product.unitPrice) },
    { label: "Stock", value: product.unitsInStock },
    ...(inventory
      ? [
          { label: "Pedidos", value: product.unitsOnOrder },
          { label: "Reorden", value: product.reorderLevel }
        ]
      : []),
    { label: "Estado", value: <StatusBadge discontinued={product.discontinued} /> }
  ];
  return (
    <div className="detail product-detail">
      {product.categoryPicture ? (
        <figure className="detail-visual">
          <img src={product.categoryPicture} alt={`Foto de la categoría ${product.categoryName}`} />
        </figure>
      ) : null}
      <div>
        <h2 id={titleId}>{product.productName}</h2>
        <p className="detail-subtitle">
          {product.quantityPerUnit} · {product.supplierName}
        </p>
        <dl className="metrics">
          {metrics.map((metric) => (
            <div key={metric.label} className="metric">
              <dt>{metric.label}</dt>
              <dd>{metric.value}</dd>
            </div>
          ))}
        </dl>
      </div>
    </div>
  );
}
