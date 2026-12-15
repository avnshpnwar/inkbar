# syntax=docker/dockerfile:1

# --- FRONTEND STAGE ---
FROM node:26-alpine AS frontend
WORKDIR /src

# the same version as packageManager in package.json
RUN npm install --global pnpm@12.23.0

# 1. Packages: only the manifests, so this layer is cached
COPY ./frontend/package.json ./frontend/pnpm-lock.yaml ./frontend/pnpm-workspace.yaml ./
RUN pnpm install --frozen-lockfile

# 2. Static files, with Excalidraw's fonts
COPY ./frontend/ ./
RUN pnpm build --outDir /dist --emptyOutDir

# --- BACKEND BUILD STAGE ---
FROM mcr.microsoft.com/dotnet/sdk:11.0-alpine AS backend
WORKDIR /src

# Native AOT toolchain (clang, build-base, zlib)
RUN apk add --no-cache clang build-base zlib-dev

# 1. Restore: only the project file, so this layer is cached
COPY ./backend/Inkbar/Inkbar.csproj ./Inkbar/
RUN dotnet restore ./Inkbar/Inkbar.csproj -r linux-musl-x64

# 2. Publish the native binary
COPY ./backend/.editorconfig ./
COPY ./backend/Inkbar/ ./Inkbar/
RUN dotnet publish ./Inkbar/Inkbar.csproj \
    -c Release \
    -r linux-musl-x64 \
    --no-restore \
    -o /app/publish \
    # keep readable exception stack traces (method names) in logs; false shows raw addresses
    -p:StackTraceSupport=true && \
    # native debug symbols (~30 MB) are only for debuggers; stack traces do not need them
    rm -f /app/publish/*.dbg

# --- RUNTIME STAGE ---
FROM mcr.microsoft.com/dotnet/runtime-deps:11.0-alpine AS runtime
WORKDIR /app

RUN apk add --no-cache nginx tini

# for a SQLite database; a volume mounted here gets this owner
RUN install -d -o $APP_UID -g $APP_UID /data

ARG GIT_COMMIT
ARG APP_VERSION

# Kestrel listens on loopback only; nginx (8080) is the single public port.
# GCHeapHardLimitPercent is hexadecimal: 0x4B = 75% of the container memory.
# Log levels: ASP.NET's own per-request lines duplicate RequestSummaryMiddleware.
# Log format: one line per entry, UTC time first. The space ending TimestampFormat separates it from the level.
ENV GIT_COMMIT=$GIT_COMMIT \
    APP_VERSION=$APP_VERSION \
    ASPNETCORE_HTTP_PORTS= \
    ASPNETCORE_URLS=http://127.0.0.1:5000 \
    DOTNET_GCHeapHardLimitPercent=4B \
    Logging__Console__FormatterOptions__SingleLine=true \
    Logging__Console__FormatterOptions__TimestampFormat="yyyy-MM-ddTHH:mm:ssZ " \
    Logging__Console__FormatterOptions__UseUtcTimestamp=true \
    Logging__LogLevel__Default=Information \
    Logging__LogLevel__Microsoft.AspNetCore=Warning \
    Logging__LogLevel__Microsoft.Hosting.Lifetime=Information

COPY --chmod=755 ./deploy/entrypoint.sh ./entrypoint.sh
COPY ./deploy/nginx.conf ./nginx.conf
COPY --from=frontend /dist/ ./wwwroot/
COPY --from=backend /app/publish/ ./

USER $APP_UID

EXPOSE 8080

HEALTHCHECK --interval=30s --timeout=3s CMD wget -qO- http://127.0.0.1:8080/health/live || exit 1

ENTRYPOINT ["/sbin/tini", "--", "/app/entrypoint.sh"]
