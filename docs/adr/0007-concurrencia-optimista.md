# 0007. Concurrencia optimista con `xmin`, `ETag` e `If-Match`

## Contexto

Sin control de concurrencia, dos personas que editan el mismo producto se pisan los cambios. Gana la última.

## Decisión

- `Product.Version` se asigna a la columna de sistema `xmin` de PostgreSQL. Cambia en cada escritura de la fila. No hace falta una columna nueva ni un disparador.
- `GET /Products/{id}` devuelve esa versión como `ETag`. Con `If-None-Match` responde 304.
- `PUT /Products/{id}` acepta `If-Match`. Si la versión ya no coincide, responde **412**. La interfaz avisa de que otra persona modificó el producto.
- `If-Match` es opcional. La prueba pide un `PUT` sencillo. Un cliente que no envía la cabecera sigue funcionando: gana el último, como antes.

## Alternativas

- **Columna de versión propia:** portable entre motores. Hay que mantenerla en cada escritura, incluida la carga masiva.
- **Bloqueo pesimista:** evita el conflicto reteniendo la fila. No encaja con una API sin estado.
- **`If-Match` obligatorio (428):** más estricto. Rompe el contrato simple del enunciado.

## Consecuencias

- El `ETag` sigue siendo válido con compresión. La API comprime sus respuestas y nginx no las vuelve a comprimir.
- `xmin` es específico de PostgreSQL, igual que el `COPY` de la carga masiva.
