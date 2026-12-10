export type LoginResponse = {
  accessToken?: string;
  token?: string;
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
};

export type Supplier = {
  id: string;
  companyName: string;
  contactName: string;
  city: string;
  country: string;
};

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
  categoryPicture: string;
  categoryPictureBase64?: string | null;
};

export type ProductPage = {
  items: Product[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
};

export type BulkResult = {
  status: string;
  created: number;
  elapsedMilliseconds: number;
  strategy: string;
  jobId: string | null;
};

export type BulkJob = {
  id: string;
  quantity: number;
  status: string;
  created: number;
  elapsedMilliseconds: number;
  error: string | null;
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
