FROM node:26-alpine AS build
WORKDIR /app
COPY package.json package-lock.json ./
RUN npm ci
COPY . .
RUN npm run build

# nginx sin privilegios: el proceso corre como el usuario nginx (UID 101), no como root.
FROM nginxinc/nginx-unprivileged:1.28-alpine AS final
# Servicio de la API al que se reenvían las llamadas (nombre:puerto dentro de la red de Docker).
ENV API_UPSTREAM=backend:8080
# Red del balanceador que haya delante, si lo hay (por defecto, ninguna).
ENV TRUSTED_PROXY_CIDR=127.0.0.1/32
# Con 1 se registran también las solicitudes que terminan bien (por defecto, solo las fallidas).
ENV ACCESS_LOG_SUCCESS=0
# El arranque de la imagen publica el DNS del contenedor en NGINX_LOCAL_RESOLVERS para la plantilla.
ENV NGINX_ENTRYPOINT_LOCAL_RESOLVERS=1
COPY nginx/security-headers.conf nginx/proxy.conf nginx/problem-pages.conf /etc/nginx/snippets/
COPY nginx/default.conf.template /etc/nginx/templates/default.conf.template
COPY --from=build /app/dist /usr/share/nginx/html
EXPOSE 3000 8080
HEALTHCHECK --interval=10s --timeout=3s --retries=5 CMD wget -qO- http://127.0.0.1:3000/healthz || exit 1
