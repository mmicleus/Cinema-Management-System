# Cinema Management System: one container serves the API and the Blazor WebAssembly client.
# Build:  docker build -t cinema-ms .
# Run:    see DEPLOYMENT.md for the environment variables it needs.

# ---------- build ----------
FROM mcr.microsoft.com/dotnet/sdk:7.0 AS build
WORKDIR /src

# Restore first, so this layer is cached until a project file changes.
COPY Shared/BlazorCinemaMS.Shared.csproj Shared/
COPY Client/BlazorCinemaMS.Client.csproj Client/
COPY Server/BlazorCinemaMS.Server.csproj Server/
RUN dotnet restore Server/BlazorCinemaMS.Server.csproj

COPY . .
RUN dotnet publish Server/BlazorCinemaMS.Server.csproj -c Release -o /app --no-restore

# ---------- runtime ----------
FROM mcr.microsoft.com/dotnet/aspnet:7.0 AS runtime
WORKDIR /app
COPY --from=build /app .

# HTTPS is handled by the host in front of the container; the app listens on plain HTTP 8080.
ENV ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_ENVIRONMENT=Production \
    Database__Provider=SqlServer
EXPOSE 8080

# Run without root privileges (.NET 7 images have no built-in non-root user, so create one).
RUN useradd --uid 1654 --no-create-home --shell /usr/sbin/nologin app
USER app

ENTRYPOINT ["dotnet", "BlazorCinemaMS.Server.dll"]
