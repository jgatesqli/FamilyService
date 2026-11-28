# Family Organizer: one image containing the .NET API and the built Vue frontend (served as static files).
# Build stages run on the build machine's architecture; the final image supports amd64 and arm64.

# ---- Frontend ---------------------------------------------------------------
FROM --platform=$BUILDPLATFORM node:22-alpine AS web
WORKDIR /src/frontend
COPY frontend/package.json frontend/package-lock.json frontend/.npmrc ./
RUN npm ci --no-audit --no-fund
COPY frontend/ ./
RUN npm run build

# ---- Backend ----------------------------------------------------------------
FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:10.0 AS api
WORKDIR /src/backend
COPY backend/nuget.config backend/global.json backend/FamilyOrganizer.slnx ./
COPY backend/src/FamilyOrganizer.Domain/FamilyOrganizer.Domain.csproj src/FamilyOrganizer.Domain/
COPY backend/src/FamilyOrganizer.Application/FamilyOrganizer.Application.csproj src/FamilyOrganizer.Application/
COPY backend/src/FamilyOrganizer.Infrastructure/FamilyOrganizer.Infrastructure.csproj src/FamilyOrganizer.Infrastructure/
COPY backend/src/FamilyOrganizer.Api/FamilyOrganizer.Api.csproj src/FamilyOrganizer.Api/
RUN dotnet restore src/FamilyOrganizer.Api/FamilyOrganizer.Api.csproj
COPY backend/ ./
RUN dotnet publish src/FamilyOrganizer.Api/FamilyOrganizer.Api.csproj -c Release -o /app --no-restore /p:UseAppHost=false

# ---- Runtime ----------------------------------------------------------------
FROM mcr.microsoft.com/dotnet/aspnet:10.0
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/* \
    && mkdir -p /data \
    && chown -R $APP_UID /data
WORKDIR /app
COPY --from=api /app ./
COPY --from=web /src/frontend/dist ./wwwroot

ENV ASPNETCORE_HTTP_PORTS=8080 \
    Storage__DataPath=/data
EXPOSE 8080
VOLUME ["/data"]
USER $APP_UID

HEALTHCHECK --interval=30s --timeout=5s --start-period=30s --retries=3 CMD curl -fsS http://localhost:8080/healthz || exit 1
ENTRYPOINT ["dotnet", "FamilyOrganizer.Api.dll"]
