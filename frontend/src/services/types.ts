export type LoginResponse = {
  accessToken: string;
  expiresAt: string;
  tokenType: string;
  username: string;
  role: string;
};

export type Category = {
  id: string;
  name: string;
  description: string;
  hasPicture: boolean;
  pictureContentType: string;
  pictureUrl: string;
};

export type Supplier = { id: string; companyName: string; contactName: string; city: string; country: string };

export type Product = {
  productId: string;
  productName: string;
  supplierId: string;
  supplierName: string;
  categoryId: string;
  categoryName: string;
  quantityPerUnit: string;
  unitPrice: number;
  unitsInStock: number;
  unitsOnOrder: number;
  reorderLevel: number;
  discontinued: boolean;
  createdAt: string;
};

export type ProductDetail = Product & {
  categoryDescription: string | null;
  /** Foto de la categoría como data URI, lista para un <img>. */
  categoryPicture: string;
  categoryPictureUrl: string;
  version: number;
};

export type ProductPage = {
  items: Product[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
  /** Totales por estado entre todos los registros filtrados. Faltan en respuestas guardadas antes de existir. */
  activeCount?: number | null;
  discontinuedCount?: number | null;
  /** Registros filtrados con existencias iguales o menores a su punto de reorden. */
  lowStockCount?: number | null;
};

export type ProductInput = {
  productName: string;
  supplierId: string;
  categoryId: string;
  quantityPerUnit: string;
  unitPrice: number;
  unitsInStock: number;
  unitsOnOrder: number;
  reorderLevel: number;
  discontinued: boolean;
};

export type BulkMode = "sync" | "async";

export type BulkResult = {
  status: string;
  requestedCount: number;
  insertedCount: number;
  elapsedMilliseconds: number;
  strategy: string;
  jobId: string | null;
};

export type BulkJob = {
  id: string;
  status: "Queued" | "Running" | "Completed" | "Failed";
  requestedCount: number;
  insertedCount: number;
  elapsedMilliseconds: number;
  error: string | null;
};

/** Cuerpo de error de la API (application/problem+json). */
export type Problem = { status?: number; title?: string; detail?: string; errors?: Record<string, string[]> };
