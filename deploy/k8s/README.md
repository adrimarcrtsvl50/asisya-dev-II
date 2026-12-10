# Despliegue de ejemplo en Kubernetes

Estos manifiestos muestran cómo se despliega el proyecto en un clúster. Son un punto de partida:
hay que ajustar el registro de imágenes, el dominio, la red de pods y los recursos al entorno real.

| Archivo | Qué crea |
|---|---|
| `namespace.yaml` | Espacio de nombres `asisya` con el perfil de seguridad de pods `restricted` |
| `config.yaml` | Configuración no sensible de la API |
| `migrator-job.yaml` | Paso de migración (misma imagen de la API con `--migrate-only`) |
| `api.yaml` | Deployment, Service, HorizontalPodAutoscaler (3 a 10 réplicas) y PodDisruptionBudget de la API |
| `web.yaml` | Deployment y Service del nginx de borde (SPA y proxy `/api`) |
| `ingress.yaml` | Entrada pública con TLS |
| `kustomization.yaml` | Agrupa los manifiestos y fija nombre y versión de las imágenes |

PostgreSQL y Redis no están aquí: en un clúster real se usan como servicios administrados y la API
solo recibe sus cadenas de conexión.

## Pasos

1. Publica las imágenes en tu registro y ajusta `images` en `kustomization.yaml`.

   ```bash
   docker build -t registry.example.com/asisya/api:1.0.0 -f backend/src/Api/Dockerfile backend
   docker build -t registry.example.com/asisya/web:1.0.0 frontend
   docker push registry.example.com/asisya/api:1.0.0
   docker push registry.example.com/asisya/web:1.0.0
   ```

2. Crea el espacio de nombres y el secreto con los valores reales (no se versionan).

   ```bash
   kubectl apply -f deploy/k8s/namespace.yaml
   kubectl -n asisya create secret generic asisya-api-secrets \
     --from-literal=ConnectionStrings__Default='Host=...;Database=...;Username=...;Password=...' \
     --from-literal=ConnectionStrings__Redis='host:6379,password=...' \
     --from-literal=Jwt__Key="$(openssl rand -base64 48)" \
     --from-literal=Seed__AdminPassword='...'
   ```

3. Despliega. El Job de una versión anterior se borra antes porque un Job no se puede modificar.

   ```bash
   kubectl -n asisya delete job asisya-migrator --ignore-not-found
   kubectl apply -k deploy/k8s
   kubectl -n asisya wait --for=condition=complete --timeout=600s job/asisya-migrator
   kubectl -n asisya rollout status deployment/asisya-api
   ```

## Por qué es seguro escalar y actualizar

- La API no guarda estado: la caché y la cola de trabajos están en Redis y PostgreSQL.
- Las réplicas no migran. Una réplica nueva responde «no lista» en `/health/ready` mientras el
  esquema tenga migraciones pendientes, así que no recibe tráfico hasta que el Job termina; mientras
  tanto siguen atendiendo las réplicas anteriores (`maxUnavailable: 0`). Por eso cada migración
  debe ser compatible con la versión anterior del código (primero se amplía el esquema, después
  se retira lo que sobra).
- El PodDisruptionBudget mantiene al menos dos réplicas durante el mantenimiento de nodos.
- Al apagarse, una réplica devuelve a la cola el trabajo de carga que tuviera; si muere de golpe,
  otra lo retoma cuando vence su arrendamiento.
- Todos los contenedores corren sin privilegios y con el sistema de archivos de solo lectura.
- El límite de solicitudes se cuenta en cada réplica. Si hace falta un límite global exacto,
  se aplica en el Ingress o en el balanceador.

## Validación sin clúster

```bash
kubectl kustomize deploy/k8s | docker run --rm -i ghcr.io/yannh/kubeconform:latest -strict -summary -
```
