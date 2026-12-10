FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY ["AsisyaProducts.sln", "./"]
COPY ["src/Domain/Asisya.Domain.csproj", "src/Domain/"]
COPY ["src/Application/Asisya.Application.csproj", "src/Application/"]
COPY ["src/Infrastructure/Asisya.Infrastructure.csproj", "src/Infrastructure/"]
COPY ["src/Api/Asisya.Api.csproj", "src/Api/"]
COPY ["tests/UnitTests/Asisya.UnitTests.csproj", "tests/UnitTests/"]
COPY ["tests/IntegrationTests/Asisya.IntegrationTests.csproj", "tests/IntegrationTests/"]

RUN dotnet restore "AsisyaProducts.sln"

COPY . .
WORKDIR "/src/src/Api"
RUN dotnet build "Asisya.Api.csproj" -c Release -o /app/build
RUN dotnet publish "Asisya.Api.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080

COPY --from=build --chown=app:app /app/publish .
USER app
ENTRYPOINT ["dotnet", "Asisya.Api.dll"]
