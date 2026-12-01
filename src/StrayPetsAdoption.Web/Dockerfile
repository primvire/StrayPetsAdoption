# syntax=docker/dockerfile:1
# For builds whose root directory is this folder. Keep in step with the Dockerfile in the repository root.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY StrayPetsAdoption.Web.csproj ./
RUN dotnet restore StrayPetsAdoption.Web.csproj
COPY . .
RUN dotnet publish StrayPetsAdoption.Web.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app ./
COPY --chmod=755 docker-entrypoint.sh /usr/local/bin/

# Mount a persistent disk at /data. TrustAllProxies: only the platform's proxy may reach the container.
ENV ASPNETCORE_ENVIRONMENT=Production \
    Storage__Root=/data \
    ReverseProxy__TrustAllProxies=true \
    TZ=Asia/Manila

EXPOSE 8080
# Starts as root only to take ownership of the mounted disk, then runs the app as the unprivileged app user.
ENTRYPOINT ["docker-entrypoint.sh"]
