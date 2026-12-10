# 0009. Migraciones en un paso propio del despliegue

## Contexto

Si cada réplica migra al arrancar, tres réplicas que arrancan a la vez compiten por el esquema. La API necesitaría permisos de administración de la base durante toda su vida.

## Decisión

- La misma imagen de la API acepta `--migrate-only`: aplica las migraciones, siembra los datos iniciales y termina.
- En Docker Compose ese paso es el servicio `migrator`. La API arranca solo cuando terminó bien. En Kubernetes es un `Job`.
- Las réplicas no migran (`Database__MigrateOnStartup=false`). Solo en desarrollo y en las pruebas se permite migrar al arrancar.
- `/health/ready` responde «no lista» mientras haya migraciones pendientes. Una réplica nueva no recibe tráfico antes de tiempo, aunque se despliegue todo a la vez.

## Alternativas

- **Migrar al arrancar con un bloqueo:** funciona. Alarga el arranque de todas las réplicas y deja los permisos de esquema en el servicio.
- **Scripts SQL a mano:** control total. Se pierde la garantía de que el esquema corresponde al código desplegado.

## Consecuencias

- El orden del despliegue es fijo: primero migrar, después actualizar la API.
- Cada migración debe convivir con la versión anterior del código. Primero se amplía el esquema. Lo que sobra se retira en un despliegue posterior.
- El CI comprueba que el modelo y las migraciones coincidan (`has-pending-model-changes`). Hay una prueba que actualiza una base creada con el esquema anterior sin perder datos.
