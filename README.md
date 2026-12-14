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