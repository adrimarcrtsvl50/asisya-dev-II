# 0004. Cola de trabajos durable en PostgreSQL

## Contexto

La carga asíncrona necesita una cola. Una cola en memoria no sirve con varias réplicas: el estado solo existe en la réplica que recibió el trabajo, y un reinicio lo pierde.

## Decisión

Los trabajos se guardan en `bulk_jobs`. Cualquier réplica toma el siguiente con una sola sentencia, así que dos réplicas nunca toman el mismo:

`UPDATE … WHERE id = (SELECT … FOR UPDATE SKIP LOCKED LIMIT 1) RETURNING *`

- **Arrendamiento:** quien toma un trabajo lo reserva hasta `locked_until` (reloj de la base). Si la réplica muere, otra lo retoma al vencer el plazo, hasta `MaxAttempts` intentos.
- **Testigo (`lease_token`):** el `COPY` y el paso a «cargado» se confirman en la misma transacción, con `id = @id AND lease_token = @testigo`. Si el arrendamiento ya es de otra réplica, no se actualiza ninguna fila y la transacción se revierte. No hay cargas duplicadas ni a medias, aunque una réplica lenta reviva.
- **Cierre en dos pasos:** «cargado» es interno. Hacia fuera el trabajo sigue «en curso». Con las filas confirmadas, la réplica invalida la caché, pone al día la tabla y solo entonces marca «completado», con la hora de la base en `finishedAt`. Quien lo ve terminado no puede leer, en ninguna réplica, una página anterior a la carga. Si la réplica muere entre los dos pasos, otra lo cierra al vencer el arrendamiento, sin repetir la carga ni gastar un intento.
- **Trabajador:** `BulkJobWorker` consulta la cola cada 2 s. Si su propia réplica encola un trabajo, recibe un aviso local y empieza de inmediato. Al apagarse devuelve su trabajo a la cola.

## Alternativas

- **Cola en memoria (`Channel`):** no sobrevive a reinicios ni se comparte entre réplicas.
- **RabbitMQ, Kafka o una cola administrada:** correctas a mayor escala. Añaden un servicio que operar y no dan solas la atomicidad «carga + trabajo terminado», que aquí sale de estar en la misma base.
- **Hangfire o Quartz:** resuelven la planificación, no la condición de carrera entre la carga y el estado.

## Consecuencias

- `GET /Product/jobs/{id}` responde lo mismo en cualquier réplica.
- Al matar las réplicas a mitad de una carga de 100.000, no queda ninguna fila de ese intento. El trabajo termina en el segundo intento con 100.000 exactas.
- Con tres réplicas, tras ver un trabajo de 100.000 como «completado», más de mil lecturas seguidas del listado, repartidas entre las tres, y ninguna con el total anterior.
- Entre guardar las filas y cerrar el trabajo pasan unas décimas de segundo. Los productos ya existen y el trabajo aún figura «en curso». Es el precio de que «completado» signifique «visible en todas partes».
- La cola vive en la base principal. Para miles de trabajos por minuto conviene una cola dedicada. El puerto `IBulkJobRepository` permite ese cambio.
