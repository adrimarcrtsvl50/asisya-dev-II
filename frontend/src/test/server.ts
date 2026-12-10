import { http, HttpResponse } from "msw";
import { setupServer } from "msw/node";
import type { Category, Product, ProductDetail, ProductPage, Supplier } from "../services/types";

/** Ruta de la API tal como la llama la SPA (prefijo /api, cualquier origen). */
export const api = (path: string) => `*/api${path}`;

export const SERVERS_ID = "7cc2d1de-cfdd-4f55-89ee-3de256163947";
export const CLOUD_ID = "784c154f-9fc2-4304-9e92-d915710562f4";
export const SUPPLIER_ID = "8f1b1a4e-6c2d-4a7e-9b11-2d6f0a9c1001";
export const PRODUCT_ID = "0b0b3f6e-2b1f-4d0c-9f2a-1c2d3e4f5a6b";

export const categories: Category[] = [
  {
    id: CLOUD_ID,
    name: "CLOUD",
    description: "Servicios elásticos",
    hasPicture: true,
    pictureContentType: "image/svg+xml",
    pictureUrl: `/Category/${CLOUD_ID}/picture`
  },
  {
    id: SERVERS_ID,
    name: "SERVIDORES",
    description: "Infraestructura física",
    hasPicture: true,
    pictureContentType: "image/svg+xml",
    pictureUrl: `/Category/${SERVERS_ID}/picture`
  }
];

export const suppliers: Supplier[] = [
  { id: SUPPLIER_ID, companyName: "Andes Rack", contactName: "Laura Méndez", city: "Bogotá", country: "Colombia" }
];

export function product(overrides: Partial<Product> = {}): Product {
  return {
    productId: PRODUCT_ID,
    productName: "ProLiant bogota-1",
    supplierId: SUPPLIER_ID,
    supplierName: "Andes Rack",
    categoryId: SERVERS_ID,
    categoryName: "SERVIDORES",
    quantityPerUnit: "1U rack",
    unitPrice: 3450,
    unitsInStock: 25,
    unitsOnOrder: 2,
    reorderLevel: 5,
    discontinued: false,
    createdAt: "2026-12-09T15:00:00Z",
    ...overrides
  };
}

export function detail(overrides: Partial<ProductDetail> = {}): ProductDetail {
  return {
    ...product(),
    categoryDescription: "Infraestructura física",
    categoryPicture: "data:image/svg+xml;base64,PHN2Zy8+",
    categoryPictureUrl: `/Category/${SERVERS_ID}/picture`,
    version: 712,
    ...overrides
  };
}

export function page(items: Product[], overrides: Partial<ProductPage> = {}): ProductPage {
  return { items, page: 1, pageSize: 10, totalCount: items.length, totalPages: 1, ...overrides };
}

// Respuestas por defecto. Cada prueba sustituye las que necesita con server.use(...).
export const server = setupServer(
  http.get(api("/Category"), () => HttpResponse.json(categories)),
  http.get(api("/Supplier"), () => HttpResponse.json(suppliers)),
  http.get(api("/Products"), () => HttpResponse.json(page([product()]))),
  http.get(api("/Products/:id"), () => HttpResponse.json(detail(), { headers: { ETag: '"712"' } }))
);
