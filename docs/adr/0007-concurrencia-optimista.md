# 0007. Concurrencia optimista con `xmin`, `ETag` e `If-Match`

## Contexto

Sin control de concurrencia, dos personas que editan el mismo producto se pisan los cambios sin
enterarse: gana la última.

## Decisión

- `Product.Version` se asigna a la columna de sistema `xmin` de PostgreSQL, que cambia en cada
  escritura de la fila. No requiere una columna nueva ni un disparador.
- `GET /Products/{id}` devuelve esa versión como `ETag`; con `If-None-Match` responde 304.
- `PUT /Products/{id}` acepta `If-Match`. Si la versión ya no coincide responde **412**, y la
  interfaz avisa de que otra persona modificó el producto.
- `If-Match` es **opcional**: la prueba pide un `PUT` sencillo y un cliente que no envíe la cabecera
  sigue funcionando (gana el último, como antes).

## Alternativas

- **Columna de versión propia**: portable entre motores, pero hay que mantenerla en cada escritura,
  incluida la carga masiva.
- **Bloqueo pesimista**: impide el conflicto reteniendo la fila; no encaja con una API sin estado.
- **`If-Match` obligatorio (428)**: más estricto, pero rompe el contrato simple del enunciado.

## Consecuencias

- El `ETag` es válido también con compresión: la API comprime sus respuestas y nginx no las vuelve
  a comprimir.
- `xmin` es específico de PostgreSQL, igual que el `COPY` de la carga masiva.
