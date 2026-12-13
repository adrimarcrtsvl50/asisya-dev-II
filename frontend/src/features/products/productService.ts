import { httpClient } from "../../api/httpClient";
import type {
  BulkJob,
  BulkMode,
  BulkResult,
  Category,
  ProductDetail,
  ProductInput,
  ProductPage,
  Supplier
} from "../../services/types";

export type ProductFilters = {
  page: number;
  pageSize: number;
  search: string;
  categoryId: string;
  discontinued: string;
};

export type LoadedProduct = {
  product: ProductDetail;
  /** Versión leída. Se devuelve en If-Match al guardar para no pisar cambios ajenos. */
  etag: string;
};

export const DEFAULT_CATEGORIES = ["SERVIDORES", "CLOUD"];

/**
 * La API solo acepta búsquedas con al menos tres letras o números seguidos: es lo mínimo que su
 * índice de texto puede aprovechar. Se comprueba aquí para avisar sin hacer la solicitud.
 */
export function isSearchable(text: string): boolean {
  return /[\p{L}\p{N}]{3}/u.test(text);
}

async function body<T>(pending: Promise<{ data: T }>): Promise<T> {
  return (await pending).data;
}

function get<T>(path: string, signal?: AbortSignal, params?: Record<string, string | number | boolean>) {
  return body(httpClient.get<T>(path, { params, signal }));
}

export const productService = {
  categories: (signal?: AbortSignal) => get<Category[]>("/Category", signal),
  suppliers: (signal?: AbortSignal) => get<Supplier[]>("/Supplier", signal),
  list(filters: ProductFilters, signal?: AbortSignal) {
    const params: Record<string, string | number | boolean> = {
      page: filters.page,
      pageSize: filters.pageSize,
      sortBy: "name",
      descending: false
    };
    for (const key of ["search", "categoryId", "discontinued"] as const) {
      if (filters[key]) params[key] = filters[key];
    }
    return get<ProductPage>("/Products", signal, params);
  },
  async detail(id: string, signal?: AbortSignal): Promise<LoadedProduct> {
    const response = await httpClient.get<ProductDetail>(`/Products/${id}`, { signal });
    return { product: response.data, etag: String(response.headers["etag"] ?? "") };
  },
  create: (input: ProductInput) => body(httpClient.post<ProductDetail>("/Products", input)),
  update(id: string, input: ProductInput, etag?: string) {
    const headers = etag ? { "If-Match": etag } : undefined;
    return body(httpClient.put<ProductDetail>(`/Products/${id}`, input, { headers }));
  },
  async remove(id: string) {
    await httpClient.delete(`/Products/${id}`);
  },
  createCategory: (name: string, description: string) =>
    body(httpClient.post<Category>("/Category", { name, description })),
  generate: (count: number, mode: BulkMode) =>
    body(httpClient.post<BulkResult>("/Product", { count, categories: DEFAULT_CATEGORIES, mode })),
  job: (id: string, signal?: AbortSignal) => get<BulkJob>(`/Product/jobs/${id}`, signal)
};
