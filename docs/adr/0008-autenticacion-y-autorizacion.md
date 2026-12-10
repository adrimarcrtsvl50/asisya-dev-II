# 0008. JWT, políticas por rol y límite de solicitudes

## Contexto

La prueba pide JWT y que la SPA guarde el token en `localStorage`. Además hay que distinguir quién
consulta, quién modifica y quién lanza cargas masivas, no dejar claves en el repositorio y limitar
las solicitudes sin que el abuso de un cliente afecte a los demás.

## Decisión

- **Token**: JWT firmado con HMAC-SHA256, con emisor, audiencia y vencimiento (120 min por defecto).
- **Clave de firma**: nunca en archivos versionados. Fuera de desarrollo la API **no arranca** sin
  `Jwt__Key` de al menos 32 caracteres; en desarrollo se genera una clave efímera.
- **Tres políticas**: `catalog.read` (cualquier cuenta), `catalog.write` (Admin y Editor) y
  `catalog.bulk` (Admin y Service). Cuatro cuentas iniciales, una por rol, con contraseñas tomadas
  de la configuración y guardadas con el algoritmo de ASP.NET Core Identity (PBKDF2).
- **Límite de solicitudes**: inicio de sesión por dirección IP y cargas masivas por usuario, con
  `Retry-After` en el 429. La dirección real del cliente llega por `X-Forwarded-For` solo desde
  redes de confianza declaradas.
- **Errores uniformes**: 401, 403, 404, 409, 412 y 429 responden `application/problem+json`.
- **Token en `localStorage`**, como pide el enunciado, mitigado con una política de contenido
  estricta en la SPA (sin scripts externos ni en línea), vencimiento aplicado en el cliente y cierre
  de sesión automático ante un 401.

## Alternativas

- **Cookie `HttpOnly` con protección CSRF**: más resistente al robo del token por XSS; se descartó
  porque el enunciado pide `localStorage` de forma explícita.
- **Proveedor de identidad externo (OpenID Connect)**: la opción correcta en producción con usuarios
  reales; excede el alcance de la prueba.
- **Tokens de refresco**: no se incluyen; al vencer el token hay que iniciar sesión de nuevo.

## Consecuencias

- La interfaz oculta lo que el rol no puede hacer, pero la autorización real está en la API.
- El límite se cuenta en cada réplica: con N réplicas el tope efectivo es hasta N veces el
  configurado. Un límite global exacto se pone en el balanceador o con un contador compartido.
- No hay revocación de tokens antes de su vencimiento.
