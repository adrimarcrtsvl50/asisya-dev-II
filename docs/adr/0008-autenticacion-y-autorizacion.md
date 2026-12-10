# 0008. JWT, políticas por rol y límite de solicitudes

## Contexto

La prueba pide JWT y que la SPA guarde el token en `localStorage`. Hay que distinguir quién consulta, quién modifica y quién lanza cargas masivas, no dejar claves en el repositorio y limitar las solicitudes para que el abuso de un cliente no afecte a los demás.

## Decisión

- **Token:** JWT firmado con HMAC-SHA256, con emisor, audiencia y vencimiento (120 min por defecto).
- **Clave:** nunca en archivos versionados. Fuera de desarrollo la API no arranca sin `Jwt__Key` de al menos 32 caracteres. En desarrollo se genera una clave efímera.
- **Tres políticas:** `catalog.read` (cualquier cuenta), `catalog.write` (Admin y Editor) y `catalog.bulk` (Admin y Service).
- Cuatro cuentas iniciales, una por rol. Las contraseñas salen de la configuración y se guardan con PBKDF2 (ASP.NET Core Identity).
- **Límite:** inicio de sesión por dirección IP y cargas masivas por usuario. El 429 incluye `Retry-After`. La dirección real llega por `X-Forwarded-For` solo desde redes de confianza declaradas.
- **Errores uniformes:** 401, 403, 404, 409, 412 y 429 responden `application/problem+json`.
- **Token en `localStorage`**, como pide el enunciado. La SPA mitiga el riesgo con una política de contenido estricta (sin scripts externos ni en línea), aplica el vencimiento en el cliente y cierra la sesión ante un 401.

## Alternativas

- **Cookie `HttpOnly` con protección CSRF:** más resistente al robo del token por XSS. Se descartó porque el enunciado pide `localStorage`.
- **OpenID Connect:** la opción correcta en producción con usuarios reales. Excede el alcance de la prueba.
- **Tokens de refresco:** no se incluyen. Al vencer el token hay que iniciar sesión de nuevo.

## Consecuencias

- La interfaz oculta lo que el rol no puede hacer. La autorización real está en la API.
- El límite se cuenta en cada réplica. Con N réplicas el tope efectivo llega a N veces el configurado. Un límite global exacto va en el balanceador o en un contador compartido.
- No hay revocación de tokens antes de su vencimiento.
