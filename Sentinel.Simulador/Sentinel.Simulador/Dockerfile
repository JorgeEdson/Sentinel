FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
WORKDIR /app
EXPOSE 8080

USER root
RUN apt-get update && apt-get install -y --no-install-recommends curl && rm -rf /var/lib/apt/lists/*
USER $APP_UID

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src

COPY Directory.Build.props Directory.Packages.props ./
COPY Sentinel.Simulador/Sentinel.Simulador/Sentinel.Simulador.csproj Sentinel.Simulador/Sentinel.Simulador/
RUN dotnet restore Sentinel.Simulador/Sentinel.Simulador/Sentinel.Simulador.csproj

COPY Sentinel.Simulador/Sentinel.Simulador/ Sentinel.Simulador/Sentinel.Simulador/
RUN dotnet publish Sentinel.Simulador/Sentinel.Simulador/Sentinel.Simulador.csproj -c $BUILD_CONFIGURATION -o /app/publish --no-restore /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "Sentinel.Simulador.dll"]
