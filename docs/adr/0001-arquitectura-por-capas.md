# 0001. Arquitectura por capas con puertos en la capa de aplicación

## Contexto

La prueba pide una arquitectura limpia o hexagonal, DTO en lugar de entidades en la API y código
que se pueda probar sin base de datos.

## Decisión

Cuatro proyectos con dependencias en un solo sentido:

- **Domain**: entidades con sus invariantes (`Product`, `Category`, `BulkJob`…). No depende de nada.
- **Application**: casos de uso (`Services`), DTO, validadores y los **puertos** (`Abstractions`):
  repositorios, caché, escritor masivo, cola de trabajos, cifrado de contraseñas y emisión de tokens.
- **Infrastructure**: adaptadores de esos puertos (EF Core, Npgsql, Redis, JWT, trabajador en segundo plano).
- **Api**: controladores delgados, autenticación, errores y documentación.

Los puertos viven en Application y no en Domain, porque describen lo que los casos de uso necesitan,
no reglas del negocio. Las entidades no tienen setters públicos: se crean y se modifican con
métodos que validan (`Product.Create`, `Product.Update`).

Las reglas se comprueban con pruebas de arquitectura (`ArchitectureTests`): dirección de las
dependencias, ninguna entidad en la firma de un controlador y ninguna propiedad pública mutable
en el dominio.

## Alternativas

- **Una sola capa con EF en los controladores**: más corta, pero mezcla HTTP, reglas y SQL, y obliga
  a levantar la base para probar cualquier regla.
- **MediatR / CQRS completo**: añade una pieza y mucha ceremonia para un catálogo con seis casos de uso.

## Consecuencias

- Las reglas se prueban con dobles de los puertos: las pruebas unitarias corren en menos de un segundo.
- Cambiar Redis, el motor de base o la cola solo toca Infrastructure.
- Hay más archivos y mapeos explícitos entre entidades y DTO (`Mappers`), que es el precio de no
  exponer el modelo interno.
