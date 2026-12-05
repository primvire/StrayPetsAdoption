# syntax=docker/dockerfile:1
# Production image. Railway builds it automatically (see railway.json); `docker build .` works locally too.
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
COPY --chmod=755 docker-entrypoint.sh /usr/local/bin/

# Mount a persistent volume at /data. TrustAllProxies: only Railway's proxy can reach the container.
# Secrets (connection string, RESEND_API_KEY, encryption key) are set as service variables, never here.
ENV ASPNETCORE_ENVIRONMENT=Production \
    Storage__Root=/data \
    ReverseProxy__TrustAllProxies=true

EXPOSE 8080
# Starts as root only to take ownership of the mounted volume, then runs the app as the unprivileged app user.
ENTRYPOINT ["docker-entrypoint.sh"]
