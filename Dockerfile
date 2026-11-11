# ASP.NET Core backend with Svelte frontend build baked in.
FROM node:20-alpine AS frontend-build
WORKDIR /frontend

# rsync is required by `npm run build` (the build script does
# `vite build && rsync -a --delete build-staging/ build/` so the
# host bind-mount workflow stays valid). node:20-alpine doesn't
# ship rsync by default — install it before invoking the build.
RUN apk add --no-cache rsync

# Build arguments for frontend configuration (passed at build time)
ARG VITE_PUBLIC_API_URL
ARG VITE_IMAGE_SERVICE_URL

# Set as environment variables for the build process
ENV VITE_PUBLIC_API_URL=${VITE_PUBLIC_API_URL}
ENV VITE_IMAGE_SERVICE_URL=${VITE_IMAGE_SERVICE_URL}
ENV NODE_OPTIONS=--max-old-space-size=4096

COPY frontend/package*.json ./
RUN npm ci
COPY frontend/ ./
# Generate SvelteKit types before build
RUN npx svelte-kit sync
RUN npm run build

FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS base
WORKDIR /app
EXPOSE 80
EXPOSE 443

FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src
COPY ["SailNexus.csproj", "."]
# Retry dotnet restore — buildkit's DNS sandbox occasionally fails to
# resolve api.nuget.org (NU1301 'Resource temporarily unavailable')
# mid-restore, killing the entire image build. The NuGet packages
# themselves are reliable; the failures are transient network/DNS.
# Retry up to 5 times with backoff before giving up.
RUN for i in 1 2 3 4 5; do \
        echo "dotnet restore attempt $i/5" && \
        dotnet restore "./SailNexus.csproj" && break || \
        (echo "restore failed, sleeping ${i}0s..." && sleep ${i}0); \
        if [ "$i" = "5" ]; then exit 1; fi; \
    done
COPY . .
WORKDIR "/src/."
RUN dotnet build "SailNexus.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "SailNexus.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
COPY --from=frontend-build /frontend/build ./wwwroot/dist

# Healthcheck binary. Copied from the SDK builder stage (which is also
# Debian bookworm and already has curl baked in) instead of running
# `apt-get update && apt-get install -y curl` here. Buildkit DNS can
# fail intermittently when reaching deb.debian.org (no fallback
# nameserver in the build sandbox) and a transient "Temporary failure
# resolving 'deb.debian.org'" would otherwise break the whole image
# build with no recovery path. Copying the binary + its dynamic libs
# from a stage that's already pulled this image guarantees the build
# never depends on apt's network at this point.
COPY --from=build /usr/bin/curl /usr/bin/curl
COPY --from=build /lib/x86_64-linux-gnu/libcurl.so.4 /lib/x86_64-linux-gnu/
COPY --from=build /lib/x86_64-linux-gnu/libnghttp2.so.14 /lib/x86_64-linux-gnu/
COPY --from=build /lib/x86_64-linux-gnu/libidn2.so.0 /lib/x86_64-linux-gnu/
COPY --from=build /lib/x86_64-linux-gnu/librtmp.so.1 /lib/x86_64-linux-gnu/
COPY --from=build /lib/x86_64-linux-gnu/libssh2.so.1 /lib/x86_64-linux-gnu/
COPY --from=build /lib/x86_64-linux-gnu/libpsl.so.5 /lib/x86_64-linux-gnu/
COPY --from=build /lib/x86_64-linux-gnu/libssl.so.3 /lib/x86_64-linux-gnu/
COPY --from=build /lib/x86_64-linux-gnu/libcrypto.so.3 /lib/x86_64-linux-gnu/
COPY --from=build /lib/x86_64-linux-gnu/libgssapi_krb5.so.2 /lib/x86_64-linux-gnu/
COPY --from=build /lib/x86_64-linux-gnu/libldap-2.5.so.0 /lib/x86_64-linux-gnu/
COPY --from=build /lib/x86_64-linux-gnu/liblber-2.5.so.0 /lib/x86_64-linux-gnu/
COPY --from=build /lib/x86_64-linux-gnu/libzstd.so.1 /lib/x86_64-linux-gnu/
COPY --from=build /lib/x86_64-linux-gnu/libbrotlidec.so.1 /lib/x86_64-linux-gnu/
COPY --from=build /lib/x86_64-linux-gnu/libunistring.so.2 /lib/x86_64-linux-gnu/
COPY --from=build /lib/x86_64-linux-gnu/libgnutls.so.30 /lib/x86_64-linux-gnu/
COPY --from=build /lib/x86_64-linux-gnu/libhogweed.so.6 /lib/x86_64-linux-gnu/
COPY --from=build /lib/x86_64-linux-gnu/libnettle.so.8 /lib/x86_64-linux-gnu/
COPY --from=build /lib/x86_64-linux-gnu/libgmp.so.10 /lib/x86_64-linux-gnu/
COPY --from=build /lib/x86_64-linux-gnu/libkrb5.so.3 /lib/x86_64-linux-gnu/
COPY --from=build /lib/x86_64-linux-gnu/libk5crypto.so.3 /lib/x86_64-linux-gnu/
COPY --from=build /lib/x86_64-linux-gnu/libcom_err.so.2 /lib/x86_64-linux-gnu/
COPY --from=build /lib/x86_64-linux-gnu/libkrb5support.so.0 /lib/x86_64-linux-gnu/
COPY --from=build /lib/x86_64-linux-gnu/libsasl2.so.2 /lib/x86_64-linux-gnu/
COPY --from=build /lib/x86_64-linux-gnu/libp11-kit.so.0 /lib/x86_64-linux-gnu/
COPY --from=build /lib/x86_64-linux-gnu/libtasn1.so.6 /lib/x86_64-linux-gnu/
COPY --from=build /lib/x86_64-linux-gnu/libkeyutils.so.1 /lib/x86_64-linux-gnu/
COPY --from=build /lib/x86_64-linux-gnu/libffi.so.8 /lib/x86_64-linux-gnu/
COPY --from=build /lib/x86_64-linux-gnu/libbrotlicommon.so.1 /lib/x86_64-linux-gnu/

ENTRYPOINT ["dotnet", "SailNexus.dll"]
