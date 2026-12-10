# 0005. Caché distribuida con invalidación por región

## Contexto

Con una caché en memoria por réplica, después de crear o borrar un producto unas réplicas
responden con datos viejos hasta que vence su copia.

## Decisión

Puerto `ICatalogCache` (`GetOrCreateAsync(región, clave, vigencia, fábrica)` e
`InvalidateAsync(región)`) con un adaptador sobre `IDistributedCache`:

- **Redis** cuando hay varias réplicas (`Cache__Provider=Redis`), **memoria** con tope de tamaño
  para una sola instancia o para desarrollo.
- **Invalidación por región**: cada región (productos, categorías) tiene un testigo aleatorio que
  forma parte de todas sus claves. Invalidar es cambiar el testigo: las entradas viejas dejan de
  encontrarse y vencen solas. Es una operación de coste fijo, sin recorrer claves, y un testigo
  aleatorio no puede «retroceder» si dos réplicas invalidan a la vez (un contador sí).
- **Si Redis falla, la API sigue**: lee de la base y `/health/ready` informa «Degraded». Tras el
  primer fallo la caché queda en pausa (15 s para las solicitudes) y el almacén no se vuelve a
  consultar en cada lectura: solo la primera solicitud de cada réplica paga el tiempo de espera.
  Las invalidaciones y la comprobación de salud sí lo intentan siempre, sin esperarlo más de
  250 ms; son las que detectan pronto que volvió.
- **Al volver se descarta lo guardado**: antes de leer nada se cambian los testigos de todas las
  regiones, porque durante la caída pudieron perderse invalidaciones, propias o de otras réplicas.
- **Una carga se publica en orden**: primero se invalida la caché y después se pone al día la tabla
  y se cierra el trabajo (ADR 0004), para que ninguna réplica sirva páginas anteriores mientras tanto.
- No se guardan las páginas con texto de búsqueda (claves sin límite) ni se duplica la foto en cada
  detalle: la foto se guarda una vez por categoría.

## Alternativas

- **Borrar claves por patrón (`SCAN` + `DEL`)**: coste proporcional al número de claves y ventana
  de carrera mientras se borra.
- **Solo vigencias cortas**: sencillo, pero durante ese tiempo las réplicas no coinciden.
- **Caché de salida de ASP.NET (output cache)**: no comparte invalidación entre réplicas sin un
  almacén propio y trabaja por URL, no por región de datos.

## Consecuencias

- Una escritura en cualquier réplica se ve en todas en la lectura siguiente (hay pruebas con dos
  instancias y se comprobó con tres réplicas reales).
- Cada lectura en caché consulta primero el testigo de la región: dos viajes a Redis en lugar de uno.
- Las entradas invalidadas ocupan memoria hasta que vencen; Redis se configura con un tope y
  expulsión de las claves con vigencia.
- Con Redis detenido, las lecturas tardan lo mismo que sin caché (12 a 19 ms medidos) y las
  escrituras unas décimas más, por el intento de invalidar.
- Si solo una réplica pierde el acceso a Redis, sus escrituras no pueden invalidar la caché que
  las demás siguen usando: estas podrían servir datos anteriores hasta que venzan (1 minuto los
  listados, 5 los detalles) o hasta que esa réplica vuelva a conectar y descarte todo.
