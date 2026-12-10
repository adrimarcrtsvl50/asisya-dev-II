import { useEffect, useState } from "react";
import { Link } from "react-router-dom";
import type { Category, ProductPage } from "../../services/types";
import { ConfirmDialog } from "../../shared/ConfirmDialog";
import { money, problemMessage } from "../../shared/format";
import { ProductDetailModal } from "./ProductDetailModal";
import { productService } from "./productService";

const columns = ["Producto", "Categoría", "Proveedor", "Precio", "Stock", "Estado"];
const pageSizes = [5, 10, 20, 50, 100];

export function ProductListPage() {
  const [categories, setCategories] = useState<Category[]>([]);
  const [page, setPage] = useState<ProductPage | null>(null);
  const [search, setSearch] = useState("");
  const [appliedSearch, setAppliedSearch] = useState("");
  const [categoryId, setCategoryId] = useState("");
  const [discontinued, setDiscontinued] = useState("");
  const [currentPage, setCurrentPage] = useState(1);
  const [pageSize, setPageSize] = useState(10);
  const [error, setError] = useState("");
  const [reloadKey, setReloadKey] = useState(0);
  const [detailId, setDetailId] = useState<string | null>(null);
  const [pendingDelete, setPendingDelete] = useState<{ id: string; name: string } | null>(null);
  const [removing, setRemoving] = useState(false);

  useEffect(() => {
    productService.categories().then(setCategories).catch(() => setCategories([]));
  }, []);

  useEffect(() => {
    productService.list({ page: currentPage, pageSize, search: appliedSearch, categoryId, discontinued })
      .then((response) => { setPage(response); setError(""); })
      .catch((error: unknown) => setError(problemMessage(error)));
  }, [appliedSearch, categoryId, discontinued, currentPage, pageSize, reloadKey]);

  async function confirmRemove() {
    if (!pendingDelete) {
      return;
    }
    setRemoving(true);
    try {
      await productService.remove(pendingDelete.id);
      setReloadKey((value) => value + 1);
    } catch (error: unknown) {
      setError(problemMessage(error));
    } finally {
      setPendingDelete(null);
      setRemoving(false);
    }
  }

  return (
    <section>
      <div className="page-head">
        <div><p className="eyebrow">Inventario</p><h2>Productos</h2></div>
        <div className="row-actions"><Link className="button" to="/productos/nuevo">Crear producto</Link><Link className="button ghost" to="/productos/carga">Carga masiva</Link></div>
      </div>
      <form className="filters" onSubmit={(event) => { event.preventDefault(); setCurrentPage(1); setAppliedSearch(search.trim()); }}>
        <div><input value={search} onChange={(event) => setSearch(event.target.value)} placeholder="Buscar por nombre o unidad" /></div>
        <div><select value={categoryId} onChange={(event) => { setCategoryId(event.target.value); setCurrentPage(1); }}><option value="">Todas las categorías</option>{categories.map((category) => <option key={category.id} value={category.id}>{category.name}</option>)}</select></div>
        <div><select value={discontinued} onChange={(event) => { setDiscontinued(event.target.value); setCurrentPage(1); }}><option value="">Activos y descontinuados</option><option value="false">Solo activos</option><option value="true">Solo descontinuados</option></select></div>
        <div><button type="submit">Buscar</button></div>
      </form>
      {error ? <p className="error">{error}</p> : null}
      <div className="table-wrap">
        <table>
          <thead><tr>{columns.map((label) => <th key={label}>{label}</th>)}<th><span className="sr-only">Acciones</span></th></tr></thead>
          <tbody>
            {page?.items.map((product) => (
              <tr key={product.productId}>
                <td><Link to={`/productos/${product.productId}`}>{product.productName}</Link><small>{product.quantityPerUnit}</small></td>
                <td>{product.categoryName}</td><td>{product.supplierName}</td><td>{money(product.unitPrice)}</td><td>{product.unitsInStock}</td>
                <td>{product.discontinued ? "Descontinuado" : "Activo"}</td>
                <td className="row-actions"><button type="button" className="linkish" onClick={() => setDetailId(product.productId)}>Ver</button><Link to={`/productos/${product.productId}/editar`}>Editar</Link><button type="button" className="linkish" onClick={() => setPendingDelete({ id: product.productId, name: product.productName })}>Eliminar</button></td>
              </tr>
            ))}
            {page?.items.length === 0 ? <tr><td colSpan={7}>No hay productos con esos filtros. Crea categorías SERVIDORES y CLOUD y lanza una carga.</td></tr> : null}
          </tbody>
        </table>
      </div>
      {page ? <div className="pager"><label className="pager-size"><span>Registros por página</span><select value={pageSize} onChange={(event) => { setPageSize(Number(event.target.value)); setCurrentPage(1); }}>{pageSizes.map((size) => <option key={size} value={size}>{size}</option>)}</select></label><span>total de registros {page.totalCount.toLocaleString("es-CO")} — página {page.page} de {Math.max(page.totalPages, 1)}</span><div className="pager-nav"><button type="button" aria-label="Primera" disabled={page.page <= 1} onClick={() => setCurrentPage(1)}>|&lt;</button><button type="button" aria-label="Anterior" disabled={page.page <= 1} onClick={() => setCurrentPage((value) => value - 1)}>&lt;</button><button type="button" aria-label="Siguiente" disabled={page.page >= page.totalPages} onClick={() => setCurrentPage((value) => value + 1)}>&gt;</button><button type="button" aria-label="Última" disabled={page.page >= page.totalPages} onClick={() => setCurrentPage(Math.max(page.totalPages, 1))}>&gt;|</button></div></div> : null}
      {detailId ? <ProductDetailModal productId={detailId} onClose={() => setDetailId(null)} /> : null}
      {pendingDelete ? <ConfirmDialog title="Eliminar producto" message={`¿Eliminar ${pendingDelete.name}? Esta acción no se puede deshacer.`} confirmLabel="Eliminar" pending={removing} onConfirm={() => { void confirmRemove(); }} onCancel={() => setPendingDelete(null)} /> : null}
    </section>
  );
}
