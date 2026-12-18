# Deploying Cinemax

Cinemax ships as **one Docker container**. The ASP.NET Core server inside it provides the API and also delivers the Blazor WebAssembly client, so there is only one thing to deploy. In production it uses **SQL Server**, for example Azure SQL Database.

On its first start against an empty database the app sets itself up:
- creates the tables from the EF Core migrations (later starts apply only new migrations);
- loads the built-in movies, branches, venues and seats;
- creates the `admin` and `user` roles, and the demo accounts if demo mode is on;
- builds a 14-day timetable for every venue.

No SQL scripts or manual database steps are needed.

This guide uses **Azure Container Apps** with **Azure SQL Database**, which is how the live demo runs. 

## What you need

- An Azure subscription and the [Azure CLI](https://learn.microsoft.com/cli/azure/install-azure-cli).
- A **TMDB API key** (<https://www.themoviedb.org/settings/api>), used when admins search for movies to add.
- Optional: an SMTP account for booking confirmation emails, e.g. Gmail with an [app password](https://myaccount.google.com/apppasswords).



## Settings

The container is configured with environment variables. Store passwords and keys as **secrets** in your host, never in `appsettings.json` or in git.

| Variable | Required | What it is |
|---|---|---|
| `ConnectionStrings__Default` | **yes** | SQL Server connection string ([step 2](#2-create-the-database)). The app won't start without it. |
| `AppSettings__Token` | **yes** | Secret key for signing login tokens, **at least 32 characters**. The app won't start without it. Generate a new one (below); never reuse the key in `appsettings.Development.json`. |
| `THEMOVIEDB_API_KEY` | for adding movies | TMDB API key. Without it the site runs, but admins can't search for and add movies. |
| `DEMO_MODE` | no | `true` shows the Quick Login buttons for the shared demo customer and demo admin. See the warning in [Demo mode](#demo-mode). |
| `EmailHost`, `EmailUsername`, `EmailPassword` | no | SMTP server (port 587, STARTTLS) for confirmation emails. If any is missing, emails are skipped. |
| `Schedule__Enabled` | no | `false` turns off the automatic timetable (default `true`). |
| `Schedule__Days` | no | How many days ahead, from tomorrow, the timetable covers (default `14`). |

The double underscore stands for a nested setting: `ConnectionStrings__Default` is `ConnectionStrings:Default` in `appsettings.json`.

The image already sets `Database__Provider=SqlServer`, `ASPNETCORE_ENVIRONMENT=Production` and port **8080**.

Generate a token key with a secure random generator:

```powershell
$bytes = New-Object byte[] 48
[Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
[Convert]::ToBase64String($bytes)
```
```bash
openssl rand -base64 48
```

## 1. Prepare the Azure CLI

Sign in, and add the Container Apps commands:

```powershell
az login
az extension add --name containerapp --upgrade
```

On a new subscription, register the services the app uses (only needed once):

```powershell
az provider register --namespace Microsoft.App
az provider register --namespace Microsoft.OperationalInsights
az provider register --namespace Microsoft.ContainerRegistry
az provider register --namespace Microsoft.Sql
```

## 2. Create the database

Create a SQL server and a database. Choose a region close to where the app will run; the live demo uses UK South.

```powershell
az group create --name cinema-db-rg --location uksouth

az sql server create --name <server> --resource-group cinema-db-rg --location uksouth `
  --admin-user <sql-admin-user> --admin-password "<strong-password>"

az sql db create --resource-group cinema-db-rg --server <server> --name <database> `
  --edition Basic --service-objective Basic --max-size 2GB
```

`<server>` must be unique across Azure and lower case. The **Basic** tier costs about €4–5 a month and is always on.

**Free alternative:** the serverless free offer costs nothing within its monthly allowance. It pauses after about an hour without use, and the next visitor then waits up to a minute while it resumes:

```powershell
az sql db create --resource-group cinema-db-rg --server <server> --name <database> `
  --edition GeneralPurpose --compute-model Serverless --family Gen5 --capacity 2 `
  --use-free-limit --free-limit-exhaustion-behavior AutoPause
```

**Open the firewall** so the app can connect. Container Apps has no fixed outgoing IP address, so allow services running in Azure (the `0.0.0.0` rule):

```powershell
az sql server update --resource-group cinema-db-rg --name <server> --enable-public-network true

az sql server firewall-rule create --resource-group cinema-db-rg --server <server> `
  --name AllowAllWindowsAzureIps --start-ip-address 0.0.0.0 --end-ip-address 0.0.0.0
```

If the app runs outside Azure, add a rule for your host's outgoing IP address instead.

**Build the connection string.** Get the template, then fill in the user and password:

```powershell
az sql db show-connection-string --server <server> --name <database> --client ado.net
```

The result looks like this, on one line:

```
Server=tcp:<server>.database.windows.net,1433;Initial Catalog=<database>;Persist Security Info=False;User ID=<sql-admin-user>;Password=<strong-password>;MultipleActiveResultSets=False;Encrypt=True;TrustServerCertificate=False;Connection Timeout=30;
```

The database can stay empty; the app creates the tables itself.

## 3. Deploy to Azure Container Apps

From the `Cinema-Management-System` folder (the one with the `Dockerfile`):

```powershell
az containerapp up --name cinema-ms --resource-group cinema-rg --location uksouth `
  --source . --ingress external --target-port 8080 --env-vars DEMO_MODE=true
```

This uploads the folder, builds the Dockerfile in an Azure Container Registry, and creates the container app with a public HTTPS address. Leave out `--env-vars DEMO_MODE=true` if you don't want demo mode.

The first revision can't start yet, because it has no connection string or token key. Add them as secrets and point the settings at them:

```powershell
az containerapp secret set --name cinema-ms --resource-group cinema-rg `
  --secrets db="<connection-string>" token="<generated-key>" tmdb="<tmdb-api-key>"

az containerapp update --name cinema-ms --resource-group cinema-rg `
  --set-env-vars ConnectionStrings__Default=secretref:db AppSettings__Token=secretref:token THEMOVIEDB_API_KEY=secretref:tmdb
```

Typing secrets into a command keeps them out of files but leaves them in your shell history. Clear it afterwards on a shared PC.

The update starts a new revision. Its first start sets up the database, which takes up to a minute.

### Confirmation emails (optional)

```powershell
az containerapp secret set --name cinema-ms --resource-group cinema-rg `
  --secrets email-password="<smtp-or-app-password>"

az containerapp update --name cinema-ms --resource-group cinema-rg `
  --set-env-vars EmailHost=smtp.gmail.com EmailUsername=<smtp-username> EmailPassword=secretref:email-password
```

Emails are never sent to the demo accounts' `.test` addresses. To test, book as a guest with a real email address.

### Keep it fast (optional)

By default the app scales to zero when idle, and the first visit after that waits while it starts. To keep one copy always running (billed continuously):

```powershell
az containerapp update --name cinema-ms --resource-group cinema-rg --min-replicas 1 --max-replicas 1
```

Use `--min-replicas 0` to go back. Keep `--max-replicas 1`: the midnight timetable job should run in only one copy.

## 4. Check that it works

Find the address, and check the newest revision is **Running** and **Healthy**:

```powershell
az containerapp show --name cinema-ms --resource-group cinema-rg --query properties.configuration.ingress.fqdn -o tsv

az containerapp revision list --name cinema-ms --resource-group cinema-rg `
  --query "[?properties.active].{name:name, health:properties.healthState, state:properties.runningState}" -o table
```

The log should show `Now listening on`, `Schedule (startup): created N sessions` and, with demo mode, `Demo mode is on`:

```powershell
az containerapp logs show --name cinema-ms --resource-group cinema-rg --tail 80
```

Then open the site: the landing page should show the movies, and the branches should have sessions.

## 5. Create your own admin account

The demo admin can't delete branches, and it stops working when demo mode is off, so create a real admin once. The simplest way is from your PC, against the production database:

1. Allow your PC through the database firewall:

   ```powershell
   $myIp = Invoke-RestMethod https://api.ipify.org
   az sql server firewall-rule create --resource-group cinema-db-rg --server <server> `
     --name MyPC --start-ip-address $myIp --end-ip-address $myIp
   ```

2. In PowerShell, from the `Cinema-Management-System` folder:

   ```powershell
   $env:Database__Provider = "SqlServer"
   $env:ConnectionStrings__Default = "<connection-string>"
   $env:AppSettings__Token = "<generated-key>"
   $env:CinemaAdmin__Username = "<admin-username>"
   $env:CinemaAdmin__Email = "<admin-email>"
   $env:CinemaAdmin__Password = "<password>"
   dotnet run --project .\Server\BlazorCinemaMS.Server.csproj --no-launch-profile -- createadmin
   ```

   `--no-launch-profile` matters: the local launch profiles switch on development settings and demo mode, which would add the demo accounts to the production database.

   The password needs at least 6 characters, including an uppercase letter, a lowercase letter, a digit and a symbol. On success it prints `Admin account '<username>' created successfully.` It never changes an existing account.

3. Close the PowerShell window, so the variables are gone, and remove the firewall rule:

   ```powershell
   az sql server firewall-rule delete --resource-group cinema-db-rg --server <server> --name MyPC
   ```

Sign in on the site with the admin's **email** and password.

With Docker you can do the same by running the image with the `createadmin` argument and the same variables (`docker run --rm -e ... cinema-ms createadmin`).

## Redeploying

After code changes, run the same command again from the `Cinema-Management-System` folder:

```powershell
az containerapp up --name cinema-ms --resource-group cinema-rg --location uksouth `
  --source . --ingress external --target-port 8080
```

- It takes about **6–8 minutes**, most of it building the image in Azure.
- It uploads the **working folder as it is**, including uncommitted changes, so deploy from a clean state.
- Existing settings and secrets are kept. Don't repeat `--env-vars` unless you want to change them.
- Each deploy creates a new revision; check it with the revision list command in [step 4](#4-check-that-it-works).

Changing settings or secrets with `az containerapp update` also creates a new revision. To restart without changing anything, add `--revision-suffix <new-name>` to an update.

## Deploying elsewhere with Docker

Build and try the image locally:

```bash
docker build -t cinema-ms .
docker run -p 8080:8080 \
  -e ConnectionStrings__Default="<connection-string>" \
  -e AppSettings__Token="<generated-key>" \
  -e THEMOVIEDB_API_KEY="<tmdb-api-key>" \
  -e DEMO_MODE=true \
  cinema-ms
```

Then open <http://localhost:8080>.

For a host such as Render, Fly.io or a VPS behind nginx or Caddy:
- point the host at this repository's `Dockerfile`;
- set the same environment variables, with passwords and keys as secrets;
- expose port 8080.

The host provides HTTPS. The app trusts the host's `X-Forwarded-Proto` header, so HTTPS redirects and HSTS work behind the proxy. Run a single instance, so the midnight timetable job doesn't run twice.

## Demo mode

With `DEMO_MODE=true` the login page offers **Quick user login** and **Quick admin login**. The demo accounts have random passwords that are never shown, and they can only be used while demo mode is on.

**Warning:** in demo mode anyone can sign in as an admin and add, change or delete movies, branches and sessions. Only use it for a deployment with demo data.

To turn it off on Azure:

```powershell
az containerapp update --name cinema-ms --resource-group cinema-rg --set-env-vars DEMO_MODE=false
```

