# 0006. Paginación con orden estable, índices compuestos y búsqueda por trigramas

## Contexto

Con 100.000 productos, ordenar por una columna con valores repetidos (existencias, precio) y paginar con `OFFSET` repite u omite filas: el orden de los empates no está definido. Un `ILIKE '%texto%'` sin índice recorre toda la tabla.

## Decisión

- **Orden total:** todo orden termina con `id` en la misma dirección. Cada orden permitido tiene su índice: `(created_at, id)`, `(unit_price, id)`, `(units_in_stock, id)` y `(product_name, id)`.
- **Búsqueda:** índices GIN de trigramas (`pg_trgm`) sobre `product_name` y `quantity_per_unit`. El planificador los combina (`BitmapOr`). `%` y `_` se escapan y se buscan como texto.
- **Texto mínimo:** la búsqueda debe traer al menos tres letras o números seguidos. Con menos no hay trigrama y la consulta recorrería la tabla. La API responde 400 y no la ejecuta.
- **Parámetros:** orden desconocido, rangos invertidos, `pageSize` fuera de 1 a 100 o textos con caracteres de control (U+0000 incluido, que la base no admite) responden 400. No se corrigen en silencio.
- Una página cuyo desplazamiento, `(page − 1) × pageSize`, no cabe en un entero de 32 bits se calcula en 64 bits y se rechaza antes de llegar a la base.
- **Descontinuados:** son una fracción pequeña del catálogo. Tienen un índice parcial, `(created_at, id) WHERE discontinued`, que sirve el recuento y la página y casi no cuesta al insertar.
- La paginación es por número de página (`page`, `pageSize`) con el total. Es lo que pide la prueba y lo que necesita la tabla de la interfaz.

## Alternativas

- **Paginación por cursor (keyset):** coste constante en páginas muy profundas. No permite saltar a la página N ni mostrar «página 3 de 5.000». Queda como evolución: los índices compuestos ya la soportan.
- **Motor de búsqueda externo:** innecesario para buscar por nombre en un catálogo de este tamaño.

## Consecuencias

- Las pruebas de integración recorren páginas en los cuatro órdenes, comprueban que no haya repetidos y verifican con `EXPLAIN` que se usan los índices.
- Sobre 100.000 productos, la primera página y la última (1.000 de 1.000) salen en decenas de milisegundos: el índice evita ordenar.
- El `COUNT` se ejecuta en cada página que no está en caché. Con filtros muy amplios es la parte más cara. Tras una carga grande, el mantenimiento de la tabla (ADR 0003) permite contar leyendo solo un índice desde la primera consulta.
- Un índice solo ayuda cuando el filtro descarta la mayor parte de la tabla. Si el texto aparece en una fracción grande (por ejemplo «rack», en la mitad), PostgreSQL recorre la tabla para contar y es la decisión correcta: hay que leer esas filas de todos modos. A mucha mayor escala ese total se acotaría («más de 10.000 resultados») en lugar de contarse exacto.
- Cada índice adicional encarece la escritura. La carga de 100.000 filas mantiene los once índices de `products` y tarda entre 3,3 y 3,9 s.
