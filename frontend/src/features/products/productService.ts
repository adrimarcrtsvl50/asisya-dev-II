import { httpClient } from "../../api/httpClient";
import type { BulkJob, BulkResult, Category, ProductDetail, ProductInput, ProductPage, Supplier } from "../../services/types";

export type ProductQuery = {
  page: number;
  pageSize?: number;
  search?: string;
  categoryId?: string;
  categoryName?: string;
  discontinued?: string;
};

function dataOf<T>(path: string) {
  return httpClient.get<T>(path).then((response) => response.data);
}

export const productService = {
  categories: () => dataOf<Category[]>("/Category"),
  suppliers: () => dataOf<Supplier[]>("/Supplier"),
  detail: (id: string) => dataOf<ProductDetail>(`/Products/${id}`),
  bulkJob: (id: string) => dataOf<BulkJob>(`/Product/jobs/${id}`),
  remove: (id: string) => httpClient.delete(`/Products/${id}`),
  create: (input: ProductInput) => httpClient.post<ProductDetail>("/Products", input).then((response) => response.data),
  update: (id: string, input: ProductInput) => httpClient.put<ProductDetail>(`/Products/${id}`, input).then((response) => response.data),
  bulk: (count: number, mode: string) => httpClient.post<BulkResult>("/Product", {
    generateRandomCount: count, categories: ["SERVIDORES", "CLOUD"], mode
  }).then((response) => response.data),
  list(query: ProductQuery) {
    const params = new URLSearchParams({ page: String(query.page), pageSize: String(query.pageSize ?? 8), sortBy: "productName", descending: "false" });
    for (const [key, value] of Object.entries({ search: query.search, categoryId: query.categoryId, categoryName: query.categoryName, discontinued: query.discontinued })) {
      if (value) {
        params.set(key, value);
      }
    }
    return dataOf<ProductPage>(`/Products?${params.toString()}`);
  }
};
