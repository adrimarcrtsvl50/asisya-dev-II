# 0003. Carga masiva con `COPY` binario en una sola transacción

## Contexto

`POST /Product` debe insertar 100.000 productos de forma eficiente. Lotes en transacciones separadas son rápidos, pero un fallo a mitad deja una carga parcial.

## Decisión

El puerto `IProductBulkWriter` tiene un adaptador, `ProductBulkWriter`.

- Abre una transacción.
- Envía todas las filas con un `COPY … FROM STDIN (FORMAT BINARY)` de Npgsql.
- `RandomProductFactory` genera las filas de forma perezosa. La carga no las tiene todas en memoria.
- Si algo falla, se revierte todo: entran las 100.000 o no entra ninguna.

Tras una carga de 10.000 filas o más se ejecuta `VACUUM (ANALYZE) products`.

- `ANALYZE` da al planificador el nuevo tamaño de la tabla.
- `VACUUM` marca las páginas nuevas como visibles. Los recuentos se resuelven leyendo solo un índice.
- También vuelca las entradas pendientes de los índices de texto.
- Las consultas siguientes usan los índices sin esperar al autovacuum.
- Este paso va después de confirmar la carga y de invalidar la caché. Si fallara, las filas ya están guardadas y a la vista.

## Alternativas

- **`AddRange` + `SaveChanges`:** un `INSERT` por fila, con seguimiento de cambios. Decenas de segundos para este volumen.
- **`INSERT` con varios valores por lote:** mejor, pero sigue analizando SQL y parámetros en cada lote.
- **Bibliotecas de inserción masiva de terceros:** resuelven lo mismo con una dependencia de pago o con licencia restrictiva.

## Consecuencias

- 100.000 productos en 3,3 a 3,9 s a través del nginx de borde, mantenimiento incluido (ver cifras en el README).
- El adaptador es específico de PostgreSQL. Otro motor necesita su propio adaptador del mismo puerto.
- Durante el `COPY` la conexión está ocupada. No hay avance parcial que informar. El modo asíncrono informa «en cola», «en curso» o «terminado».
- El límite es 100.000 productos generados o 5.000 productos enviados en un lote.
