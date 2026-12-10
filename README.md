# Asisya — catálogo de productos

[![CI](https://github.com/adrimarcrtsvl50/asisya-dev-II/actions/workflows/ci.yml/badge.svg)](https://github.com/adrimarcrtsvl50/asisya-dev-II/actions/workflows/ci.yml)

Repositorio: https://github.com/adrimarcrtsvl50/asisya-dev-II

Solución de la prueba técnica «Desarrollador II»: una API REST en **.NET 10** con arquitectura por
capas, **PostgreSQL**, autenticación **JWT** y una SPA en **React**, lista para levantarse con un
solo comando y para escalar a varias réplicas.

- [Inicio rápido](#inicio-rápido)
- [Recorrido de la prueba: SERVIDORES, CLOUD y 100.000 productos](#recorrido-de-la-prueba)
- [Qué pide la prueba y dónde está](#qué-pide-la-prueba-y-dónde-está)
- [Arquitectura y decisiones](#arquitectura-y-decisiones)
- [API](#api)
- [Seguridad](#seguridad)
- [Rendimiento y escalabilidad](#rendimiento-y-escalabilidad)
- [Configuración](#configuración)
- [Desarrollo local](#desarrollo-local)
- [Pruebas y calidad](#pruebas-y-calidad)
- [Integración continua](#integración-continua)
- [Límites conocidos](#límites-conocidos)

## Inicio rápido

Solo hace falta Docker (con Compose v2).

```bash
git clone https://github.com/adrimarcrtsvl50/asisya-dev-II.git
cd asisya-dev-II
docker compose up --build
```

El primer arranque compila las imágenes, crea el esquema y siembra las cuentas iniciales.

| Qué | Dirección |
|---|---|
| Aplicación web (SPA) | http://localhost:3000 |
| API y Swagger | http://localhost:8080/swagger |
| Estado de la API | http://localhost:8080/health/ready |
| PostgreSQL (solo desde la propia máquina) | `localhost:5432`, base `asisya` |

Cuentas de demostración (definidas en [`deploy/demo.env`](deploy/demo.env)):

| Usuario | Contraseña | Rol | Puede |
|---|---|---|---|
| `admin` | `Admin123!` | Admin | Todo |
| `editor` | `Editor123!` | Editor | Consultar, crear, editar y borrar; no puede lanzar cargas masivas |
| `lector` | `Lector123!` | Reader | Solo consultar |
| `servicio` | `Servicio123!` | Service | Consultar y lanzar cargas masivas (procesos internos) |

Con **tres réplicas** de la API repartidas por el nginx de borde:

```bash
docker compose up --build --scale backend=3
```

Comprobación automática del stack levantado (inicio de sesión, categorías, carga, listado, detalle y SPA):

```bash
bash deploy/smoke.sh
```

Si los puertos 3000, 8080 o 5432 están ocupados, crea un archivo `.env` en la raíz y vuelve a levantar:

```bash
WEB_PORT=13000
API_PORT=18080
DB_PORT=15432
```

En ese caso las direcciones cambian (`http://localhost:13000`, `http://localhost:18080`) y la
comprobación se lanza con `bash deploy/smoke.sh http://localhost:18080 http://localhost:13000`.

Para detener: `docker compose down` (añade `-v` para borrar también los datos).

## Recorrido de la prueba

El flujo que pide el enunciado, con `curl`. Lo mismo se puede hacer desde Swagger (botón
**Authorize**) o desde la aplicación web con el usuario `admin` (menú **Carga masiva**).

```bash
API=http://localhost:8080

# 1. Iniciar sesión y guardar el token
TOKEN=$(curl -s -X POST "$API/Auth/login" -H 'Content-Type: application/json' \
  -d '{"username":"admin","password":"Admin123!"}' | sed -n 's/.*"accessToken":"\([^"]*\)".*/\1/p')
AUTH="Authorization: Bearer $TOKEN"

# 2. Crear las categorías SERVIDORES y CLOUD (201 con Location; repetir el nombre da 409)
curl -s -i -X POST "$API/Category" -H "$AUTH" -H 'Content-Type: application/json' \
  -d '{"name":"SERVIDORES","description":"Servidores físicos"}'
curl -s -i -X POST "$API/Category" -H "$AUTH" -H 'Content-Type: application/json' \
  -d '{"name":"CLOUD","description":"Servicios en la nube"}'

# 3. Cargar 100.000 productos repartidos entre las dos categorías
curl -s -w '\n%{http_code} en %{time_total} s\n' -X POST "$API/Product" -H "$AUTH" \
  -H 'Content-Type: application/json' -d '{"count":100000}'

# 4. Listar con paginación, búsqueda, filtros y orden
curl -s "$API/Products?page=1&pageSize=5&search=bogota&sortBy=price&descending=false" -H "$AUTH"
curl -s "$API/Products?categoryName=CLOUD&minPrice=100&maxPrice=200&pageSize=5" -H "$AUTH"

# 5. Detalle de un producto, con la foto de su categoría
ID=$(curl -s "$API/Products?pageSize=1" -H "$AUTH" | sed -n 's/.*"productId":"\([^"]*\)".*/\1/p')
curl -s -i "$API/Products/$ID" -H "$AUTH"

# 6. La misma carga en segundo plano: responde 202 y el estado se consulta en Location
curl -s -i -X POST "$API/Product" -H "$AUTH" -H 'Content-Type: application/json' \
  -d '{"count":100000,"mode":"async"}'
```

Respuesta del paso 3, medida en el equipo descrito [más abajo](#cifras-medidas):

```json
{"status":"Completed","requestedCount":100000,"insertedCount":100000,"elapsedMilliseconds":3534,"strategy":"postgresql-binary-copy","jobId":null}
```

Hay más ejemplos listos para ejecutar en [`backend/src/Api/Asisya.Api.http`](backend/src/Api/Asisya.Api.http).

## Qué pide la prueba y dónde está

| Requisito | Cómo se resuelve | Dónde |
|---|---|---|
| API REST en .NET 7 o superior | .NET 10, controladores delgados | [`backend/src/Api`](backend/src/Api) |
| Arquitectura limpia o hexagonal | Domain → Application (puertos) ← Infrastructure, Api | [`backend/src`](backend/src), [ADR 0001](docs/adr/0001-arquitectura-por-capas.md) |
| DTO, sin exponer entidades | DTO y mapeadores explícitos; lo comprueba una prueba de arquitectura | [`Application/Dtos`](backend/src/Application/Dtos), [`ArchitectureTests`](backend/tests/UnitTests/Api/ArchitectureTests.cs) |
| PostgreSQL y EF Core con migraciones | Npgsql + EF Core 10, cuatro migraciones | [`Infrastructure/Persistence`](backend/src/Infrastructure/Persistence) |
| Modelo del diagrama | Productos, categorías, proveedores, pedidos, detalle, clientes, empleados y transportistas | [`Domain/Entities`](backend/src/Domain/Entities) |
| `POST /Category` (SERVIDORES, CLOUD, con foto) | 201 con `Location`; foto propia o una por defecto | [`CategoriesController`](backend/src/Api/Controllers/CategoriesController.cs) |
| `POST /Product` con 100.000 productos | `COPY` binario en una transacción, síncrono o en segundo plano | [`ProductBulkWriter`](backend/src/Infrastructure/Persistence/Repositories/ProductBulkWriter.cs), [ADR 0003](docs/adr/0003-carga-masiva-con-copy.md) |
| `GET /Products` con paginación, filtros y búsqueda | Orden estable, índices compuestos y trigramas | [`ProductRepository`](backend/src/Infrastructure/Persistence/Repositories/ProductRepository.cs), [ADR 0006](docs/adr/0006-consultas-paginacion-y-busqueda.md) |
| `GET /Products/{id}` con la foto de la categoría | Foto embebida (data URI) y también como recurso binario | [`ProductsController`](backend/src/Api/Controllers/ProductsController.cs) |
| `PUT` y `DELETE` de productos | Con `ETag` / `If-Match` opcional | [ADR 0007](docs/adr/0007-concurrencia-optimista.md) |
| Rendimiento: lotes, colas, asincronía, caché | Ver [Rendimiento y escalabilidad](#rendimiento-y-escalabilidad) | — |
| Escalado horizontal en la nube | API sin estado, Redis, cola durable, migrador aparte | [`docker-compose.yml`](docker-compose.yml), [`deploy/k8s`](deploy/k8s) |
| Seguridad con JWT | JWT, tres políticas por rol, límite de solicitudes | [`SecurityExtensions`](backend/src/Api/Extensions/SecurityExtensions.cs), [ADR 0008](docs/adr/0008-autenticacion-y-autorizacion.md) |
| Pruebas unitarias y de integración | Unitarias, de integración contra PostgreSQL y Redis reales, y del frontend | [`backend/tests`](backend/tests), [`frontend/src`](frontend/src) |
| Docker y docker-compose | Imágenes sin privilegios; un comando | [`docker-compose.yml`](docker-compose.yml) |
| CI con GitHub Actions | Formato, compilación, pruebas, stack y humo | [`.github/workflows/ci.yml`](.github/workflows/ci.yml) |
| Frontend: inicio de sesión, token en `localStorage`, interceptor y guarda de rutas | React 19 + Vite | [`frontend/src`](frontend/src) |
| Frontend: listado paginado y formularios | Listado con búsqueda y filtros, alta, edición, detalle y carga masiva | [`frontend/src/features`](frontend/src/features) |

## Arquitectura y decisiones

### Capas

```mermaid
flowchart LR
    Api["Api<br/>controladores, seguridad, errores"]
    App["Application<br/>casos de uso, DTO, validación, puertos"]
    Dom["Domain<br/>entidades e invariantes"]
    Inf["Infrastructure<br/>EF Core, Npgsql, Redis, JWT, trabajador"]

    Api --> App
    App --> Dom
    Inf --> App
    Inf --> Dom
    Api -. "solo para componer" .-> Inf
```

Las flechas son dependencias de compilación. Application define los puertos
([`Abstractions`](backend/src/Application/Abstractions)) e Infrastructure los implementa; Api solo
conoce Infrastructure para registrar los servicios al arrancar.

### Despliegue

```mermaid
flowchart LR
    C["Navegador o cliente"]
    W["web · nginx de borde<br/>3000: SPA y /api · 8080: API"]
    A1["backend 1"]
    A2["backend 2"]
    A3["backend N"]
    M["migrator<br/>se ejecuta una vez"]
    DB[("PostgreSQL<br/>datos y cola de trabajos")]
    R[("Redis<br/>caché compartida")]

    C --> W
    W --> A1
    W --> A2
    W --> A3
    A1 --> DB
    A2 --> DB
    A3 --> DB
    A1 --> R
    A2 --> R
    A3 --> R
    M --> DB
```

### Carga en segundo plano

```mermaid
sequenceDiagram
    participant C as Cliente
    participant A as Réplica A
    participant DB as PostgreSQL
    participant B as Réplica B

    C->>A: POST /Product con mode async
    A->>DB: INSERT en bulk_jobs (en cola)
    A-->>C: 202 y Location /Product/jobs/id
    B->>DB: toma el trabajo (FOR UPDATE SKIP LOCKED) y lo arrienda
    B->>DB: COPY de las filas y trabajo terminado, en una transacción
    C->>A: GET /Product/jobs/id
    A-->>C: Completed, insertedCount
```

### Decisiones

| Decisión | Por qué | Detalle |
|---|---|---|
| Capas con puertos en Application | Reglas que se prueban sin base de datos | [ADR 0001](docs/adr/0001-arquitectura-por-capas.md) |
| .NET 10, versiones centralizadas, advertencias como errores | Soporte extendido y una sola versión de cada paquete | [ADR 0002](docs/adr/0002-plataforma-net-10.md) |
| `COPY` binario en una transacción | 100.000 filas en segundos, todo o nada | [ADR 0003](docs/adr/0003-carga-masiva-con-copy.md) |
| Cola de trabajos en PostgreSQL | Sobrevive a reinicios y funciona con varias réplicas, sin duplicar cargas | [ADR 0004](docs/adr/0004-cola-de-trabajos-en-postgresql.md) |
| Caché distribuida con invalidación por región | Una escritura se ve en todas las réplicas de inmediato | [ADR 0005](docs/adr/0005-cache-distribuida.md) |
| Orden estable, índices compuestos y trigramas | Páginas sin repetidos y búsqueda sin recorrer la tabla | [ADR 0006](docs/adr/0006-consultas-paginacion-y-busqueda.md) |
| `xmin` + `ETag` / `If-Match` | Evita que dos ediciones simultáneas se pisen | [ADR 0007](docs/adr/0007-concurrencia-optimista.md) |
| JWT, políticas por rol y límite de solicitudes | Quién consulta, quién modifica y quién carga | [ADR 0008](docs/adr/0008-autenticacion-y-autorizacion.md) |
| Migraciones en un paso propio | Las réplicas no compiten por el esquema | [ADR 0009](docs/adr/0009-migraciones-en-paso-propio.md) |
| Un único nginx de borde | Un origen para la SPA y la API, y reparto entre réplicas | [ADR 0010](docs/adr/0010-borde-nginx.md) |

### Modelo de datos

```mermaid
erDiagram
    categories ||--o{ products : clasifica
    suppliers ||--o{ products : provee
    products ||--o{ order_details : "se vende en"
    orders ||--o{ order_details : contiene
    customers ||--o{ orders : realiza
    employees ||--o{ orders : atiende
    shippers ||--o{ orders : transporta

    categories {
        uuid id PK
        varchar name "única sin distinguir mayúsculas"
        bytea picture
    }
    products {
        uuid id PK
        varchar product_name
        uuid category_id FK
        uuid supplier_id FK
        numeric unit_price
        int units_in_stock
        bool discontinued
        timestamptz created_at
    }
    bulk_jobs {
        uuid id PK
        int status
        int requested_count
        int attempts
        uuid lease_token
        timestamptz locked_until
    }
    users {
        uuid id PK
        varchar username
        varchar role
    }
```

Índices de `products`: clave primaria, las dos claves foráneas, `(category_id, discontinued, unit_price)`,
uno compuesto por cada orden permitido (`created_at`, `unit_price`, `units_in_stock` y
`product_name`, todos con `id`) y dos GIN de trigramas para la búsqueda.

### Estructura del repositorio

```text
backend/
  src/Domain            Entidades e invariantes; sin dependencias
  src/Application       Casos de uso, DTO, validadores y puertos (Abstractions)
  src/Infrastructure    EF Core, migraciones, COPY, Redis, JWT y trabajador de la cola
  src/Api               Controladores, seguridad, errores, salud y Swagger
  tests/UnitTests       Dominio, casos de uso, validadores, API y reglas de arquitectura
  tests/IntegrationTests  API real contra PostgreSQL y Redis en contenedores
frontend/
  src/features          Pantallas: inicio de sesión, productos y carga masiva
  src/auth, src/api     Sesión, permisos por rol, guarda de rutas e interceptor HTTP
  nginx/                Configuración del nginx de borde
deploy/
  demo.env              Valores de demostración para el arranque local
  smoke.sh              Prueba de humo del stack
  k8s/                  Manifiestos de ejemplo para Kubernetes
docs/adr/               Registro de decisiones
tests/load/             Prueba de carga con k6
```

## API

Todas las rutas, salvo el inicio de sesión y la salud, exigen `Authorization: Bearer <token>`.

| Método y ruta | Rol | Descripción |
|---|---|---|
| `POST /Auth/login` | público | Devuelve el token, su vencimiento, el usuario y el rol |
| `POST /Category` | Admin, Editor | Crea una categoría; 201 con `Location`, 409 si el nombre ya existe |
| `GET /Category` | autenticado | Lista las categorías |
| `GET /Category/{id}` | autenticado | Detalle de una categoría |
| `GET /Category/{id}/picture` | autenticado | La foto como binario, con `ETag` |
| `POST /Product` | Admin, Service | Genera `count` productos (1 a 100.000). `mode: sync` → 200; `mode: async` → 202 con `Location` |
| `POST /Product/batch` | Admin, Service | Inserta en bloque hasta 5.000 productos enviados en `items` |
| `GET /Product/jobs/{id}` | Admin, Service | Estado de una carga en segundo plano |
| `GET /Products` | autenticado | Listado paginado con filtros, búsqueda y orden |
| `GET /Products/{id}` | autenticado | Detalle con la foto de la categoría; `ETag` y 304 |
| `POST /Products` | Admin, Editor | Crea un producto; 201 con `Location` y `ETag` |
| `PUT /Products/{id}` | Admin, Editor | Actualiza; con `If-Match` desfasado responde 412 |
| `DELETE /Products/{id}` | Admin, Editor | Borra; 204 |
| `GET /Supplier` | autenticado | Lista los proveedores (para los formularios) |
| `GET /health/live`, `GET /health/ready` | público | Proceso vivo / listo para recibir tráfico |

Parámetros de `GET /Products`:

| Parámetro | Valores | Por defecto |
|---|---|---|
| `page`, `pageSize` | página desde 1; tamaño de 1 a 100 | 1 y 20 |
| `search` | texto en el nombre o en la cantidad por unidad, sin distinguir mayúsculas; al menos 3 letras o números seguidos | — |
| `categoryId`, `categoryName` | identificador o nombre exacto de la categoría | — |
| `minPrice`, `maxPrice`, `minStock`, `maxStock` | rangos | — |
| `discontinued` | `true` o `false` | — |
| `sortBy`, `descending` | `createdAt`, `name`, `price`, `stock` | `createdAt`, `true` |

Un parámetro no válido (orden desconocido, rango invertido, tamaño fuera de límites, búsqueda
demasiado corta, caracteres de control) responde 400; no se corrige en silencio. La búsqueda exige
tres letras o números seguidos porque es lo mínimo que su índice de texto puede aprovechar; `%` y
`_` se buscan como texto. Una página más allá de la última devuelve la lista vacía con el total;
si su desplazamiento, `(page − 1) × pageSize`, pasa de 2.147.483.647, responde 400.

**Textos.** Los cuerpos se envían como `application/json` en UTF-8; otro tipo u otro juego de
caracteres responde 415. Los nombres, la cantidad por unidad y los términos de búsqueda no admiten
caracteres de control (U+0000 incluido): responden 400 con el campo señalado. La descripción de una
categoría sí admite saltos de línea y tabuladores.

**Errores.** Todas las respuestas de error usan `application/problem+json` (RFC 9457) con `type`,
`title`, `status`, `detail`, `traceId` y, en las validaciones, `errors` por campo en camelCase y en
español. Vale para los que devuelve la API (400, 401, 403, 404, 405, 409, 412, 415, 429 y 500) y
para los que genera el nginx de borde antes de llegar a ella: 413 si el cuerpo pasa de 12 MB, 502 y
504 si ninguna réplica responde, 400 y 414 ante una solicitud mal formada
([`problem-pages.conf`](frontend/nginx/problem-pages.conf)).

**Prefijo `/api`.** Las mismas rutas responden también bajo `/api`, que es como las publica la SPA.
Los enlaces que devuelve la API (la cabecera `Location`, `pictureUrl` y `categoryPictureUrl`) llevan
el prefijo con el que llegó la solicitud, así que se pueden seguir tal cual por cualquiera de los
dos puertos.

**Cargas en segundo plano.** `GET /Product/jobs/{id}` informa `Queued`, `Running`, `Completed` o
`Failed`. Un trabajo pasa a `Completed` solo después de invalidar la caché: quien lo ve terminado
ya lee los productos nuevos en cualquier réplica. `startedAt` y `finishedAt` usan el reloj de la base.

**Cabeceras.** `X-Correlation-Id` (se respeta la del cliente o se genera) en todas las respuestas;
`X-Api-Version` opcional (la versión vigente es `1.0` y se anuncia en `api-supported-versions`);
`ETag` en el detalle; compresión `br` o `gzip` según `Accept-Encoding`.

## Seguridad

- **JWT** firmado con HMAC-SHA256, con emisor, audiencia y vencimiento (120 minutos por defecto).
- **Sin secretos en el código**: `appsettings.json` no contiene claves ni contraseñas. Fuera de
  desarrollo la API **no arranca** si falta `Jwt__Key` (mínimo 32 caracteres). Los únicos valores
  versionados son los de demostración para el arranque local: [`deploy/demo.env`](deploy/demo.env),
  rotulado como tal, y el perfil de desarrollo de `launchSettings.json`.
- **Autorización por políticas**: `catalog.read`, `catalog.write` y `catalog.bulk`.
- **Contraseñas** con el algoritmo de ASP.NET Core Identity (PBKDF2 con sal).
- **Límite de solicitudes**: inicio de sesión, 10 por minuto por dirección IP; cargas masivas, 10
  por minuto por usuario. El 429 lleva `Retry-After` con la duración de la ventana, que es la
  espera máxima posible.
- **Dirección del cliente**: la API solo acepta `X-Forwarded-For` de las redes declaradas, y el nginx
  de borde descarta el que venga de fuera, así que el límite por IP no se burla falseando la cabecera.
- **Swagger** solo se publica en desarrollo o con `Swagger__Enabled=true` (activado en la demostración).
- **Cabeceras**: `X-Content-Type-Options`, `X-Frame-Options`, `Referrer-Policy` y una política de
  contenido estricta en la API y en la SPA (sin scripts externos ni en línea).
- **Contenedores sin privilegios**: la API corre como `app` y nginx como `nginx`; ambos funcionan
  con el sistema de archivos de solo lectura.
- **Frontend**: el token se guarda en `localStorage`, como pide la prueba, junto con su vencimiento;
  una sesión vencida o un 401 cierran la sesión y llevan al inicio de sesión. La interfaz oculta lo
  que el rol no puede hacer, pero quien decide es la API.

## Rendimiento y escalabilidad

### Dónde está cada estrategia

| Estrategia | Qué hace | Archivo |
|---|---|---|
| Inserción masiva | Un `COPY` binario dentro de una transacción; filas generadas de forma perezosa; tras una carga grande ejecuta `VACUUM (ANALYZE)` para que las consultas siguientes ya usen los índices | [`ProductBulkWriter.cs`](backend/src/Infrastructure/Persistence/Repositories/ProductBulkWriter.cs), [`RandomProductFactory.cs`](backend/src/Application/Catalog/RandomProductFactory.cs) |
| Lotes enviados por el cliente | `POST /Product/batch`, hasta 5.000 por solicitud, también con `COPY` | [`BulkProductService.cs`](backend/src/Application/Services/BulkProductService.cs) |
| Cola durable | Tabla `bulk_jobs`, toma con `FOR UPDATE SKIP LOCKED`, arrendamiento y reintentos; el trabajo se cierra en dos pasos (filas guardadas, después caché invalidada y «completado») | [`BulkJobRepository.cs`](backend/src/Infrastructure/Persistence/Repositories/BulkJobRepository.cs) |
| Procesamiento asíncrono | Trabajador en segundo plano en cada réplica | [`BulkJobWorker.cs`](backend/src/Infrastructure/Jobs/BulkJobWorker.cs) |
| Caché | Redis compartido (o memoria), invalidación por región; si Redis no responde se sirve sin caché y deja de consultarse hasta que vuelve, sin esperas en cada solicitud | [`DistributedCatalogCache.cs`](backend/src/Infrastructure/Caching/DistributedCatalogCache.cs) |
| Consultas | Proyección a DTO sin seguimiento, orden estable e índices | [`ProductRepository.cs`](backend/src/Infrastructure/Persistence/Repositories/ProductRepository.cs), [`CatalogConfigurations.cs`](backend/src/Infrastructure/Persistence/Configurations/CatalogConfigurations.cs) |
| Respuestas | Compresión (Brotli o gzip), `ETag` y 304 | [`PlatformExtensions.cs`](backend/src/Api/Extensions/PlatformExtensions.cs), [`EntityTags.cs`](backend/src/Api/Http/EntityTags.cs) |
| Observabilidad | Trazas y métricas con OpenTelemetry (se exportan si se define `OTEL_EXPORTER_OTLP_ENDPOINT`), registros JSON y correlación | [`ObservabilityExtensions.cs`](backend/src/Api/Extensions/ObservabilityExtensions.cs) |

### Escalado horizontal

La API no guarda nada en memoria que otra réplica necesite:

- **Sesión**: el token JWT se valida en cualquier réplica con la misma clave.
- **Caché**: en Redis; una escritura invalida la región para todas.
- **Trabajos**: en PostgreSQL; cualquier réplica toma el siguiente y, si muere, otra lo retoma.
- **Esquema**: lo aplica el `migrator` una sola vez; las réplicas esperan a que termine
  (`/health/ready` responde «no lista» con migraciones pendientes).

En local se escala con `docker compose up --scale backend=N`. En la nube el mismo diseño corresponde a:

| Pieza | En Compose | En la nube |
|---|---|---|
| Entrada | `web` (nginx) | Balanceador de la plataforma o Ingress, con TLS |
| API | `backend` × N | Servicio de contenedores con autoescalado por CPU o solicitudes |
| Migraciones | `migrator` | Tarea o Job previo al despliegue |
| Base de datos | `db` | PostgreSQL administrado, con réplicas de lectura si hiciera falta |
| Caché | `redis` | Redis administrado |
| Configuración | `deploy/demo.env` | Variables de entorno y gestor de secretos |

[`deploy/k8s`](deploy/k8s) contiene manifiestos de ejemplo para Kubernetes: Deployment con sondas,
autoescalado de 3 a 10 réplicas, presupuesto de interrupciones, Job de migración e Ingress. Se
validan sin clúster con `kubeconform` (lo hace el CI).

### Cifras medidas

Equipo: AMD Ryzen 7 9700X, 64 GB, Windows 11 con Docker Desktop; stack de Compose con 3 réplicas.
Son cifras de un equipo de desarrollo, tomadas en varias corridas: sirven para comparar, no como
compromiso.

| Operación | Resultado |
|---|---|
| `POST /Product` con 100.000 productos (síncrono, a través del borde) | entre 3,3 y 3,9 s, según cuántos productos haya ya; incluye el mantenimiento posterior de la tabla |
| La misma carga con las réplicas eliminadas a mitad de camino | ninguna fila parcial; el trabajo termina en el segundo intento con 100.000 exactas |
| Lecturas inmediatamente después de ver un trabajo de 100.000 como `Completed` (3 réplicas) | más de 1.100 por ronda, ninguna con el total anterior |
| Lecturas con Redis detenido | 12 a 19 ms; solo la primera de cada réplica espera (en torno a 1 s) a detectar la caída |
| Lectura con 30 usuarios simultáneos sobre 100.000 productos | entre 1.500 y 1.900 solicitudes por segundo, 0 % de errores |
| Primera página del catálogo (p95) | 13 a 15 ms |
| Página aleatoria con cualquier orden (p95) | 68 a 86 ms |
| Filtro por categoría y rango de precio (p95) | 45 a 60 ms |
| Búsqueda por texto (p95) | 21 a 28 ms |
| Detalle con foto (p95) | 15 a 16 ms; 13 a 14 ms con `If-None-Match` (304) |
| Alta, edición y borrado (p95) | 34 a 50 ms |
| Las mismas lecturas y escrituras con un lector lento (120 kB/s) conectado a la salida del borde | sin cambios; registrando todas las solicitudes bajaban a unas 1.200 por segundo, con pausas de varios segundos |

Para reproducirlas, con el stack levantado:

```bash
docker compose --profile carga run --rm k6
```

El guion [`tests/load/catalogo.js`](tests/load/catalogo.js) completa el catálogo hasta 100.000
productos, lanza lecturas y escrituras a la vez y **falla si no se cumplen sus umbrales**
(p95 por operación y menos del 1 % de errores). Acepta `VUS`, `DURATION` y `SEED_COUNT`.

Las pruebas de integración repiten la carga de 100.000 contra una base limpia y comprueban con
`EXPLAIN` que las consultas usan los índices
([`PerformanceTests.cs`](backend/tests/IntegrationTests/PerformanceTests.cs)).

## Configuración

Toda la configuración llega por variables de entorno (en .NET, `__` separa los niveles).

| Variable | Para qué | Por defecto |
|---|---|---|
| `ConnectionStrings__Default` | Cadena de conexión de PostgreSQL | — (obligatoria) |
| `ConnectionStrings__Redis` | Dirección de Redis | — (obligatoria si `Cache__Provider=Redis`) |
| `Jwt__Key` | Clave de firma, mínimo 32 caracteres | — (obligatoria fuera de desarrollo) |
| `Jwt__Issuer`, `Jwt__Audience`, `Jwt__ExpirationMinutes` | Datos del token | `asisya`, `asisya-clients`, `120` |
| `Cache__Provider` | `Memory` (una instancia) o `Redis` (varias réplicas) | `Memory` |
| `Database__MigrateOnStartup` | Migrar al arrancar (solo desarrollo y pruebas) | `false` |
| `Seed__AdminPassword`, `Seed__EditorPassword`, `Seed__ReaderPassword`, `Seed__ServicePassword` | Contraseña inicial de cada cuenta; sin ella, la cuenta no se crea | — |
| `BulkJobs__WorkerEnabled`, `BulkJobs__PollIntervalSeconds`, `BulkJobs__LeaseSeconds`, `BulkJobs__MaxAttempts` | Trabajador de cargas en segundo plano | `true`, `2`, `300`, `3` |
| `RateLimiting__Login__PermitLimit`, `RateLimiting__Bulk__PermitLimit` (y `WindowSeconds`) | Límite de solicitudes | `10` cada `60` s |
| `ForwardedHeaders__Enabled`, `ForwardedHeaders__KnownNetworks__N` | Aceptar `X-Forwarded-*` de las redes indicadas | `false` |
| `Swagger__Enabled` | Publicar Swagger fuera de desarrollo | `false` |
| `Cors__Origins__N` | Orígenes permitidos si la SPA se sirve desde otro dominio | ninguno |
| `Diagnostics__InstanceHeader` | Añadir `X-Instance-Id` para ver qué réplica respondió | `false` |
| `OTEL_EXPORTER_OTLP_ENDPOINT` | Destino de trazas y métricas | sin exportar |

Contenedor `web`: `API_UPSTREAM` (servicio de la API, por defecto `backend:8080`),
`TRUSTED_PROXY_CIDR` (red del balanceador que haya delante, si lo hay) y `ACCESS_LOG_SUCCESS`.
El borde solo registra las solicitudes que no terminan bien (4xx, 5xx y las que el cliente
abandona): nginx escribe cada línea en su salida estándar y espera a que se lea, de modo que
registrar todo el tráfico lo ata a la velocidad de quien lo lee (una terminal con
`docker compose up` en primer plano, por ejemplo). `ACCESS_LOG_SUCCESS=1` las registra todas.

Compose: `WEB_PORT`, `API_PORT` y `DB_PORT` cambian los puertos publicados. Un archivo `.env` en la
raíz sobrescribe cualquier valor de `deploy/demo.env`.

## Desarrollo local

Requisitos: SDK de .NET 10, Node.js 22.12 o superior y Docker.

```bash
# Base de datos
docker compose up -d db

# API en http://localhost:8080 (Swagger en /swagger). En desarrollo migra sola,
# usa caché en memoria y genera una clave JWT efímera.
cd backend
dotnet run --project src/Api

# SPA en http://localhost:5173 (reenvía /api a la API local)
cd frontend
npm ci
npm run dev
```

Nueva migración, tras cambiar el modelo:

```bash
cd backend
dotnet tool restore
dotnet ef migrations add NombreDeLaMigracion --project src/Infrastructure --startup-project src/Api
```

## Pruebas y calidad

```bash
# Backend (las de integración levantan PostgreSQL y Redis con Testcontainers: necesitan Docker)
cd backend
dotnet format AsisyaProducts.sln --verify-no-changes
dotnet build AsisyaProducts.sln -c Release
dotnet test AsisyaProducts.sln -c Release --no-build

# Frontend
cd frontend
npm ci
npm run format:check && npm run lint && npm run typecheck
npm run test:coverage
npm run build
```

| Suite | Pruebas | Qué cubre |
|---|---|---|
| Unitarias (`backend/tests/UnitTests`) | 296 | Entidades, casos de uso, validadores, caché (también ante la caída del almacén), manejo de errores y reglas de arquitectura. Cobertura de Domain + Application: 99 % de líneas (umbral del 90 %, falla la compilación si baja) |
| Integración (`backend/tests/IntegrationTests`) | 173 | La API real contra PostgreSQL 16 y Redis 7: seguridad por rol, CRUD, consultas, entradas hostiles (caracteres de control, páginas extremas, tipos de contenido), carga masiva, trabajos durables, dos instancias, prefijo `/api`, migraciones y rendimiento con 100.000 filas |
| Frontend (`frontend/src/**/*.test.*`) | 74 | Sesión, interceptor, rutas protegidas, permisos por rol, listado, formularios y carga masiva, con la red simulada. Cobertura: 95 % de líneas (umbrales del 90 % en líneas y 80 % en ramas) |
| Carga (`tests/load/catalogo.js`) | — | Umbrales de latencia y errores con k6 |
| Humo (`deploy/smoke.sh`) | — | El flujo de la prueba contra el stack de Compose, los enlaces por la SPA y el formato de los errores del borde |

Calidad estática: analizadores de .NET con las advertencias como errores, `dotnet format`, ESLint
sin advertencias, Prettier y TypeScript estricto. Se usa una sola biblioteca de dobles (Moq).

Dependencias: un paquete con una vulnerabilidad conocida, directo o transitivo, se avisa en cada
compilación local y es un error en el CI:

```bash
cd backend
dotnet restore AsisyaProducts.sln -p:AuditoriaEstricta=true
```

Para repetir los mismos pasos del CI en contenedores Linux, sin instalar nada más que Docker
(desde Git Bash en Windows, antepón `MSYS_NO_PATHCONV=1` a cada comando):

```bash
# Backend
docker run --rm -v "$PWD/backend:/repo:ro" -v /var/run/docker.sock:/var/run/docker.sock \
  --add-host host.docker.internal:host-gateway -e TESTCONTAINERS_HOST_OVERRIDE=host.docker.internal \
  mcr.microsoft.com/dotnet/sdk:10.0 bash -c '
    mkdir /work && cd /repo && tar --exclude=bin --exclude=obj --exclude=TestResults -cf - . | tar -xf - -C /work && cd /work &&
    dotnet restore AsisyaProducts.sln &&
    dotnet format AsisyaProducts.sln --verify-no-changes --no-restore &&
    dotnet build AsisyaProducts.sln -c Release --no-restore &&
    dotnet test AsisyaProducts.sln -c Release --no-build'

# Frontend
docker run --rm -v "$PWD/frontend:/repo:ro" node:26-alpine sh -c '
    mkdir /work && cd /repo && tar --exclude=node_modules --exclude=dist --exclude=coverage -cf - . | tar -xf - -C /work && cd /work &&
    npm ci && npm run format:check && npm run lint && npm run typecheck && npm run test:coverage && npm run build'
```

## Integración continua

[`.github/workflows/ci.yml`](.github/workflows/ci.yml) se ejecuta en cada `push` a `main`, en cada
pull request y una vez por semana (para detectar vulnerabilidades publicadas después del último
cambio), con tres trabajos:

1. **Backend**: restaurar exigiendo que ninguna dependencia tenga vulnerabilidades conocidas,
   `dotnet format --verify-no-changes`, compilar con advertencias como errores, comprobar que el
   modelo coincide con las migraciones, pruebas unitarias con umbral de cobertura y pruebas de
   integración. Publica los resultados y la cobertura.
2. **Frontend**: `npm ci`, Prettier, ESLint, TypeScript, pruebas con umbral de cobertura,
   compilación y revisión de vulnerabilidades en las dependencias de producción.
3. **Stack**: valida los manifiestos de Kubernetes, construye las imágenes, levanta Compose con
   tres réplicas y ejecuta la prueba de humo exigiendo que las tres respondan.

## Límites conocidos

- **El límite de solicitudes se cuenta en cada réplica.** Con N réplicas el tope efectivo es hasta
  N veces el configurado. Un límite global exacto va en el balanceador o en un contador compartido.
- **No hay tokens de refresco ni revocación**: al vencer el token hay que iniciar sesión de nuevo.
- **El token en `localStorage`** es lo que pide la prueba; en un producto real conviene una cookie
  `HttpOnly` o un proveedor de identidad.
- **La paginación es por número de página.** En páginas muy profundas de consultas muy amplias, el
  coste crece con el desplazamiento; la evolución natural es la paginación por cursor, que los
  índices actuales ya soportan.
- **El total de una búsqueda muy amplia se cuenta exacto.** Si el texto aparece en una fracción
  grande del catálogo, PostgreSQL recorre la tabla para contarlo (un índice no ayuda cuando hay que
  leer la mitad de las filas). A mucha mayor escala ese total se acotaría en lugar de contarse.
- **La cola de trabajos vive en la base principal.** Es suficiente para cargas ocasionales; con
  miles de trabajos por minuto convendría una cola dedicada.
- **Si una réplica pierde el acceso a Redis y las demás no**, las escrituras que atienda esa réplica
  no pueden invalidar la caché compartida: las otras podrían servir datos anteriores hasta que
  caduquen (1 minuto los listados, 5 los detalles) o hasta que la réplica vuelva a conectar. Cuando
  Redis cae para todas, se sirve sin caché y al volver se descarta lo que tenía guardado.
- **Un trabajo ya cargado cuyo titular muere antes de cerrarlo** sigue figurando «en curso» hasta
  que vence su arrendamiento y otra réplica lo cierra, sin repetir la carga.
- **`COPY` y `xmin` son específicos de PostgreSQL.** Cambiar de motor exige otros adaptadores de
  los mismos puertos.
- **El borde de Compose es una sola instancia** y sin TLS: en un despliegue real lo sustituye o lo
  precede el balanceador de la plataforma.
- **Una solicitud que el servidor web de la API no puede leer** (por ejemplo, una dirección con
  bytes que no son UTF-8 válido, enviados sin codificar) recibe de ese servidor un 400 sin cuerpo:
  no llega a la aplicación, que es la que da el formato común a los errores.
- **Pedidos, clientes, empleados y transportistas** están en el modelo y en la base, como pide el
  diagrama, pero no tienen endpoints: la prueba solo los pide para categorías y productos.
