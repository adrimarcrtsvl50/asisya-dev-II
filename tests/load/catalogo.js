// Prueba de carga del catálogo (k6).
//
// Con el stack levantado (docker compose up --build --scale backend=3):
//
//   docker compose --profile carga run --rm k6
//
// Qué hace:
//   1. Inicia sesión una sola vez, crea SERVIDORES y CLOUD si faltan y completa el catálogo
//      hasta SEED_COUNT productos con POST /Product.
//   2. Durante DURATION, VUS usuarios leen el catálogo (primera página, páginas profundas,
//      filtros, búsqueda y detalle con ETag) mientras otro flujo crea, edita y borra productos,
//      lo que obliga a invalidar la caché en todas las réplicas.
//   3. Falla si no se cumplen los umbrales de abajo.
//
// Variables: BASE_URL, API_USER, API_PASSWORD, SEED_COUNT, VUS, DURATION.
import http from "k6/http";
import { check, fail } from "k6";

const BASE_URL = (__ENV.BASE_URL || "http://localhost:8080").replace(/\/+$/, "");
const API_USER = __ENV.API_USER || "admin";
// En el servicio k6 del compose la contraseña llega desde deploy/demo.env.
const API_PASSWORD = __ENV.API_PASSWORD || __ENV.Seed__AdminPassword;
const SEED_COUNT = Number(__ENV.SEED_COUNT || 100000);
const VUS = Number(__ENV.VUS || 30);
const DURATION = __ENV.DURATION || "40s";

const MAX_PER_REQUEST = 100000;
const PAGE_SIZE = 20;
const REGIONS = ["bogota", "madrid", "virginia", "frankfurt", "saopaulo"];
const SORTS = ["createdAt", "name", "price", "stock"];

export const options = {
  scenarios: {
    lectura: {
      executor: "ramping-vus",
      exec: "leer",
      startVUs: 0,
      stages: [
        { duration: "10s", target: VUS },
        { duration: DURATION, target: VUS },
        { duration: "5s", target: 0 }
      ],
      gracefulRampDown: "5s"
    },
    escritura: {
      executor: "constant-arrival-rate",
      exec: "escribir",
      rate: 2,
      timeUnit: "1s",
      startTime: "5s",
      duration: DURATION,
      preAllocatedVUs: 4,
      maxVUs: 12
    }
  },
  thresholds: {
    http_req_failed: ["rate<0.01"],
    checks: ["rate>0.99"],
    "http_req_duration{operacion:primera_pagina}": ["p(95)<300"],
    "http_req_duration{operacion:pagina_profunda}": ["p(95)<400"],
    "http_req_duration{operacion:filtro}": ["p(95)<400"],
    "http_req_duration{operacion:busqueda}": ["p(95)<600"],
    "http_req_duration{operacion:detalle}": ["p(95)<200"],
    "http_req_duration{operacion:sin_cambios}": ["p(95)<200"],
    "http_req_duration{operacion:escritura}": ["p(95)<400"]
  }
};

function headers(token, extra) {
  return Object.assign({ Authorization: `Bearer ${token}`, "Content-Type": "application/json" }, extra || {});
}

function pick(items) {
  return items[Math.floor(Math.random() * items.length)];
}

export function setup() {
  if (!API_PASSWORD) {
    fail("Falta la contraseña: define API_PASSWORD (o Seed__AdminPassword).");
  }

  const login = http.post(`${BASE_URL}/Auth/login`, JSON.stringify({ username: API_USER, password: API_PASSWORD }), {
    headers: { "Content-Type": "application/json" },
    tags: { operacion: "preparacion" }
  });
  if (login.status !== 200) {
    fail(`No se pudo iniciar sesión: ${login.status} ${login.body}`);
  }

  const token = login.json("accessToken");
  const params = { headers: headers(token), tags: { operacion: "preparacion" }, timeout: "180s" };

  for (const name of ["SERVIDORES", "CLOUD"]) {
    const created = http.post(
      `${BASE_URL}/Category`,
      JSON.stringify({ name, description: `Categoría ${name}` }),
      Object.assign({ responseCallback: http.expectedStatuses(201, 409) }, params)
    );
    if (created.status !== 201 && created.status !== 409) {
      fail(`POST /Category ${name} respondió ${created.status}`);
    }
  }

  const categories = http.get(`${BASE_URL}/Category`, params).json();
  const suppliers = http.get(`${BASE_URL}/Supplier`, params).json();
  let total = http.get(`${BASE_URL}/Products?pageSize=1`, params).json("totalCount");

  while (total < SEED_COUNT) {
    const count = Math.min(MAX_PER_REQUEST, SEED_COUNT - total);
    const load = http.post(`${BASE_URL}/Product`, JSON.stringify({ count, mode: "sync" }), params);
    if (load.status !== 200) {
      fail(`POST /Product respondió ${load.status}: ${load.body}`);
    }
    console.log(`Carga de ${count} productos: ${load.timings.duration.toFixed(0)} ms`);
    total += load.json("insertedCount");
  }

  console.log(`Catálogo con ${total} productos; ${VUS} usuarios durante ${DURATION} contra ${BASE_URL}`);
  return {
    token,
    total,
    categoryIds: categories.map((category) => category.id),
    supplierId: suppliers[0].id
  };
}

function list(data, query, operacion) {
  // La etiqueta "name" agrupa las métricas por ruta y no por cada combinación de parámetros.
  const response = http.get(`${BASE_URL}/Products?${query}`, {
    headers: headers(data.token),
    tags: { operacion, name: "GET /Products" }
  });
  check(response, {
    [`${operacion}: 200`]: (r) => r.status === 200,
    [`${operacion}: trae el total`]: (r) => r.status === 200 && r.json("totalCount") >= 0
  });
  return response;
}

export function leer(data) {
  const pages = Math.max(1, Math.floor(data.total / PAGE_SIZE));

  // La portada del catálogo: la consulta más repetida, servida desde la caché compartida.
  const first = list(data, `pageSize=${PAGE_SIZE}`, "primera_pagina");

  // Una página cualquiera con otro orden: casi siempre llega a la base.
  const page = 1 + Math.floor(Math.random() * pages);
  list(data, `page=${page}&pageSize=${PAGE_SIZE}&sortBy=${pick(SORTS)}&descending=${Math.random() < 0.5}`, "pagina_profunda");

  // Filtro por categoría y rango de precio.
  const minPrice = Math.floor(Math.random() * 400);
  list(
    data,
    `categoryId=${pick(data.categoryIds)}&minPrice=${minPrice}&maxPrice=${minPrice + 2000}&sortBy=price&descending=false&pageSize=${PAGE_SIZE}`,
    "filtro"
  );

  // Búsqueda por texto: no se guarda en caché, la resuelven los índices de trigramas.
  const term = `${pick(REGIONS)}-${1 + Math.floor(Math.random() * 99999)}`;
  list(data, `search=${term}&pageSize=${PAGE_SIZE}`, "busqueda");

  // Detalle con la foto de la categoría y, después, la misma lectura condicionada por su ETag.
  const items = first.status === 200 ? first.json("items") : [];
  if (items.length > 0) {
    const id = pick(items).productId;
    // Otro usuario pudo borrar el producto entre el listado y el detalle: 404 también es correcto.
    const detail = http.get(`${BASE_URL}/Products/${id}`, {
      headers: headers(data.token),
      tags: { operacion: "detalle", name: "GET /Products/{id}" },
      responseCallback: http.expectedStatuses(200, 404)
    });
    check(detail, { "detalle: 200 o 404": (r) => r.status === 200 || r.status === 404 });

    if (detail.status === 200) {
      check(detail, { "detalle: trae la foto de la categoría": (r) => String(r.json("categoryPicture")).startsWith("data:image/") });
      const unchanged = http.get(`${BASE_URL}/Products/${id}`, {
        headers: headers(data.token, { "If-None-Match": detail.headers["Etag"] }),
        tags: { operacion: "sin_cambios", name: "GET /Products/{id}" },
        responseCallback: http.expectedStatuses(200, 304, 404)
      });
      check(unchanged, { "sin cambios: 304 (o 200/404 si alguien lo modificó)": (r) => [200, 304, 404].includes(r.status) });
    }
  }
}

export function escribir(data) {
  const write = (name) => ({ headers: headers(data.token), tags: { operacion: "escritura", name } });
  const body = {
    productName: `Carga k6 ${__VU}-${__ITER}`,
    supplierId: data.supplierId,
    categoryId: pick(data.categoryIds),
    quantityPerUnit: "1 unidad",
    unitPrice: 100,
    unitsInStock: 5
  };

  const created = http.post(`${BASE_URL}/Products`, JSON.stringify(body), write("POST /Products"));
  if (!check(created, { "alta: 201": (r) => r.status === 201 })) {
    return;
  }

  const id = created.json("productId");
  const updated = http.put(
    `${BASE_URL}/Products/${id}`,
    JSON.stringify(Object.assign({}, body, { unitPrice: 120 })),
    { headers: headers(data.token, { "If-Match": created.headers["Etag"] }), tags: { operacion: "escritura", name: "PUT /Products/{id}" } }
  );
  check(updated, { "edición con If-Match: 200": (r) => r.status === 200 });

  const deleted = http.del(`${BASE_URL}/Products/${id}`, null, write("DELETE /Products/{id}"));
  check(deleted, { "borrado: 204": (r) => r.status === 204 });
}
