# syntax=docker/dockerfile:1
# Imagen de la API (target "api") y del bundle de migraciones de EF (target "migraciones"). Design D11 y D14.
#   docker build --target api -t controlsupport-api NetCore
#   docker build --target migraciones -t controlsupport-migraciones NetCore

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY global.json Directory.Build.props Directory.Packages.props BannedSymbols.txt .editorconfig ./
COPY ControlSupport.Api/ControlSupport.Api.csproj ControlSupport.Api/
RUN dotnet restore ControlSupport.Api/ControlSupport.Api.csproj
COPY ControlSupport.Api/ ControlSupport.Api/
RUN dotnet publish ControlSupport.Api/ControlSupport.Api.csproj --configuration Release --no-restore --output /app/publish

FROM build AS bundle
ARG DOTNET_EF_VERSION=10.0.*
RUN dotnet tool install --global dotnet-ef --version "${DOTNET_EF_VERSION}"
ENV PATH="${PATH}:/root/.dotnet/tools"
RUN dotnet ef migrations bundle --project ControlSupport.Api --configuration Release --output /app/efbundle

# Aplica las migraciones con el rol dueño del esquema (controlsupport_migraciones) y termina.
# Usa la imagen aspnet porque el bundle depende del framework del proyecto web.
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS migraciones
WORKDIR /app
COPY --from=bundle /app/efbundle .
USER $APP_UID
ENTRYPOINT ["/bin/sh", "-c", "exec ./efbundle --connection \"$ConnectionStrings__Migraciones\""]

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS api
RUN apt-get update \
    && apt-get install --yes --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
USER $APP_UID
HEALTHCHECK --interval=15s --timeout=5s --start-period=20s --retries=3 \
    CMD curl --fail --silent http://localhost:8080/api/v1/health > /dev/null || exit 1
ENTRYPOINT ["dotnet", "ControlSupport.Api.dll"]
