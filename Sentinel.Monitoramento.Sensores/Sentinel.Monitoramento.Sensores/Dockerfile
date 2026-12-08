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
COPY Sentinel.Monitoramento.Sensores/Sentinel.Monitoramento.Sensores/Sentinel.Monitoramento.Sensores.csproj Sentinel.Monitoramento.Sensores/Sentinel.Monitoramento.Sensores/
RUN dotnet restore Sentinel.Monitoramento.Sensores/Sentinel.Monitoramento.Sensores/Sentinel.Monitoramento.Sensores.csproj

COPY Sentinel.Monitoramento.Sensores/Sentinel.Monitoramento.Sensores/ Sentinel.Monitoramento.Sensores/Sentinel.Monitoramento.Sensores/
RUN dotnet publish Sentinel.Monitoramento.Sensores/Sentinel.Monitoramento.Sensores/Sentinel.Monitoramento.Sensores.csproj -c $BUILD_CONFIGURATION -o /app/publish --no-restore /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "Sentinel.Monitoramento.Sensores.dll"]
