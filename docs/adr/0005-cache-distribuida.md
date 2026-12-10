# 0005. Caché distribuida con invalidación por región

## Contexto

Con una caché en memoria por réplica, crear o borrar un producto deja a otras réplicas con datos viejos hasta que vence su copia.

## Decisión

Puerto `ICatalogCache`: `GetOrCreateAsync(región, clave, vigencia, fábrica)` e `InvalidateAsync(región)`. El adaptador usa `IDistributedCache`.

- **Redis** con varias réplicas (`Cache__Provider=Redis`). **Memoria** con tope de tamaño para una sola instancia o para desarrollo.
- **Invalidación por región:** cada región (productos, categorías) tiene un testigo aleatorio dentro de todas sus claves. Invalidar es cambiar el testigo. Las entradas viejas dejan de encontrarse y vencen solas. El coste es fijo, sin recorrer claves. Un testigo aleatorio no puede retroceder si dos réplicas invalidan a la vez; un contador sí.
- **Si Redis falla, la API sigue.** Lee de la base y `/health/ready` informa «Degraded». Tras el primer fallo la caché queda en pausa 15 s para las solicitudes. El almacén no se vuelve a consultar en cada lectura: solo la primera solicitud de cada réplica paga la espera.
- Las invalidaciones y la comprobación de salud sí lo intentan siempre, con un tope de 250 ms. Son las que detectan pronto que volvió.
- **Al volver se descarta lo guardado.** Antes de leer nada se cambian los testigos de todas las regiones: durante la caída pudieron perderse invalidaciones, propias o de otras réplicas.
- **Una carga se publica en orden:** primero se invalida la caché; después se pone al día la tabla y se cierra el trabajo (ADR 0004). Ninguna réplica sirve páginas anteriores mientras tanto.
- No se guardan las páginas con texto de búsqueda (claves sin límite). La foto no se duplica en cada detalle: se guarda una vez por categoría.

## Alternativas

- **Borrar claves por patrón (`SCAN` + `DEL`):** el coste crece con el número de claves y hay una ventana de carrera mientras se borra.
- **Solo vigencias cortas:** sencillo, pero durante ese tiempo las réplicas no coinciden.
- **Caché de salida de ASP.NET:** no comparte invalidación entre réplicas sin un almacén propio y trabaja por URL, no por región de datos.

## Consecuencias

- Una escritura en cualquier réplica se ve en todas en la lectura siguiente. Hay pruebas con dos instancias y se comprobó con tres réplicas reales.
- Cada lectura en caché consulta primero el testigo de la región: dos viajes a Redis en lugar de uno.
- Las entradas invalidadas ocupan memoria hasta que vencen. Redis tiene un tope y expulsa las claves con vigencia.
- Con Redis detenido, las lecturas tardan lo mismo que sin caché (12 a 19 ms medidos). Las escrituras tardan unas décimas más, por el intento de invalidar.
- Si solo una réplica pierde Redis, sus escrituras no pueden invalidar la caché que las demás siguen usando. Esas pueden servir datos anteriores hasta que venzan (1 minuto los listados, 5 los detalles) o hasta que esa réplica vuelva a conectar y descarte todo.
