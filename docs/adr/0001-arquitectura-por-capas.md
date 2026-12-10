# 0001. Arquitectura por capas con puertos en la capa de aplicación

## Contexto

La prueba pide arquitectura limpia o hexagonal, DTO en lugar de entidades y reglas que se prueben sin base de datos.

## Decisión

Cuatro proyectos. Las dependencias van en un solo sentido.

- **Domain:** entidades e invariantes (`Product`, `Category`, `BulkJob`…). No depende de nada.
- **Application:** casos de uso (`Services`), DTO, validadores y puertos (`Abstractions`): repositorios, caché, escritor masivo, cola, cifrado de contraseñas y emisión de tokens.
- **Infrastructure:** adaptadores de esos puertos (EF Core, Npgsql, Redis, JWT, trabajador en segundo plano).
- **Api:** controladores delgados, autenticación, errores y documentación.

Los puertos viven en Application, no en Domain: describen lo que el caso de uso necesita, no una regla de negocio.

Las entidades no tienen setters públicos. Se crean y se cambian con métodos que validan (`Product.Create`, `Product.Update`).

`ArchitectureTests` comprueba tres reglas:

- La dirección de las dependencias.
- Ningún controlador firma con una entidad.
- El dominio no tiene propiedades públicas mutables.

## Alternativas

- **EF en los controladores:** menos archivos. Mezcla HTTP, reglas y SQL. Cualquier regla exige levantar la base.
- **MediatR / CQRS completo:** más ceremonia para un catálogo de seis casos de uso.

## Consecuencias

- Las reglas se prueban con dobles de los puertos. Las unitarias corren en menos de un segundo.
- Cambiar Redis, el motor o la cola solo toca Infrastructure.
- Hay más archivos y mapeos entidad–DTO (`Mappers`). Es el precio de no exponer el modelo interno.
