# 0009. Migraciones en un paso propio del despliegue

## Contexto

Si cada réplica migra al arrancar, tres réplicas que arrancan a la vez compiten por modificar el
esquema, y la API necesita permisos de administración de la base durante toda su vida.

## Decisión

- La misma imagen de la API acepta el argumento `--migrate-only`: aplica las migraciones, siembra
  los datos iniciales y termina.
- En Docker Compose ese paso es el servicio `migrator`; la API arranca solo cuando terminó bien.
  En Kubernetes es un `Job`.
- Las réplicas **no migran** (`Database__MigrateOnStartup=false`). Solo en desarrollo y en las
  pruebas se permite migrar al arrancar, por comodidad.
- `/health/ready` responde «no lista» mientras el esquema tenga migraciones pendientes, así que una
  réplica nueva no recibe tráfico antes de tiempo aunque se despliegue todo a la vez.

## Alternativas

- **Migrar al arrancar con un bloqueo**: funciona, pero alarga el arranque de todas las réplicas y
  mantiene los permisos de esquema en el servicio.
- **Scripts SQL aplicados a mano**: control total, pero se pierde la garantía de que el esquema
  corresponde al código desplegado.

## Consecuencias

- El despliegue tiene un orden: primero migrar, después actualizar la API.
- Cada migración debe ser compatible con la versión anterior del código mientras conviven
  (primero se amplía el esquema; lo que sobra se retira en un despliegue posterior).
- El CI comprueba que el modelo y las migraciones coincidan (`has-pending-model-changes`) y hay una
  prueba que actualiza una base creada con el esquema anterior sin perder datos.
