# Registro de decisiones de arquitectura

Cada archivo explica una decisión: el problema, lo que se eligió, lo que se descartó y lo que cuesta.

| N.º | Decisión |
|---|---|
| [0001](0001-arquitectura-por-capas.md) | Arquitectura por capas con puertos en la capa de aplicación |
| [0002](0002-plataforma-net-10.md) | .NET 10 con versiones centralizadas y analizadores como errores |
| [0003](0003-carga-masiva-con-copy.md) | Carga masiva con `COPY` binario en una sola transacción |
| [0004](0004-cola-de-trabajos-en-postgresql.md) | Cola de trabajos durable en PostgreSQL |
| [0005](0005-cache-distribuida.md) | Caché distribuida con invalidación por región |
| [0006](0006-consultas-paginacion-y-busqueda.md) | Paginación con orden estable, índices compuestos y búsqueda por trigramas |
| [0007](0007-concurrencia-optimista.md) | Concurrencia optimista con `xmin`, `ETag` e `If-Match` |
| [0008](0008-autenticacion-y-autorizacion.md) | JWT, políticas por rol y límite de solicitudes |
| [0009](0009-migraciones-en-paso-propio.md) | Migraciones en un paso propio del despliegue |
| [0010](0010-borde-nginx.md) | Un único nginx de borde para la SPA y la API |
