# Cinema-Management-System

## Run locally

The app targets .NET 7. The development configuration uses SQLite, so SQL Server and LocalDB are not required. Install the .NET 7 SDK, then run these commands in PowerShell:

```powershell
cd "Cinema-Management-System"
dotnet run --project .\Server\BlazorCinemaMS.Server.csproj --launch-profile https
```

Open <https://localhost:7032>. If the HTTPS certificate is untrusted, run `dotnet dev-certs https --trust`.

The SQLite database is created at `Server/App_Data/cinema-management.db` on first launch. The app also creates its `admin` and `user` roles automatically; new registrations receive the `user` role. The development profile has a development-only JWT signing key in `Server/appsettings.Development.json`; do not use that key outside local development. The existing SQL Server migration files are for SQL Server; SQLite uses `EnsureCreated` for a fresh local development database. For SQL Server instead, set `Database:Provider` to `SqlServer`, configure `ConnectionStrings:Default`, and apply the EF migrations. The server requires a JWT signing key of at least 32 bytes in `AppSettings:Token`. Use environment variables or User Secrets rather than committing credentials. For example:

```powershell
dotnet user-secrets set "THEMOVIEDB_API_KEY" "<your TMDb API key>" --project .\Server\BlazorCinemaMS.Server.csproj
dotnet user-secrets set "EmailHost" "<your SMTP host>" --project .\Server\BlazorCinemaMS.Server.csproj
dotnet user-secrets set "EmailUsername" "<your SMTP username>" --project .\Server\BlazorCinemaMS.Server.csproj
dotnet user-secrets set "EmailPassword" "<your SMTP password>" --project .\Server\BlazorCinemaMS.Server.csproj
```

The TMDb key and SMTP settings are only needed for those integrations. To load sample movies, branches, and upcoming sessions into the SQLite database, run `dotnet run --project .\Server\BlazorCinemaMS.Server.csproj --launch-profile https -- seeddata`. The sample seed intentionally creates no bookings or customer payment details.

## Create an admin account

Accounts created through the Register page get the `user` role. To create an account with the `admin` role, use the `createadmin` command. It creates the account through ASP.NET Identity, assigns the `admin` role, and exits without starting the web server. It refuses to overwrite an existing account.

1. Stop the app if it is running. Otherwise the build cannot replace the locked server executable.

2. In PowerShell, from the `Cinema-Management-System` folder, set the three environment variables:

   ```powershell
   $env:CinemaAdmin__Username = "admin"
   $env:CinemaAdmin__Email    = "admin@example.com"
   $env:CinemaAdmin__Password = "<a strong password>"
   ```

   Each name has a double underscore. The password must have at least 6 characters, including an uppercase letter, a lowercase letter, a digit, and a symbol.

3. In the same terminal window, run:

   ```powershell
   dotnet run --project .\Server\BlazorCinemaMS.Server.csproj --launch-profile https -- createadmin
   ```

   On success it prints `Admin account '<username>' created successfully.`

4. Remove the password from the session:

   ```powershell
   Remove-Item Env:CinemaAdmin__Password
   ```

5. Start the app and log in with the admin's **email** and password.

Environment variables set with `$env:` only apply to the PowerShell window where you set them. If the command fails with "Set CinemaAdmin__Username, CinemaAdmin__Email, and CinemaAdmin__Password…", run `Get-ChildItem Env:CinemaAdmin*` in the same window to check that all three are set. In Command Prompt, use `set CinemaAdmin__Username=admin` instead; in Git Bash, use `export CinemaAdmin__Username=admin`.

## Demo mode

Demo mode lets visitors try the app without registering. When it is on, the login page shows two extra buttons:

- **Quick user login** signs in as the demo customer `demo-user` (`demo.user@cinema-demo.test`).
- **Quick admin login** signs in as the demo admin `demo-admin` (`demo.admin@cinema-demo.test`) and opens the admin pages.

The app creates both accounts on startup if they don't exist. Their passwords are random and never shown: the buttons don't use a password, and the server only signs visitors into these accounts while demo mode is on. Turning demo mode off hides the buttons and makes the demo accounts unusable. Your own admin account (see [Create an admin account](#create-an-admin-account)) is separate and is never used by the demo buttons.

To turn demo mode on locally, set `DEMO_MODE` to `true` in the same PowerShell window before starting the app:

```powershell
$env:DEMO_MODE = "true"
dotnet run --project .\Server\BlazorCinemaMS.Server.csproj --launch-profile https
```

To keep it on for every local run, store it as a User Secret instead:

```powershell
dotnet user-secrets set "DEMO_MODE" "true" --project .\Server\BlazorCinemaMS.Server.csproj
```

In production, set the environment variable `DEMO_MODE=true` in your host's settings. On startup the log shows `Demo mode is on: quick user and admin logins are enabled.`

**Warning:** in demo mode, anyone who opens the site can sign in as an admin and add, change, or delete movies, branches, and sessions. Only turn it on for a deployment with demo data.
## Automatic timetable

The server builds the timetable (sessions) for every venue for the **14 days starting tomorrow**.

**Rules** (used by the generator and checked by the server whenever an admin adds or edits a session):

1. Start time between 11:00 and 22:30.
2. Sessions in the same venue can't overlap.
3. At least 20 minutes between sessions in the same venue.

The generator starts each day at 11:00, follows each movie with the 20-minute gap (rounded up to the next quarter hour), and rotates movies between venues and days. Generated sessions get the standard prices: Economy 4, Standard 7, Premium 10.

**When it runs:**

| When | What happens |
|---|---|
| Every day at 00:00 (server time) | Generates the new 14th day for all venues. |
| App startup | Catch-up: fills any day in the 14-day window where a venue has no sessions (for example after the app was asleep at midnight). Days that already have sessions are left alone. |
| An admin adds a venue to a branch | That venue gets its 14 days straight away. |
| Command line (below) | Overrides the whole 14-day window. |

**Regenerate from the command line.** Stop the app, then run from the `Cinema-Management-System` folder:

```powershell
dotnet run --project .\Server\BlazorCinemaMS.Server.csproj --launch-profile https -- generateschedule
```

It replaces every session in the window that has **no bookings**, keeps sessions that have bookings and schedules around them, prints a summary, and exits. Sessions outside the window are not touched.

**Admins** can still add, edit (the **Edit** button on the Sessions page) and delete any session. Adding and editing are checked against the rules above. A session with bookings can't be moved to another venue, because its booked seats belong to that venue.

**Settings** (environment variables, or User Secrets with `:` instead of `__`):

| Setting | Default | Meaning |
|---|---|---|
| `Schedule__Enabled` | `true` | `false` turns off the startup catch-up and the midnight run. |
| `Schedule__Days` | `14` | How many days, starting tomorrow, to keep scheduled. |
