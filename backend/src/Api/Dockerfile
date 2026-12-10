FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Primero solo los archivos de proyecto: la restauración queda en caché mientras no cambien las dependencias.
COPY nuget.config global.json Directory.Build.props Directory.Packages.props .editorconfig ./
COPY src/Domain/Asisya.Domain.csproj src/Domain/
COPY src/Application/Asisya.Application.csproj src/Application/
COPY src/Infrastructure/Asisya.Infrastructure.csproj src/Infrastructure/
COPY src/Api/Asisya.Api.csproj src/Api/
RUN dotnet restore src/Api/Asisya.Api.csproj

COPY src/ src/
# Las puertas de calidad (analizadores como errores) las aplica el CI; aquí solo se empaqueta.
RUN dotnet publish src/Api/Asisya.Api.csproj -c Release -o /app/publish --no-restore -p:UseAppHost=false -p:TreatWarningsAsErrors=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0-alpine AS final
WORKDIR /app
# La imagen base ya escucha en el puerto 8080 (ASPNETCORE_HTTP_PORTS).
ENV ASPNETCORE_ENVIRONMENT=Production
EXPOSE 8080

COPY --from=build --chown=app:app /app/publish .

# La imagen trae un usuario sin privilegios; la API no necesita ser root.
USER app

# Comprueba que el proceso responde. La disponibilidad de la base y la caché se consulta en /health/ready.
HEALTHCHECK --interval=10s --timeout=3s --start-period=20s --retries=5 \
  CMD wget -qO- http://127.0.0.1:8080/health/live || exit 1

ENTRYPOINT ["dotnet", "Asisya.Api.dll"]
