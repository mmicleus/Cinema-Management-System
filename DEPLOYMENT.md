# Deploying the Cinema Management System

The app ships as **one Docker container**: the ASP.NET Core server also serves the Blazor WebAssembly client. In production it uses **SQL Server** (for example Azure SQL). On first start it creates the schema, loads the built-in movies, branches and venues, and builds a 14-day timetable. No manual database steps are needed.

## What you need

- A SQL Server database. **Azure SQL Database** works well, and its free offer is enough for a demo.
- A place that runs containers and gives you HTTPS, such as Azure Container Apps, Render, Fly.io, or a VPS behind nginx/Caddy.
- A TMDB API key (https://www.themoviedb.org/settings/api) for the movie search and details pages.
- Docker, only if you build the image yourself. Azure Container Apps can build it from the Dockerfile for you (see below).

## Environment variables

| Variable | Required | What it is |
|---|---|---|
| `ConnectionStrings__Default` | **yes** | SQL Server connection string (see below). |
| `AppSettings__Token` | **yes** | Secret key for signing login tokens, **at least 32 characters**. Generate a new one; never reuse the key in `appsettings.Development.json`. |
| `THEMOVIEDB_API_KEY` | **yes** | TMDB API key. |
| `DEMO_MODE` | no | `true` shows the Quick Login buttons (shared demo user and demo admin). Use `true` for a public demo. |
| `EmailHost`, `EmailUsername`, `EmailPassword` | no | SMTP server (port 587, STARTTLS) for booking confirmation emails. If any is missing, emails are skipped. |
| `Schedule__Days` | no | How many days ahead the timetable is generated (default 14). |
| `Schedule__Enabled` | no | `false` turns off automatic timetable generation (default `true`). |

The image already sets `Database__Provider=SqlServer`, `ASPNETCORE_ENVIRONMENT=Production`, and port **8080**.

Generate a token key with either of these:

```powershell
[Convert]::ToBase64String((1..48 | ForEach-Object { Get-Random -Maximum 256 }) -as [byte[]])
```
```bash
openssl rand -base64 48
```

Azure SQL connection string:

```
Server=tcp:<server>.database.windows.net,1433;Initial Catalog=<database>;User ID=<user>;Password=<password>;Encrypt=True;TrustServerCertificate=False;Connection Timeout=60;
```

`Connection Timeout=60` gives a paused free-tier database time to wake up when the app starts.

## 1. Create the database (Azure SQL)

1. In the Azure portal, create an **Azure SQL Database**. Choose the free offer if it's available, with "auto-pause" enabled.
2. Under the server's **Networking** settings, turn on **"Allow Azure services and resources to access this server"**. If the app runs outside Azure, add your host's outbound IP to the firewall instead.
3. Copy the connection string (ADO.NET) and fill in the password.

The database can be empty. The app creates the tables itself on first start.

## 2a. Deploy to Azure Container Apps (no local Docker needed)

With the Azure CLI (`az login` first), run from the `Cinema-Management-System` folder:

```bash
az containerapp up \
  --name cinema-ms \
  --resource-group cinema-rg \
  --location westeurope \
  --source . \
  --ingress external \
  --target-port 8080 \
  --env-vars DEMO_MODE=true
```

This builds the Dockerfile in Azure and gives you an HTTPS URL. Then store the secrets and point the app at them:

```bash
az containerapp secret set --name cinema-ms --resource-group cinema-rg --secrets \
  db="<connection string>" token="<generated key>" tmdb="<TMDB key>"

az containerapp update --name cinema-ms --resource-group cinema-rg --set-env-vars \
  ConnectionStrings__Default=secretref:db AppSettings__Token=secretref:token THEMOVIEDB_API_KEY=secretref:tmdb
```

To redeploy after code changes, run the same `az containerapp up` command again.

## 2b. Deploy anywhere else with Docker

Build and try it locally:

```bash
docker build -t cinema-ms .
docker run -p 8080:8080 \
  -e ConnectionStrings__Default="<connection string>" \
  -e AppSettings__Token="<generated key>" \
  -e THEMOVIEDB_API_KEY="<TMDB key>" \
  -e DEMO_MODE=true \
  cinema-ms
```

Then open http://localhost:8080. For a host such as Render or Fly.io, point it at this repo's `Dockerfile`, set the same environment variables as secrets, and expose port 8080. The host provides HTTPS. The app trusts the host's `X-Forwarded-Proto` header, so redirects and HSTS behave correctly.

## After the first start

- The log shows `Demo mode is on` (if `DEMO_MODE=true`) and `Schedule (startup): created N sessions`.
- To add a real admin account (the demo admin can't delete branches), run the container once with the `createadmin` argument:

  ```bash
  docker run --rm -e ConnectionStrings__Default="..." -e AppSettings__Token="..." \
    -e CinemaAdmin__Username=admin -e CinemaAdmin__Email=you@example.com -e CinemaAdmin__Password="<9+ chars>" \
    cinema-ms createadmin
  ```

  Sign in with the **email** and password.

## Good to know

- **.NET 7 is out of support.** The container brings its own .NET 7 runtime, so this doesn't stop it from running, but it no longer gets security updates. Upgrading the projects to .NET 8 (LTS) is the long-term fix.
- **Card details:** no payment is taken. Only the masked card number (last 4 digits) and expiry are stored, never a full number or CVV.
- **Old Azure setup:** `.github/workflows/session_search_cinemams2.yml` and `Server/Properties/PublishProfiles/CinemaProject2 - Zip Deploy.pubxml` are from an earlier 2023 Azure App Service deployment and aren't used by the container. The workflow still runs on pushes to the `session_search` branch.
