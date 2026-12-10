# 0003. Carga masiva con `COPY` binario en una sola transacción

## Contexto

`POST /Product` debe insertar 100.000 productos «de forma eficiente». Insertar por lotes en
transacciones separadas es rápido, pero un fallo a mitad de camino deja una carga parcial.

## Decisión

El puerto `IProductBulkWriter` tiene un adaptador (`ProductBulkWriter`) que abre **una** transacción
y envía todas las filas con **un** `COPY … FROM STDIN (FORMAT BINARY)` de Npgsql. Las filas se
generan de forma perezosa (`RandomProductFactory`), así que la carga no las tiene todas en memoria.
Si algo falla, se revierte todo: o entran las 100.000 o no entra ninguna.

Al terminar una carga de 10.000 filas o más se ejecuta `VACUUM (ANALYZE) products`. `ANALYZE` da
al planificador el nuevo tamaño de la tabla; `VACUUM` marca las páginas nuevas como visibles (los
recuentos se resuelven leyendo solo un índice) y vuelca las entradas pendientes de los índices de
texto. Así las consultas siguientes ya usan los índices, sin esperar al autovacuum. Este paso va
después de confirmar la carga y de invalidar la caché: si fallara, las filas ya están guardadas y
a la vista.

## Alternativas

- **`AddRange` + `SaveChanges`**: un `INSERT` por fila (agrupados), con seguimiento de cambios;
  decenas de segundos para este volumen.
- **`INSERT` con varios valores por lotes**: mejor, pero sigue analizando SQL y parámetros por lote.
- **Bibliotecas de inserción masiva de terceros**: resuelven lo mismo con una dependencia de pago
  o con licencia restrictiva.

## Consecuencias

- 100.000 productos en 3,3 a 3,9 s a través del nginx de borde, mantenimiento incluido (ver cifras
  en el README).
- El adaptador es específico de PostgreSQL. Otro motor necesitaría su propio adaptador del mismo puerto.
- Durante el `COPY` la conexión está ocupada: no hay avance parcial que informar. El modo asíncrono
  informa «en cola», «en curso» o «terminado».
- Las solicitudes están limitadas a 100.000 productos generados o 5.000 productos enviados en un lote.
