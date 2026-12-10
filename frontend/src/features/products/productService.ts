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

async function get<T>(path: string, signal?: AbortSignal): Promise<T> {
  const response = await httpClient.get<T>(path, { signal });
  return response.data;
}

export const productService = {
  categories: (signal?: AbortSignal) => get<Category[]>("/Category", signal),

  suppliers: (signal?: AbortSignal) => get<Supplier[]>("/Supplier", signal),

  async list(filters: ProductFilters, signal?: AbortSignal): Promise<ProductPage> {
    const params: Record<string, string | number | boolean> = {
      page: filters.page,
      pageSize: filters.pageSize,
      sortBy: "name",
      descending: false
    };
    if (filters.search) {
      params.search = filters.search;
    }
    if (filters.categoryId) {
      params.categoryId = filters.categoryId;
    }
    if (filters.discontinued) {
      params.discontinued = filters.discontinued;
    }

    const response = await httpClient.get<ProductPage>("/Products", { params, signal });
    return response.data;
  },

  async detail(id: string, signal?: AbortSignal): Promise<LoadedProduct> {
    const response = await httpClient.get<ProductDetail>(`/Products/${id}`, { signal });
    return { product: response.data, etag: String(response.headers["etag"] ?? "") };
  },

  async create(input: ProductInput): Promise<ProductDetail> {
    const response = await httpClient.post<ProductDetail>("/Products", input);
    return response.data;
  },

  async update(id: string, input: ProductInput, etag?: string): Promise<ProductDetail> {
    const headers = etag ? { "If-Match": etag } : undefined;
    const response = await httpClient.put<ProductDetail>(`/Products/${id}`, input, { headers });
    return response.data;
  },

  async remove(id: string): Promise<void> {
    await httpClient.delete(`/Products/${id}`);
  },

  async createCategory(name: string, description: string): Promise<Category> {
    const response = await httpClient.post<Category>("/Category", { name, description });
    return response.data;
  },

  async generate(count: number, mode: BulkMode): Promise<BulkResult> {
    const response = await httpClient.post<BulkResult>("/Product", { count, categories: DEFAULT_CATEGORIES, mode });
    return response.data;
  },

  job: (id: string, signal?: AbortSignal) => get<BulkJob>(`/Product/jobs/${id}`, signal)
};
