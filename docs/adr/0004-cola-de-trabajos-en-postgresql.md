# 0004. Cola de trabajos durable en PostgreSQL

## Contexto

La carga asíncrona necesita una cola. Una cola en memoria no sirve con varias réplicas: el estado
de un trabajo solo existe en la réplica que lo recibió, y un reinicio lo pierde.

## Decisión

Los trabajos se guardan en la tabla `bulk_jobs`. Cualquier réplica toma el siguiente con una sola
sentencia (`UPDATE … WHERE id = (SELECT … FOR UPDATE SKIP LOCKED LIMIT 1) RETURNING *`), de modo
que dos réplicas nunca toman el mismo.

- **Arrendamiento**: quien toma un trabajo lo reserva hasta `locked_until` (reloj de la base). Si
  la réplica muere, otra lo retoma al vencer el plazo, hasta `MaxAttempts` intentos.
- **Testigo de arrendamiento** (`lease_token`): el `COPY` y el paso del trabajo a «cargado» se
  confirman en la **misma transacción**, con la condición `id = @id AND lease_token = @testigo`. Si
  el arrendamiento ya es de otra réplica, no se actualiza ninguna fila y la transacción se revierte.
  Así no hay cargas duplicadas ni a medias, ni siquiera si una réplica lenta «revive».
- **Cierre en dos pasos**: «cargado» es un estado interno; hacia fuera el trabajo sigue «en curso».
  Con las filas ya confirmadas, la réplica invalida la caché, pone al día la tabla y solo entonces
  marca el trabajo como «completado», con la hora de la base como `finishedAt`. Quien lo consulta y
  lo ve terminado ya no puede leer, en ninguna réplica, una página anterior a la carga. Si la
  réplica muere entre los dos pasos, otra retoma el trabajo al vencer el arrendamiento y lo cierra
  sin repetir la carga ni gastar un intento.
- El trabajador (`BulkJobWorker`) consulta la cola cada 2 s y además recibe un aviso local cuando su
  propia réplica encola un trabajo, para empezar de inmediato. Al apagarse devuelve su trabajo a la cola.

## Alternativas

- **Cola en memoria (`Channel`)**: no sobrevive a reinicios ni se comparte entre réplicas.
- **RabbitMQ, Kafka o una cola administrada**: correcto a mayor escala, pero añade un servicio que
  operar y no da por sí solo la atomicidad «carga + trabajo terminado», que aquí sale gratis por
  estar en la misma base.
- **Hangfire o Quartz**: resuelven la planificación, no la condición de carrera entre la carga y el estado.

## Consecuencias

- `GET /Product/jobs/{id}` responde lo mismo en cualquier réplica.
- Probado con el stack real: al matar las réplicas a mitad de una carga de 100.000, no queda
  ninguna fila de ese intento y el trabajo termina en el segundo intento con 100.000 exactas.
- Probado con tres réplicas: tras ver un trabajo de 100.000 como «completado», más de mil lecturas
  seguidas del listado, repartidas entre las tres, y ninguna con el total anterior.
- Entre guardar las filas y cerrar el trabajo pasan unas décimas de segundo en las que los
  productos ya existen pero el trabajo aún figura «en curso». Es el precio de que «completado»
  signifique «visible en todas partes».
- La cola depende de la base principal. Para volúmenes de miles de trabajos por minuto convendría
  una cola dedicada; el puerto `IBulkJobRepository` permite ese cambio.
