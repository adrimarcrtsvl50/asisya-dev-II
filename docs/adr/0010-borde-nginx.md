# 0010. Un único nginx de borde para la SPA y la API

## Contexto

Para poder escalar, la API no puede tener un nombre de contenedor ni un puerto fijos. Y si la SPA
llama desde el navegador a una dirección fija de la API, son dos orígenes y hace falta CORS.

## Decisión

El contenedor `web` es el único punto de entrada:

- Sirve la SPA y reenvía `/api/` a la API. Para el navegador todo es un mismo origen: no hace
  falta CORS y la SPA usa una dirección relativa.
- La solicitud pasa con su prefijo `/api`. La API lo reconoce, lo quita para enrutar y lo conserva
  en los enlaces que devuelve (la cabecera `Location`, la ruta de las fotos), así que el borde no
  tiene que reescribir respuestas y un enlace se puede seguir por el mismo puerto por el que llegó.
- Los errores que genera el propio borde (cuerpo de más de 12 MB, API caída o lenta, solicitud mal
  formada) salen como `application/problem+json`, igual que los de la API; los que devuelve la API
  pasan sin tocar. La cabecera `Server` no revela la versión.
- Publica además la API directa en otro puerto, para Swagger, `curl` y otros clientes.
- Reparte entre las réplicas con `upstream … resolve`: nginx vuelve a consultar el DNS interno
  cada pocos segundos y descubre las réplicas que aparecen o desaparecen, sin reiniciarse.
- Hay **un solo salto** entre el cliente y la API. nginx envía la dirección real del cliente y
  descarta cualquier `X-Forwarded-For` que traiga la solicitud; por eso el límite por IP no se
  puede burlar falseando la cabecera.
- Corre sin privilegios (imagen `nginx-unprivileged`), con cabeceras de seguridad, y solo comprime
  los archivos estáticos: las respuestas de la API ya vienen comprimidas y con su `ETag`.
- Solo registra las solicitudes que no terminan bien (4xx, 5xx y las que el cliente abandona).
  nginx escribe cada línea de registro en su salida estándar y espera a que alguien la lea. Con
  todo el tráfico registrado, la prueba de carga pasaba con el stack en segundo plano y fallaba
  con `docker compose up` en primer plano: la terminal no alcanzaba a mostrar unas 1.800 líneas
  por segundo, Docker dejaba de vaciar la salida del contenedor y el proxy se detenía entre 5 y
  15 segundos cada pocos segundos, con la API, la base y Redis ociosos. `ACCESS_LOG_SUCCESS=1`
  vuelve a registrarlas todas.

## Alternativas

- **Un balanceador aparte (Traefik, HAProxy) delante de nginx**: dos saltos y dos configuraciones
  para lo mismo.
- **Publicar un puerto por réplica**: obliga al cliente a conocer las réplicas.
- **Servir la SPA desde la API**: acopla el despliegue de la interfaz al de la API.

## Consecuencias

- `docker compose up --build --scale backend=3` funciona sin editar archivos.
- En Kubernetes el reparto lo hace el `Service`; el mismo contenedor sirve la SPA y el proxy, y la
  red del controlador de entrada se declara en `TRUSTED_PROXY_CIDR`.
- El borde es una sola instancia en Compose. En un despliegue real se replica detrás del
  balanceador de la plataforma.
- Las solicitudes correctas no dejan línea en el borde. Su seguimiento está en las trazas y
  métricas que la API exporta con OpenTelemetry; el CI comprueba que el borde no las registre.
