# Build the React app
FROM node:20-bookworm-slim AS web
WORKDIR /web
COPY web/package.json web/package-lock.json ./
RUN npm ci
COPY web/ ./
RUN npm run build

# Publish the API
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS api
WORKDIR /src
COPY api/HomeScorecard.Api/HomeScorecard.Api.csproj HomeScorecard.Api/
RUN dotnet restore HomeScorecard.Api/HomeScorecard.Api.csproj
COPY api/HomeScorecard.Api/ HomeScorecard.Api/
RUN dotnet publish HomeScorecard.Api/HomeScorecard.Api.csproj -c Release -o /out --no-restore

# Runtime: the API serves the built React files from wwwroot
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=api /out ./
COPY --from=web /web/dist ./wwwroot
COPY itinerary_locations.json ./seed/itinerary_locations.json
RUN mkdir -p /app/data && chown -R app:app /app/data

ENV ASPNETCORE_URLS=http://+:3000 \
    Storage__FilePath=/app/data/itinerary_locations.json \
    Storage__SeedPath=/app/seed/itinerary_locations.json

USER app
EXPOSE 3000

HEALTHCHECK --interval=30s --timeout=10s --start-period=5s --retries=3 \
  CMD curl -f http://localhost:3000/health || exit 1

ENTRYPOINT ["dotnet", "HomeScorecard.Api.dll"]
