# Cinemax - Cinema Management System

Cinemax is a full-stack web app for running a chain of cinemas. One site serves two audiences: **moviegoers**, who find a film, pick their seats and book tickets, and **cinema staff**, who keep the movies, branches, screens and timetable up to date.

**Live demo:** <https://cinema-ms.ashybay-cbe5e038.uksouth.azurecontainerapps.io>. Use the **Quick Login** buttons on the login page to try it as a customer or as an admin, without registering.

### The moviegoer's journey

1. **Find a film.** The landing page shows what's currently showing in a rotating carousel. Visitors can also open a branch to see every movie playing there, with the session times for each day.
2. **Pick a session and seats.** Each session opens an interactive seat map of the screen, laid out in rows and columns like the real venue. Seats come in three classes (Economy, Standard and Premium), each with its own price for that session. Seats already taken are shown as booked, and the running total updates as seats are selected.
3. **Check out.** Visitors can book as a guest or sign in first so their details are filled in. The card details are part of the demo flow: no payment is taken, and only the masked card number and expiry date are stored.
4. **Get confirmation.** A confirmation page summarises the booking, and an email is sent with the movie, branch and screen, date and time, seats and amount paid.
5. **Come back to it.** Signed-in customers have a **My bookings** page with each booking's seat map, their seats highlighted, and the price paid for each seat.

### Running the cinemas

Admins get a separate set of pages to manage the whole chain:

- **Movies:** search The Movie Database (TMDB) and add a film with its poster, synopsis and other details in one step, or remove it.
- **Branches and screens:** create a branch with its picture and location, then add screens (venues) with their own seat layout and seat classes.
- **Timetable:** the app plans 14 days of sessions for every screen automatically and adds a new day each midnight. Admins can still search, add, edit and delete sessions. Every change is checked against the scheduling rules: opening hours, no overlaps, and cleaning time between screenings.

### How it is built

Cinemax is a **Blazor WebAssembly** app, delivered by an **ASP.NET Core** server which also provides the API, with both the client and the server written in C#:

- **Client:** the user interface runs in the browser as WebAssembly, so pages respond without full page reloads.
- **Server:** an **ASP.NET Core** API serves the client, handles sign-in with **ASP.NET Core Identity** and JWT tokens, and stores data with **Entity Framework Core**.
- **Shared:** one set of data classes (DTOs) used by both client and server, so the two always agree on the shape of the data.

It runs against **SQL Server** in production and a **SQLite** file for local development, so you can clone it and run it without installing a database. In production it ships as a single **Docker** container; the live demo runs on **Azure Container Apps** with **Azure SQL Database**.

## Features

**For visitors**
- Landing page with a carousel of current movies, branch selection dropdown, list of top movies shown at the selected branch and a 'Quick Book' option   
- Movies and sessions per branch, with each session's start and end time.
- Seat selection on a venue seat map with three seat classes (Economy, Standard, Premium), each with its own price.
- Checkout as a guest or as a signed-in user. Only the masked card number (last 4 digits) and expiry are stored; no payment is taken and no CVV is kept.
- Booking confirmation page and a confirmation email with the movie, venue, date, time, seats and amount paid.
- **My bookings** page: every booking with its venue seat map, your seats highlighted and the price paid per seat.

**For admins**
- Movies: add movies to the cinema's database by searching TMDB (The Movie Database), or remove them.
- Branches and venues: create a branch with its picture and location, then add venues with their seat layout.
- Sessions: search by branch, venue, movie, date and time; add, edit and delete sessions. New and edited sessions are checked against the timetable rules (see [Automatic timetable](#automatic-timetable)).
- An automatic 14-day timetable for every venue.

**For demos**
- [Demo mode](#demo-mode) adds Quick Login buttons for a demo customer and a demo admin, so visitors can try the app without registering.

## Tech stack

| Part | Technology |
|---|---|
| Client | Blazor WebAssembly, Bootstrap 5, Font Awesome, Blazored.LocalStorage |
| Server | ASP.NET Core Web API, ASP.NET Core Identity with JWT authentication, Mapster |
| Data | Entity Framework Core 7: SQL Server in production, SQLite for local development |
| Email | MailKit (SMTP, port 587 with STARTTLS) |
| Movie data | TMDB API |
| Hosting | One Docker container, on Azure Container Apps with Azure SQL Database |

## Project structure

```
Cinema-Management-System/
├── Client/   Blazor WebAssembly app: pages (User/, Admin/), shared components, services
├── Server/   API controllers, EF Core DbContext and migrations, repositories,
│             email service, timetable generator, demo accounts
├── Shared/   DTOs, view models and enums used by both Client and Server
├── Dockerfile
└── DEPLOYMENT.md
```

## Run locally

You need the **.NET 7 SDK**. Local development uses a SQLite file, so you don't need SQL Server.

```powershell
cd "Cinema-Management-System"
dotnet run --project .\Server\BlazorCinemaMS.Server.csproj --launch-profile https
```

Open <https://localhost:7032>. If the browser doesn't trust the HTTPS certificate, run `dotnet dev-certs https --trust` once.

On the first start the app does the following by itself:
- creates the SQLite database at `Server/App_Data/cinema-management.db`;
- adds the built-in movies, branches, venues and seats;
- creates the `admin` and `user` roles (new registrations get `user`);
- builds the timetable for the next 14 days.

The local launch profiles turn on [demo mode](#demo-mode), so you can sign in straight away with the Quick Login buttons.

### Optional settings

The TMDB key is needed for the admin movie search. The email settings are needed for confirmation emails; without them emails are skipped. These are stored as User Secrets so they never end up in the repository:

```powershell
dotnet user-secrets set "THEMOVIEDB_API_KEY" "<TMDB API key>" --project .\Server\BlazorCinemaMS.Server.csproj
dotnet user-secrets set "EmailHost" "<SMTP host>" --project .\Server\BlazorCinemaMS.Server.csproj
dotnet user-secrets set "EmailUsername" "<SMTP username>" --project .\Server\BlazorCinemaMS.Server.csproj
dotnet user-secrets set "EmailPassword" "<SMTP password>" --project .\Server\BlazorCinemaMS.Server.csproj
```

For Gmail `smtp.gmail.com` and an [app password](https://myaccount.google.com/apppasswords) were used. Emails are never sent to the demo accounts' `.test` addresses.

`Server/appsettings.Development.json` contains a JWT signing key for local development only

### Using SQL Server locally

Set `Database:Provider` to `SqlServer` and `ConnectionStrings:Default` to your connection string, for example as User Secrets. With SQL Server the app applies the EF Core migrations on start-up, so an empty database works without extra steps.

## Create an admin account

Accounts created on the Register page get the `user` role. To create an account with the `admin` role, use the `createadmin` command. It creates the account through ASP.NET Identity, gives it the `admin` role and exits without starting the web server. It never changes an existing account.

1. Stop the app if it is running; otherwise the build can't replace the locked server executable.

2. In PowerShell, from the `Cinema-Management-System` folder, set the three environment variables (each name has a double underscore):

   ```powershell
   $env:CinemaAdmin__Username = "admin"
   $env:CinemaAdmin__Email    = "admin@example.com"
   $env:CinemaAdmin__Password = "<a strong password>"
   ```

   The password needs at least 6 characters, including an uppercase letter, a lowercase letter, a digit and a symbol.

3. In the same window, run:

   ```powershell
   dotnet run --project .\Server\BlazorCinemaMS.Server.csproj --launch-profile https -- createadmin
   ```

   On success it prints `Admin account '<username>' created successfully.`

4. Remove the password from the session: `Remove-Item Env:CinemaAdmin__Password`

5. Start the app and sign in with the admin's **email** and password.



To create an admin in the production database, follow [step 5 of DEPLOYMENT.md](DEPLOYMENT.md#5-create-your-own-admin-account): it runs the same command without the local launch profile, so demo mode and the development settings stay off.

## Demo mode

Demo mode lets visitors try the app without registering. When it is on, the login page shows two extra buttons:

- **Quick user login** signs in as the demo customer `demo-user` (`demo.user@cinema-demo.test`).
- **Quick admin login** signs in as the demo admin `demo-admin` (`demo.admin@cinema-demo.test`) and opens the admin pages.

The app creates both accounts on start-up if they don't exist. Their passwords are random and never shown and the server only signs visitors into these accounts while demo mode is on. Turning demo mode off hides the buttons and makes the demo accounts unusable. The demo admin can't delete branches.

Demo mode is controlled by the `DEMO_MODE` setting:
- **Locally** it is already on in the `http` and `https` launch profiles (`Server/Properties/launchSettings.json`). Set it to `"false"` there to turn it off.
- **In production** set the environment variable `DEMO_MODE=true` in your host's settings. On start-up the log shows `Demo mode is on: quick user and admin logins are enabled.`


## Automatic timetable

The server builds the timetable (sessions) for every venue for the **14 days starting tomorrow**.

**Rules** (used by the generator, and checked by the server whenever an admin adds or edits a session):

1. Start time between 11:00 and 22:30.
2. Sessions in the same venue can't overlap.
3. At least 20 minutes between sessions in the same venue.

The generator starts each day at 11:00, follows each movie with the 20-minute gap (rounded up to the next quarter hour), and rotates movies between venues and days. Generated sessions get the standard prices: Economy 4, Standard 7, Premium 10.

**When it runs:**

| When | What happens |
|---|---|
| Every day at 00:00 (server time) | Generates the new 14th day for all venues. |
| App start-up | Catch-up: fills any day in the 14-day window where a venue has no sessions (for example after the app was asleep at midnight). Days that already have sessions are left alone. |
| An admin adds a venue to a branch | That venue gets its 14 days straight away. |
| Command line (below) | Rebuilds the whole 14-day window. |

Because of the start-up catch-up, sessions deleted directly in the database come back on the next start unless the timetable is turned off.

**Regenerate from the command line.** Stop the app, then run from the `Cinema-Management-System` folder:

```powershell
dotnet run --project .\Server\BlazorCinemaMS.Server.csproj --launch-profile https -- generateschedule
```

It replaces every session in the next 14 days (from tomorrow) that has no bookings, keeps sessions that have bookings and schedules around them, prints a summary and exits. Sessions outside those days are not touched.

**Admins** can still add, edit and delete any session

**Settings** (environment variables, or User Secrets with `:` instead of `__`):

| Setting | Default | Meaning |
|---|---|---|
| `Schedule__Enabled` | `true` | `false` turns off the start-up catch-up and the midnight run. |
| `Schedule__Days` | `14` | How many days, starting tomorrow, to keep scheduled. |

## Deployment

The app ships as **one Docker container** that listens on port 8080; the host in front of it provides HTTPS. In production it uses SQL Server, for example Azure SQL Database. On its first start it creates the tables, loads the built-in data and builds the timetable, so no manual database steps are needed.

Required environment variables:

| Variable | What it is |
|---|---|
| `ConnectionStrings__Default` | SQL Server connection string. |
| `AppSettings__Token` | Secret key for signing login tokens, at least 32 characters. |
| `THEMOVIEDB_API_KEY` | TMDB API key. |

Optional: `DEMO_MODE`, `EmailHost` / `EmailUsername` / `EmailPassword`, `Schedule__Enabled`, `Schedule__Days`. Store passwords and keys as secrets in your host, never in `appsettings.json`.

On Azure Container Apps, one command builds the Dockerfile in Azure and deploys it:

```powershell
cd "Cinema-Management-System"
az containerapp up --name cinema-ms --resource-group cinema-rg --location uksouth --source . --ingress external --target-port 8080
```

It uploads the whole working folder, including uncommitted changes, and takes about 6–8 minutes. Full instructions, including Azure SQL setup, firewall rules and secrets, are in [DEPLOYMENT.md](DEPLOYMENT.md).

## Good to know

- **No real payments.** The checkout only collects card details and stores just the masked number and expiry. No payments are processed