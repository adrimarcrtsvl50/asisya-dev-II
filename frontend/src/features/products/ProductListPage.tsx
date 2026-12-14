import { useEffect, useState, type SubmitEvent } from "react";
import { Link, useLocation } from "react-router-dom";
import { useAuth } from "../../auth/authContext";
import type { Category, ProductPage } from "../../services/types";
import { Breadcrumb } from "../../shared/Breadcrumb";
import { ConfirmDialog } from "../../shared/ConfirmDialog";
import { count, isCancelled, money, problemMessage } from "../../shared/format";
import { ProductDetailModal } from "./ProductDetailModal";
import { isSearchable, productService, type ProductFilters } from "./productService";
import { StatusBadge } from "./ProductSheet";

const initialFilters: ProductFilters = { page: 1, pageSize: 10, search: "", categoryId: "", discontinued: "" };

type ListLocationState = { denied?: boolean } | null;

function pageSteps(current: number, last: number) {
  const atStart = current <= 1;
  const atEnd = current >= last;
  return [
    { label: "Primera página", mark: "|<", disabled: atStart, target: 1 },
    { label: "Página anterior", mark: "<", disabled: atStart, target: current - 1 },
    { label: "Página siguiente", mark: ">", disabled: atEnd, target: current + 1 },
    { label: "Última página", mark: ">|", disabled: atEnd, target: last }
  ];
}

export function ProductListPage() {
  const { can } = useAuth();
  const location = useLocation();
  const canWrite = can("catalog.write");
  const canLoad = can("catalog.bulk");
  const denied = (location.state as ListLocationState)?.denied === true;
  // El aviso de «rol sin permiso» se retira en cuanto la persona sigue usando el listado.
  const [dismissedNotice, setDismissedNotice] = useState<string | null>(null);
  const showDenied = denied && dismissedNotice !== location.key;
  const [categories, setCategories] = useState<Category[]>([]);
  const [page, setPage] = useState<ProductPage | null>(null);
  const [filters, setFilters] = useState<ProductFilters>(initialFilters);
  const [searchText, setSearchText] = useState("");
  const [searchHint, setSearchHint] = useState("");
  const [error, setError] = useState("");
  const [reloadKey, setReloadKey] = useState(0);
  const [detailId, setDetailId] = useState<string | null>(null);
  const [pendingDelete, setPendingDelete] = useState<{ id: string; name: string } | null>(null);
  const [removing, setRemoving] = useState(false);

  useEffect(() => {
    const controller = new AbortController();
    productService
      .categories(controller.signal)
      .then(setCategories)
      .catch(() => undefined);
    return () => controller.abort();
  }, []);

  // Cada cambio de filtros cancela la consulta anterior: una respuesta lenta no pisa a una más reciente.
  useEffect(() => {
    const controller = new AbortController();
    productService
      .list(filters, controller.signal)
      .then((result) => {
        setPage(result);
        setError("");
      })
      .catch((reason: unknown) => {
        if (!isCancelled(reason)) setError(problemMessage(reason));
      });
    return () => controller.abort();
  }, [filters, reloadKey]);

  function applyFilters(changes: Partial<ProductFilters>) {
    setDismissedNotice(location.key);
    setFilters((current) => ({ ...current, ...changes, page: changes.page ?? 1 }));
  }

  function onSearch(event: SubmitEvent<HTMLFormElement>) {
    event.preventDefault();
    const text = searchText.trim();
    if (text !== "" && !isSearchable(text)) {
      setSearchHint("Escribe al menos 3 letras o números seguidos para buscar.");
      return;
    }
    setSearchHint("");
    applyFilters({ search: text });
  }

  async function confirmRemove() {
    if (!pendingDelete) return;
    setRemoving(true);
    try {
      await productService.remove(pendingDelete.id);
      setReloadKey((value) => value + 1);
    } catch (reason: unknown) {
      setError(problemMessage(reason));
    } finally {
      setPendingDelete(null);
      setRemoving(false);
    }
  }

  const totalPages = Math.max(page?.totalPages ?? 1, 1);
  const items = page?.items ?? [];
  const onPage = (matches: (product: (typeof items)[number]) => boolean) => items.filter(matches).length;
  const visibleRows = "Solo esta página";
  // Los totales salen de la API para todos los registros filtrados; sin ellos se cuenta solo lo visible y se avisa.
  const tally = (total: number | null | undefined, matches: (product: (typeof items)[number]) => boolean) =>
    typeof total === "number"
      ? { value: count(total), scope: "Según los filtros" }
      : { value: page ? count(onPage(matches)) : "—", scope: visibleRows };
  const summary = [
    {
      label: "Total productos",
      value: page ? count(page.totalCount) : "—",
      scope: "Según los filtros",
      hint: "Productos que cumplen los filtros. Es la suma de activos y descontinuados."
    },
    {
      label: "Activos",
      ...tally(page?.activeCount, (product) => !product.discontinued),
      hint: "Productos a la venta."
    },
    {
      label: "Descontinuados",
      ...tally(page?.discontinuedCount, (product) => product.discontinued),
      hint: "Productos retirados de la venta."
    },
    {
      label: "Stock bajo",
      ...tally(page?.lowStockCount, (product) => product.unitsInStock <= product.reorderLevel),
      hint: "Productos con existencias iguales o menores a su punto de reorden."
    }
  ];

  return (
    <section>
      <div className="page-head">
        <div>
          <Breadcrumb items={[{ label: "Inventario" }, { label: "Productos" }]} />
          <h2>Productos</h2>
        </div>
        <div className="row-actions">
          {canWrite ? (
            <Link className="button" to="/productos/nuevo">
              Crear producto
            </Link>
          ) : null}
          {canLoad ? (
            <Link className="button ghost" to="/productos/carga">
              Carga masiva
            </Link>
          ) : null}
        </div>
      </div>
      <ul className="kpis" aria-label="Resumen">
        {summary.map((kpi) => (
          <li key={kpi.label} className="kpi" title={kpi.hint}>
            <span>{kpi.label}</span>
            <strong>{kpi.value}</strong>
            <small>{kpi.scope}</small>
          </li>
        ))}
      </ul>
      {showDenied ? <output className="notice">Tu rol no permite esa acción.</output> : null}
      <form className="filters" onSubmit={onSearch} role="search">
        <input
          aria-label="Buscar"
          value={searchText}
          onChange={(event) => setSearchText(event.target.value)}
          placeholder="Buscar por nombre o unidad"
        />
        <select
          aria-label="Categoría"
          value={filters.categoryId}
          onChange={(event) => applyFilters({ categoryId: event.target.value })}
        >
          <option value="">Todas las categorías</option>
          {categories.map((category) => (
            <option key={category.id} value={category.id}>
              {category.name}
            </option>
          ))}
        </select>
        <select
          aria-label="Estado"
          value={filters.discontinued}
          onChange={(event) => applyFilters({ discontinued: event.target.value })}
        >
          <option value="">Activos y descontinuados</option>
          <option value="false">Solo activos</option>
          <option value="true">Solo descontinuados</option>
        </select>
        <button type="submit">Buscar</button>
      </form>
      {searchHint ? <output className="hint">{searchHint}</output> : null}
      {error ? (
        <p className="error" role="alert">
          {error}
        </p>
      ) : null}
      <div className="table-wrap">
        <table className={canWrite ? "with-writes" : undefined}>
          <thead>
            <tr>
              {["Producto", "Categoría", "Proveedor", "Precio", "Stock", "Estado"].map((heading) => (
                <th key={heading}>{heading}</th>
              ))}
              <th>
                <span className="sr-only">Acciones</span>
              </th>
            </tr>
          </thead>
          <tbody>
            {page?.items.map((product) => (
              <tr key={product.productId}>
                <td>
                  <Link to={`/productos/${product.productId}`} title={product.productName}>
                    {product.productName}
                  </Link>
                  <small title={product.quantityPerUnit}>{product.quantityPerUnit}</small>
                </td>
                <td>
                  <span className="badge badge-category" title={product.categoryName}>
                    {product.categoryName}
                  </span>
                </td>
                <td title={product.supplierName}>{product.supplierName}</td>
                <td title={money(product.unitPrice)}>{money(product.unitPrice)}</td>
                <td title={String(product.unitsInStock)}>{product.unitsInStock}</td>
                <td>
                  <StatusBadge discontinued={product.discontinued} />
                </td>
                <td className="row-actions">
                  <button type="button" className="linkish action" onClick={() => setDetailId(product.productId)}>
                    Ver
                  </button>
                  {canWrite ? (
                    <>
                      <Link className="action" to={`/productos/${product.productId}/editar`}>
                        Editar
                      </Link>
                      <button
                        type="button"
                        className="linkish action danger"
                        onClick={() => setPendingDelete({ id: product.productId, name: product.productName })}
                      >
                        Eliminar
                      </button>
                    </>
                  ) : null}
                </td>
              </tr>
            ))}
            {page?.items.length === 0 ? (
              <tr>
                <td colSpan={7}>No hay productos con esos filtros.</td>
              </tr>
            ) : null}
          </tbody>
        </table>
      </div>
      {page ? (
        <div className="pager">
          <label className="pager-size">
            <span>Registros por página</span>
            <select
              value={filters.pageSize}
              onChange={(event) => applyFilters({ pageSize: Number(event.target.value) })}
            >
              {[5, 10, 20, 50, 100].map((size) => (
                <option key={size} value={size}>
                  {size}
                </option>
              ))}
            </select>
          </label>
          <span>
            {count(page.totalCount)} {page.totalCount === 1 ? "registro" : "registros"} — página {count(page.page)} de{" "}
            {count(totalPages)}
          </span>
          <div className="pager-nav">
            {pageSteps(page.page, totalPages).map((step) => (
              <button
                key={step.label}
                type="button"
                aria-label={step.label}
                disabled={step.disabled}
                onClick={() => applyFilters({ page: step.target })}
              >
                {step.mark}
              </button>
            ))}
          </div>
        </div>
      ) : null}
      {detailId ? <ProductDetailModal productId={detailId} onClose={() => setDetailId(null)} /> : null}
      {pendingDelete ? (
        <ConfirmDialog
          title="Eliminar producto"
          message={`¿Eliminar ${pendingDelete.name}? Esta acción no se puede deshacer.`}
          confirmLabel="Eliminar"
          pending={removing}
          onConfirm={() => void confirmRemove()}
          onCancel={() => setPendingDelete(null)}
        />
      ) : null}
    </section>
  );
}
