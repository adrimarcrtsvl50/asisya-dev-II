#!/usr/bin/env bash
# Prueba de humo del stack levantado con docker compose.
# Uso: deploy/smoke.sh [URL_API] [URL_WEB]      (por defecto http://localhost:8080 y http://localhost:3000)
# Con EXPECTED_REPLICAS=3 comprueba además que el tráfico se reparte entre ese número de réplicas.
#
# Recorre el flujo que pide la prueba: iniciar sesión, crear SERVIDORES y CLOUD, cargar productos,
# listarlos y leer un detalle con la foto de la categoría, tanto por la API como por la SPA.
set -euo pipefail

API="${1:-http://localhost:8080}"
WEB="${2:-http://localhost:3000}"
SETTINGS="$(dirname "$0")/demo.env"
PASSWORD="$(grep '^Seed__AdminPassword=' "$SETTINGS" | cut -d= -f2-)"
JSON='Content-Type: application/json'

fail() { echo "FALLO: $*" >&2; exit 1; }
status() { curl -s -o /dev/null -w '%{http_code}' "$@"; }
field() { sed -n "s/.*\"$1\":\"\\([^\"]*\\)\".*/\\1/p"; }

echo "Esperando a que la API y la SPA respondan..."
for attempt in $(seq 1 90); do
  if [ "$(status "$API/health/ready")" = "200" ] && [ "$(status "$WEB/healthz")" = "200" ]; then
    break
  fi
  [ "$attempt" = "90" ] && fail "el stack no respondió en 180 segundos"
  sleep 2
done
echo "Salud: $(curl -s "$API/health/ready")"

[ "$(status "$API/Products")" = "401" ] || fail "el catálogo debería exigir token"

TOKEN="$(curl -s -X POST "$API/Auth/login" -H "$JSON" -d "{\"username\":\"admin\",\"password\":\"$PASSWORD\"}" | field accessToken)"
[ -n "$TOKEN" ] || fail "no se obtuvo token"
AUTH="Authorization: Bearer $TOKEN"
echo "Sesión iniciada como admin."

for name in SERVIDORES CLOUD; do
  code="$(status -X POST "$API/Category" -H "$AUTH" -H "$JSON" -d "{\"name\":\"$name\",\"description\":\"Categoría $name\"}")"
  [ "$code" = "201" ] || [ "$code" = "409" ] || fail "POST /Category $name respondió $code"
done
echo "Categorías SERVIDORES y CLOUD listas."

LOAD="$(curl -s -X POST "$API/Product" -H "$AUTH" -H "$JSON" -d '{"count":1000,"mode":"sync"}')"
echo "$LOAD" | grep -q '"insertedCount":1000' || fail "la carga no insertó 1000 productos: $LOAD"
echo "Carga de 1000 productos: $(echo "$LOAD" | sed -n 's/.*"elapsedMilliseconds":\([0-9]*\).*/\1/p') ms."

PAGE="$(curl -s "$WEB/api/Products?pageSize=5&sortBy=name&descending=false" -H "$AUTH")"
echo "$PAGE" | grep -q '"totalCount":' || fail "la SPA no reenvió /api/Products: $PAGE"
PRODUCT_ID="$(echo "$PAGE" | field productId)"
[ -n "$PRODUCT_ID" ] || fail "el listado no trajo productos"

DETAIL="$(curl -s "$API/Products/$PRODUCT_ID" -H "$AUTH")"
echo "$DETAIL" | grep -q '"categoryPicture":"data:image/' || fail "el detalle no trae la foto de la categoría"
echo "Listado por la SPA y detalle con foto: correctos."

curl -s "$WEB/" | grep -q '<div id="root">' || fail "la SPA no sirvió index.html"
[ "$(status "$WEB/productos")" = "200" ] || fail "la SPA no resolvió una ruta interna"

# Los enlaces que devuelve la API se pueden seguir tal cual, también por la SPA (prefijo /api).
LOCATION="$(curl -s -o /dev/null -D - -X POST "$WEB/api/Category" -H "$AUTH" -H "$JSON" -d "{\"name\":\"HUMO $(date +%s)\"}" | tr -d '\r' | sed -n 's/^[Ll]ocation: //p')"
case "$LOCATION" in
  /api/Category/*) ;;
  *) fail "la cabecera Location por la SPA debería empezar por /api/Category/: '$LOCATION'" ;;
esac
[ "$(status "$WEB$LOCATION" -H "$AUTH")" = "200" ] || fail "no se pudo seguir $LOCATION"
echo "Enlaces devueltos por la SPA: se pueden seguir."

# Un error que genera el borde (cuerpo de más de 12 MB) sale con el mismo formato que los de la API.
EDGE="$(head -c 13000000 /dev/zero | curl -s -o /dev/null -w '%{http_code} %{content_type}' -X POST "$API/Product/batch" -H "$AUTH" -H "$JSON" --data-binary @- || true)"
[ "$EDGE" = "413 application/problem+json" ] || fail "el borde respondió '$EDGE' a un cuerpo demasiado grande"
echo "Errores del borde: con el formato de la API."

INSTANCES="$(for _ in $(seq 1 12); do curl -s -o /dev/null -D - "$API/health/live" | tr -d '\r' | sed -n 's/^[Xx]-[Ii]nstance-[Ii]d: //p'; done | sort -u | wc -l | tr -d ' ')"
echo "Réplicas de la API que atendieron 12 solicitudes: $INSTANCES"
if [ -n "${EXPECTED_REPLICAS:-}" ] && [ "$INSTANCES" -lt "$EXPECTED_REPLICAS" ]; then
  fail "se esperaban $EXPECTED_REPLICAS réplicas atendiendo y respondieron $INSTANCES"
fi

echo "Prueba de humo superada."
