# 0006. Paginación con orden estable, índices compuestos y búsqueda por trigramas

## Contexto

Con 100.000 productos, ordenar por una columna con valores repetidos (existencias, precio) y
paginar con `OFFSET` repite u omite filas entre páginas, porque el orden de los empates no está
definido. Y una búsqueda con `ILIKE '%texto%'` sin índice recorre toda la tabla.

## Decisión

- **Orden total**: todo orden termina con `id` en la misma dirección. Cada orden permitido tiene su
  índice compuesto: `(created_at, id)`, `(unit_price, id)`, `(units_in_stock, id)` y `(product_name, id)`.
- **Búsqueda**: índices GIN de trigramas (`pg_trgm`) sobre `product_name` y `quantity_per_unit`.
  El planificador combina ambos (`BitmapOr`). Los caracteres `%` y `_` se tratan como texto.
- **Parámetros validados**: orden desconocido, rangos invertidos o `pageSize` fuera de 1 a 100
  responden 400 en lugar de corregirse en silencio.
- La paginación es por número de página (`page`, `pageSize`) con el total, que es lo que pide la
  prueba y lo que necesita la tabla de la interfaz.

## Alternativas

- **Paginación por cursor (keyset)**: coste constante en páginas muy profundas, pero no permite
  saltar a la página N ni mostrar «página 3 de 5.000». Queda como evolución natural: los índices
  compuestos ya la soportan.
- **Motor de búsqueda externo**: innecesario para buscar por nombre en un catálogo de este tamaño.

## Consecuencias

- Las pruebas de integración recorren páginas en los cuatro órdenes y verifican que no haya
  repetidos, y comprueban con `EXPLAIN` que se usan los índices.
- Sobre 100.000 productos: primera página en decenas de milisegundos y la última página (1.000 de
  1.000) también, porque el índice evita ordenar.
- El recuento total (`COUNT`) se ejecuta en cada página no guardada en caché; con filtros muy
  amplios es la parte más cara de la consulta.
- Cada índice adicional encarece la escritura. La carga de 100.000 filas mantiene los diez índices
  de `products` y sigue en unos 3,5 s.
