FROM node:22-alpine AS web-build
WORKDIR /src/kpi-web

COPY src/kpi-web/package.json src/kpi-web/package-lock.json ./
RUN npm ci

COPY src/kpi-web/ ./
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY KpiSystem.slnx ./
COPY src/KpiSystem.Domain/KpiSystem.Domain.csproj src/KpiSystem.Domain/
COPY src/KpiSystem.Storage/KpiSystem.Storage.csproj src/KpiSystem.Storage/
COPY src/KpiSystem.Ingestion/KpiSystem.Ingestion.csproj src/KpiSystem.Ingestion/
COPY src/KpiSystem.Api/KpiSystem.Api.csproj src/KpiSystem.Api/

RUN dotnet restore src/KpiSystem.Api/KpiSystem.Api.csproj

COPY src/ src/
RUN dotnet publish src/KpiSystem.Api/KpiSystem.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

COPY --from=build /app/publish ./
COPY --from=web-build /src/KpiSystem.Api/wwwroot ./wwwroot
COPY db/ ./db/

ENTRYPOINT ["dotnet", "KpiSystem.Api.dll"]
