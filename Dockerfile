# syntax=docker/dockerfile:1
# For builds from the repository root. Keep in step with src/StrayPetsAdoption.Web/Dockerfile.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY global.json ./
COPY src/StrayPetsAdoption.Web/StrayPetsAdoption.Web.csproj src/StrayPetsAdoption.Web/
RUN dotnet restore src/StrayPetsAdoption.Web/StrayPetsAdoption.Web.csproj
COPY src/ src/
RUN dotnet publish src/StrayPetsAdoption.Web/StrayPetsAdoption.Web.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app ./
COPY --chmod=755 src/StrayPetsAdoption.Web/docker-entrypoint.sh /usr/local/bin/

# Mount a persistent disk at /data. TrustAllProxies: only the platform's proxy may reach the container.
ENV ASPNETCORE_ENVIRONMENT=Production \
    Storage__Root=/data \
    ReverseProxy__TrustAllProxies=true \
    TZ=Asia/Manila

EXPOSE 8080
# Starts as root only to take ownership of the mounted disk, then runs the app as the unprivileged app user.
ENTRYPOINT ["docker-entrypoint.sh"]
