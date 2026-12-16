using BlazorCinemaMS.Server.Helper.Utility;
using BlazorCinemaMS.Server.Repositories.SharedRepository;
using BlazorCinemaMS.Server.Services.EmailService;
using BlazorCinemaMS.Server.Services.NetworkService;
using BlazorCinemaMS.Shared.DTOs;
using BlazorCinemaMS.Shared.ViewModels;
using CinemaMS.Data;
using CinemaMS.Helper;
using CinemaMS.Helper.Schedule;
using CinemaMS.Interfaces;
using CinemaMS.Models;
using CinemaMS.Repositories;
using Mapster;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);

var databaseProvider = builder.Configuration["Database:Provider"] ?? "SqlServer";
var connectionString = builder.Configuration.GetConnectionString("Default");
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        "A database connection string is required. Configure ConnectionStrings:Default.");
}

var token = builder.Configuration["AppSettings:Token"];
if (string.IsNullOrWhiteSpace(token) || Encoding.UTF8.GetByteCount(token) < 32)
{
    throw new InvalidOperationException(
        "AppSettings:Token must be configured with a signing key of at least 32 bytes.");
}

// Add services to the container.



builder.Services.AddControllersWithViews();


builder.Services.AddRazorPages();




builder.Services.AddTransient<DataSeeder>();
builder.Services.AddTransient<IEmailService,EmailService>();
builder.Services.AddScoped<IMovieRepository, MovieRepository>();
builder.Services.AddScoped<IBranchRepository, BranchRepository>();
builder.Services.AddScoped<ISessionRepository, SessionRepository>();
builder.Services.AddScoped<IBookingRepository, BookingRepository>();
builder.Services.AddScoped<IMoviesService,MoviesService>();
builder.Services.AddScoped<IUtilityService, UtilityService>();

builder.Services.AddScoped<ISharedRepository, SharedRepository>();

// Timetable: the generator, and the startup catch-up + midnight run (Schedule:Enabled, default true).
builder.Services.AddScoped<ScheduleGenerator>();
if (builder.Configuration.GetValue("Schedule:Enabled", true))
    builder.Services.AddHostedService<ScheduleBackgroundService>();



if (string.Equals(databaseProvider, "Sqlite", StringComparison.OrdinalIgnoreCase))
{
    var databaseDirectory = Path.Combine(builder.Environment.ContentRootPath, "App_Data");
    Directory.CreateDirectory(databaseDirectory);
    var databasePath = Path.Combine(databaseDirectory, "cinema-management.db");

    builder.Services.AddDbContext<AppDbContext>(options => options.UseSqlite($"Data Source={databasePath}",
        o => o.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery)));
}
else if (string.Equals(databaseProvider, "SqlServer", StringComparison.OrdinalIgnoreCase))
{
    // Split queries: a query that Includes collections (e.g. Branch -> Venues -> Seats) runs as one
    // SELECT per level instead of one big JOIN, so each branch row (with its large ImageUrl) is read
    // once rather than repeated for every seat.
    builder.Services.AddDbContext<AppDbContext>(options => options.UseSqlServer(connectionString,
        o => o.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery)));
}
else
{
    throw new InvalidOperationException(
        $"Unsupported database provider '{databaseProvider}'. Use 'Sqlite' or 'SqlServer'.");
}

builder.Services.AddDefaultIdentity<AppUser>(options => options.SignIn.RequireConfirmedAccount = false)
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<AppDbContext>();






// --------------------------------------- Identity Framework related ----------------------------------------


//make sure this line of code is just below the "AddDbContext" one
//builder.Services.AddIdentity<AppUser, IdentityRole>()
//        .AddEntityFrameworkStores<AppDbContext>();




builder.Services.AddMemoryCache();

//This gives us cookie authentication
builder.Services.AddSession();



//builder.Services.AddControllers().AddJsonOptions(x =>
//                x.JsonSerializerOptions.ReferenceHandler = ReferenceHandler.IgnoreCycles);

builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie();




// --------------------------------------- End Of Identity Framework related ----------------------------------------


builder.Services.AddHttpClient<IMoviesService, MoviesService>(
    client =>
    client.BaseAddress = new Uri(builder.Configuration.GetSection("MoviesApiBaseAddress").Value)
    // client.BaseAddress = new Uri("https://api.themoviedb.org/3/")
    );

//builder.Services.AddAuthentication().AddJwtBearer();
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(token)),
            ValidateIssuer = false,
            ValidateAudience = false
        };
    });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("AdminOnly", p => p
        .AddAuthenticationSchemes(JwtBearerDefaults.AuthenticationScheme)
        .RequireRole(UserRoles.Admin));
    options.AddPolicy("SignedIn", p => p
        .AddAuthenticationSchemes(JwtBearerDefaults.AuthenticationScheme)
        .RequireAuthenticatedUser());
});


ConfigureMapster();




var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    if (string.Equals(databaseProvider, "Sqlite", StringComparison.OrdinalIgnoreCase))
    {
        dbContext.Database.EnsureCreated();
    }
    else
    {
        // SQL Server: create or update the schema from the EF migrations, so a fresh database works on first start.
        dbContext.Database.Migrate();
    }

    // An empty database (first deployment) gets the built-in movies, branches and venues.
    if (!dbContext.Movies.Any())
    {
        SeedData(app);
    }
}

using (var scope = app.Services.CreateScope())
{
    var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
    foreach (var roleName in new[] { UserRoles.Admin, UserRoles.User })
    {
        if (await roleManager.RoleExistsAsync(roleName))
        {
            continue;
        }

        var result = await roleManager.CreateAsync(new IdentityRole(roleName));
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                $"Could not create the '{roleName}' role: {string.Join(", ", result.Errors.Select(error => error.Description))}");
        }
    }
}

if (DemoAccounts.IsEnabled(app.Configuration))
{
    using var scope = app.Services.CreateScope();
    await DemoAccounts.EnsureAccountsAsync(scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>());
    app.Logger.LogInformation("Demo mode is on: quick user and admin logins are enabled.");
}

if (args.Length == 1 && string.Equals(args[0], "createadmin", StringComparison.OrdinalIgnoreCase))
{
    var username = Environment.GetEnvironmentVariable("CinemaAdmin__Username");
    var email = Environment.GetEnvironmentVariable("CinemaAdmin__Email");
    var password = Environment.GetEnvironmentVariable("CinemaAdmin__Password");
    if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(email) ||
        string.IsNullOrWhiteSpace(password))
    {
        throw new InvalidOperationException(
            "Set CinemaAdmin__Username, CinemaAdmin__Email, and CinemaAdmin__Password to create an admin account.");
    }

    using var scope = app.Services.CreateScope();
    var userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
    var existingUser = await userManager.FindByEmailAsync(email) ?? await userManager.FindByNameAsync(username);
    if (existingUser is not null)
    {
        // Don't create a duplicate or change the existing account; report what's there and exit.
        if (await userManager.IsInRoleAsync(existingUser, UserRoles.Admin))
        {
            Console.WriteLine(
                $"Admin account '{existingUser.UserName}' ({existingUser.Email}) already exists. No account was created.");
        }
        else
        {
            Console.WriteLine(
                $"An account '{existingUser.UserName}' ({existingUser.Email}) already exists but is not an admin. " +
                "No account was created. Use a different username and email for the admin.");
        }

        return;
    }

    var user = new AppUser
    {
        UserName = username,
        Email = email,
        EmailConfirmed = true,
        Address = string.Empty
    };

    var createResult = await userManager.CreateAsync(user, password);
    if (!createResult.Succeeded)
    {
        throw new InvalidOperationException(
            $"Could not create the admin account: {string.Join(", ", createResult.Errors.Select(error => error.Description))}");
    }

    var roleResult = await userManager.AddToRoleAsync(user, UserRoles.Admin);
    if (!roleResult.Succeeded)
    {
        await userManager.DeleteAsync(user);
        throw new InvalidOperationException(
            $"Could not assign the admin role: {string.Join(", ", roleResult.Errors.Select(error => error.Description))}");
    }

    Console.WriteLine($"Admin account '{username}' created successfully.");
    return;
}

if (args.Length == 1 && string.Equals(args[0], "generateschedule", StringComparison.OrdinalIgnoreCase))
{
    // Overrides the timetable from tomorrow for Schedule:Days days (default 14).
    // Sessions with bookings are kept; everything else is replaced.
    var days = app.Configuration.GetValue("Schedule:Days", ScheduleGenerator.DefaultDays);
    using var scope = app.Services.CreateScope();
    var generator = scope.ServiceProvider.GetRequiredService<ScheduleGenerator>();
    var result = await generator.RegenerateAsync(ScheduleGenerator.FirstDay, days);
    Console.WriteLine(
        $"Schedule regenerated for {days} days from {ScheduleGenerator.FirstDay:yyyy-MM-dd}: " +
        $"{result.Created} sessions created, {result.Removed} removed ({result.KeptBooked} booked sessions kept).");
    return;
}

if (args.Length == 1 && args[0].ToLower() == "seeddata")
{
   // await DataSeeder.SeedUsersAndRolesAsync(app);
    SeedData(app);
}


void SeedData(IHost app)
{
    var scopedFactory = app.Services.GetService<IServiceScopeFactory>();

    using (var scope = scopedFactory.CreateScope())
    {
        var service = scope.ServiceProvider.GetService<DataSeeder>();
        service.Seed();
    }
}

// Configure the HTTP request pipeline.

// Hosts (Azure Container Apps, Render, a reverse proxy...) end HTTPS before the container: trust their
// X-Forwarded-Proto/For headers so the app knows the original request was HTTPS. Must run first.
var forwardedHeaders = new ForwardedHeadersOptions
{
    ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
};
// The proxy's address isn't known in advance, so accept the headers from any proxy in front of the container.
forwardedHeaders.KnownNetworks.Clear();
forwardedHeaders.KnownProxies.Clear();
app.UseForwardedHeaders(forwardedHeaders);

if (app.Environment.IsDevelopment())
{
    app.UseWebAssemblyDebugging();
}
else
{
    app.UseExceptionHandler("/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();

app.UseBlazorFrameworkFiles();
app.UseStaticFiles();

app.UseRouting();


app.MapRazorPages();


//Make sure that this is above UseAuthorization
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapFallbackToFile("index.html");


//using (var scope = app.Services.CreateScope())
//{
//    var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();

//    var roles = new[] { "admin","user", "Manager", "Member" };

//    foreach (var role in roles)
//    {
//        if (!await roleManager.RoleExistsAsync(role))
//        {
//            await roleManager.CreateAsync(new IdentityRole(role));
//        }
//    }
//}

//using (var scope = app.Services.CreateScope())
//{
//    var userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();

//    string email = "miclemarian5@gmail.com";
//    string password = "Test1234!";

//    if (await userManager.FindByEmailAsync(email) == null)
//    {
//        var user = new AppUser();
//        user.UserName = "Mariancic";
//        user.Email = email;
//        user.Address = "New York";
//        user.PhoneNumber = "+3730123456";

//        user.NameOnCard = "Marik Micle";
//        user.CardNumber = "1234 5678 9123 4567";
//        user.ExpMonth = "01";
//        user.ExpYear = "23";
//        user.CVV = "123";


//        await userManager.CreateAsync(user, password);

//        await userManager.AddToRoleAsync(user, "admin");
//    }
//}

app.Run();


void ConfigureMapster()
{
	TypeAdapterConfig<BranchVM, Branch>
		.NewConfig()
		.Map(dest => dest.ImageUrl, src => src.Image);

	// Never send stored card details in mapped DTOs (e.g. bookings inside session data).
	TypeAdapterConfig<AppUser, AppUserDTO>
		.NewConfig()
		.Ignore(d => d.NameOnCard, d => d.CreditCardNumber, d => d.ExpMonth, d => d.ExpYear);

	TypeAdapterConfig<Customer, CustomerDTO>
		.NewConfig()
		.Ignore(d => d.NameOnCard, d => d.CardNumber, d => d.ExpMonth, d => d.ExpYear);
}
