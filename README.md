# Asisya — catálogo de productos

Repositorio: https://github.com/adrimarcrtsvl50/asisya-dev-II

API REST en .NET 8 y SPA en React para categorías y productos. El diseño separa dominio, casos de uso, persistencia y HTTP para que cada pieza se pueda probar y sustituir.

- [Decisiones arquitectónicas](#arquitectura-y-decisiones-técnicas)
- [Clonar, construir y ejecutar en local](#clonar-construir-y-ejecutar-en-local)
- [Escalabilidad horizontal en cloud](#escalabilidad-horizontal-en-cloud)

## Arquitectura y decisiones técnicas

Arquitectura limpia (hexagonal): los casos de uso dependen de puertos y la infraestructura los implementa.

```
backend/AsisyaProducts.sln
backend/src/Domain            entidades, invariantes y puertos de persistencia
backend/src/Application       casos de uso, DTOs, validación y mapeo explícito
backend/src/Infrastructure    EF Core, PostgreSQL, COPY masivo, caché, cola y JWT
backend/src/Api               controladores, autenticación y composición
backend/tests/UnitTests       servicios y mapeos
backend/tests/IntegrationTests flujo HTTP contra PostgreSQL real (Testcontainers)
frontend                      SPA React + TypeScript
```

`Domain` no referencia ningún otro proyecto. Los controladores no devuelven entidades: los servicios mapean a DTOs en `Application/Mapping` y `Application/Dtos`. No hay AutoMapper.

El enunciado nombra conceptos de Angular. La SPA pedida es React:

| En el enunciado | En este proyecto |
| --- | --- |
| `AppRoutingModule` | `frontend/src/routes/AppRouter.tsx` y `frontend/src/routes/products.routes.tsx` |
| `AuthGuard` | `frontend/src/auth/AuthGuard.tsx` |
| Interceptor HTTP | `frontend/src/api/httpClient.ts` (`Authorization: Bearer`) |
| Reactive Forms | React Hook Form + Zod en `ProductFormPage` |

El login guarda el JWT en `localStorage`. Si la API responde 401, el interceptor cierra la sesión y vuelve a `/login`.

### Modelo relacional

Inspirado en Northwind. La clave del catálogo es `Guid`, no un `int` identity, para que el `COPY` de 100.000 filas no compita por una secuencia. Los DTO exponen `productId`, `categoryId` y `supplierId`.

- `categories`: nombre, descripción y `picture` (`bytea`) con su content type. SERVIDORES y CLOUD reciben un SVG si no se envía foto.
- `suppliers`: proveedor obligatorio, con contacto, dirección, teléfono y página. El arranque siembra Andes Rack y Nube Andina.
- `products`: nombre, proveedor, categoría, cantidad por unidad, precio `numeric(18,2)`, stock, unidades pedidas, punto de reorden y descontinuado.
- `customers`, `employees`, `shippers`, `orders` y `order_details`: el resto del diagrama. El detalle de pedido tiene clave compuesta `(order_id, product_id)`.
- `users`: el usuario `admin`, con la contraseña hasheada.

Hay índices por categoría, proveedor, nombre, precio, stock y descontinuado, un índice compuesto `(category_id, discontinued, unit_price)` y un índice `pg_trgm` sobre el nombre para la búsqueda `ILIKE`.

`GET /Products` usa `AsNoTracking` y no lee la foto. `GET /Products/{id}` sí la devuelve, como data URI y como `categoryPictureBase64`. El listado y el detalle pasan por `IMemoryCache`; crear, editar, borrar o terminar una carga invalida la versión de la caché.

`POST /Product` inserta con el import binario de Npgsql en lotes de 2.500. Acepta `generateRandomCount`, `count`, `quantity` o `bulkCount`, y `targetCategoryNames` como alias de `categories`. `mode` es `sync` (200 al terminar) o `async` (202 y consulta en `/Product/jobs/{id}`).

Las rutas del enunciado conviven con el prefijo `/api`. El login y `/health` son públicos. El resto del catálogo exige `Authorization: Bearer`.

| Método | Ruta | Uso |
| --- | --- | --- |
| POST | `/Auth/login` y `/api/auth/login` | Devuelve el JWT (`accessToken` y el alias `token`) |
| POST | `/Category` | Crea una categoría. La foto puede ir en `pictureBase64` |
| GET | `/Category` | Lista categorías |
| GET | `/Supplier` | Lista los proveedores sembrados |
| POST | `/Product` | Un producto, un lote `items` o una generación aleatoria |
| GET | `/Product/jobs/{id}` | Estado de una carga `async` |
| GET | `/Products` | Paginación, búsqueda, filtros y orden |
| GET | `/Products/{id}` | Detalle con la foto de la categoría |
| POST | `/Products` | Alta individual, la que usa el formulario |
| PUT | `/Products/{id}` | Actualización |
| DELETE | `/Products/{id}` | Borrado |

Filtros de `GET /Products`: `page`, `pageSize` (máximo 100), `search` o `productName`, `categoryId`, `categoryName`, `minPrice`, `maxPrice`, `minStock`, `maxStock`, `discontinued`, `sortBy` y `descending`.

## Ejecución rápida con Docker

Requisito: Docker.

```bash
docker compose up --build
```

| Servicio | URL |
| --- | --- |
| API y Swagger | http://localhost:8080/swagger |
| Frontend React (Nginx) | http://localhost:3000 |
| PostgreSQL | `localhost:5432` |

PostgreSQL: base `asisya`, usuario `asisya`, contraseña `asisya`. La API lee esa cadena en `ConnectionStrings:Default` (`ConnectionStrings__Default` dentro de Compose).

JWT de los contenedores: emisor `AsisyaApi`, audiencia `AsisyaClient`, vigencia 8 horas. La clave está en `docker-compose.yml` (`Jwt__Key`).

Usuario de la aplicación: `admin` / `Admin123!`. La contraseña está hasheada en `users`. No se lee de `Auth:DefaultPassword`.

Al arrancar, la API aplica las migraciones y siembra el usuario y los proveedores. Nginx reenvía las rutas de React a `index.html`, así que recargar `/productos` no devuelve 404.

`npm run dev` sigue en http://localhost:5173. Ese origen y el puerto 3000 están permitidos por CORS.

## Clonar, construir y ejecutar en local

Requisitos: .NET 8 SDK, Node.js 22 y Docker (para PostgreSQL y para las pruebas de integración).

### Clonar

```bash
git clone https://github.com/adrimarcrtsvl50/asisya-dev-II.git
cd asisya-dev-II
```

### Construir

```bash
dotnet build backend/AsisyaProducts.sln
```

```bash
cd frontend
npm ci
npm run build
```

`npm run build` deja la SPA en `frontend/dist`. Para desarrollarla con recarga, el paso de ejecutar usa `npm run dev` en lugar de servir esa carpeta.

### Ejecutar

Base de datos:

```bash
docker compose up db -d
```

La API aplica las migraciones al arrancar y siembra el usuario y los proveedores. Para migrar a mano:

```bash
dotnet tool install --global dotnet-ef
dotnet ef database update --project backend/src/Infrastructure/Asisya.Infrastructure.csproj --startup-project backend/src/Api/Asisya.Api.csproj
```

API, desde la raíz del repositorio:

```bash
dotnet run --project backend/src/Api/Asisya.Api.csproj --urls http://localhost:8080
```

Frontend, en otra terminal:

```bash
cd frontend
npm run dev
```

La SPA queda en http://localhost:5173 y la API en http://localhost:8080/swagger. En local el JWT sale de `appsettings.json`: emisor `asisya`, audiencia `asisya-clients`, 120 minutos. El usuario es `admin` / `Admin123!`.

Pruebas, con el daemon de Docker en ejecución. Las de integración levantan PostgreSQL 16 con Testcontainers:

```bash
dotnet test backend/AsisyaProducts.sln
```

## Flujo de prueba recomendado

1. Inicia sesión en `POST /api/auth/login` o en la pantalla de Login. El cuerpo es `{ "username": "admin", "password": "Admin123!" }`. La SPA guarda el token en `localStorage` y el interceptor lo envía en cada request.
2. Crea las categorías. Si no envías foto, la API genera un SVG.

```bash
curl -X POST http://localhost:8080/Category \
  -H "Authorization: Bearer TOKEN" \
  -H "Content-Type: application/json" \
  -d "{\"name\":\"SERVIDORES\",\"description\":\"Infraestructura física\"}"

curl -X POST http://localhost:8080/Category \
  -H "Authorization: Bearer TOKEN" \
  -H "Content-Type: application/json" \
  -d "{\"name\":\"CLOUD\",\"description\":\"Servicios elásticos\"}"
```

3. Carga 100.000 productos. `targetCategoryNames` es alias de `categories`.

```bash
curl -X POST http://localhost:8080/Product \
  -H "Authorization: Bearer TOKEN" \
  -H "Content-Type: application/json" \
  -d "{\"generateRandomCount\":100000,\"targetCategoryNames\":[\"SERVIDORES\",\"CLOUD\"],\"mode\":\"sync\"}"
```

`mode: "async"` responde 202. El estado se consulta en `GET /Product/jobs/{id}`. La pantalla Carga masiva hace el mismo recorrido.

4. Consulta el catálogo y modifica un producto.

- `GET /Products?page=1&pageSize=10&search=atlas&categoryName=CLOUD`
- `GET /Products/{id}` y comprueba que `categoryPicture` empiece por `data:image` y que `categoryPictureBase64` venga informado.
- `PUT /Products/{id}` para marcarlo descontinuado.
- `DELETE /Products/{id}` y verifica el 404 posterior.

## Escalabilidad horizontal en cloud

La API no guarda sesión. Cualquier instancia valida el JWT, así que puede ir detrás de un balanceador (Nginx, un ALB o Cloudflare) sin afinidad de cliente.

Con más de una instancia hay que sacar de la memoria lo que hoy es local:

- `IMemoryCache` se cambia por Redis. `ICatalogCache` y `ICategoryCache` ya son puertos; el adaptador actual es el de un solo proceso.
- La cola `Channel` y el `BackgroundService` sirven en una instancia. El trabajo de 100.000 filas pasaría a RabbitMQ, Azure Service Bus o Kafka, y un worker aparte haría el `COPY`.
- PostgreSQL puede tener réplicas de lectura para `GET /Products`. Las escrituras siguen en el primario.
- La paginación está acotada a 100 filas y el `COPY` entra por lotes de 2.500, así que un listado no carga los 100.000 registros.

En un clúster se replica el contenedor de la API. PostgreSQL, Redis y el broker son compartidos. `/health` revisa la base y sirve para el balanceador.

## Decisiones que conviene poder explicar

- .NET 8 cumple con “.NET 7 en adelante” y es la línea LTS que el pipeline usa en GitHub Actions.
- PostgreSQL permite el import binario y `pg_trgm`.
- La foto vive en `bytea` y el detalle la entrega como data URI.
- La imagen de la API se publica como `Asisya.Api.dll` y corre con el usuario `app`, no como root.
- El workflow `.github/workflows/ci.yml` restaura, verifica el formato, compila, ejecuta pruebas unitarias y de integración, y construye las dos imágenes Docker. En el frontend comprueba los tipos con `tsc` y el build de Vite.
