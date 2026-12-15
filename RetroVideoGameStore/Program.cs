
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using RetroVideoGameStore.Data;
using System.Security.Claims;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string not found.");

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionString));

builder.Services.AddDatabaseDeveloperPageExceptionFilter();

// Configure Identity and roles
builder.Services.AddDefaultIdentity<IdentityUser>(options =>
    options.SignIn.RequireConfirmedAccount = false)
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<ApplicationDbContext>();

// Enable sessions
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession();

builder.Services.AddControllersWithViews();

// Google Authentication
var clientId = builder.Configuration["Authentication:Google:ClientId"];
var clientSecret = builder.Configuration["Authentication:Google:ClientSecret"];

if (!string.IsNullOrEmpty(clientId) &&
    !string.IsNullOrEmpty(clientSecret))
{
    builder.Services.AddAuthentication()
        .AddGoogle(options =>
        {
            options.ClientId = clientId;
            options.ClientSecret = clientSecret;
        });
}

var app = builder.Build();

// Create Administrator and Customer roles

// Create Administrator and Customer roles
using (var scope = app.Services.CreateScope())
{
    var roleManager = scope.ServiceProvider
        .GetRequiredService<RoleManager<IdentityRole>>();

    var userManager = scope.ServiceProvider
        .GetRequiredService<UserManager<IdentityUser>>();

    if (!await roleManager.RoleExistsAsync("Administrator"))
    {
        await roleManager.CreateAsync(
            new IdentityRole("Administrator"));
    }

    if (!await roleManager.RoleExistsAsync("Customer"))
    {
        await roleManager.CreateAsync(
            new IdentityRole("Customer"));
    }

    // Configure administrator for local development
    if (app.Environment.IsDevelopment())
    {
        var adminEmail = app.Configuration["Admin:Email"];

        if (!string.IsNullOrEmpty(adminEmail))
        {
            var admin = await userManager.FindByEmailAsync(adminEmail);

            if (admin != null)
            {
                if (!await userManager.IsInRoleAsync(
                    admin, "Administrator"))
                {
                    await userManager.AddToRoleAsync(
                        admin, "Administrator");
                }

                if (await userManager.IsInRoleAsync(
                    admin, "Customer"))
                {
                    await userManager.RemoveFromRoleAsync(
                        admin, "Customer");
                }
            }
        }
    }
}




// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseMigrationsEndPoint();
}
else
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

// Session support
app.UseSession();

app.UseAuthentication();

// Assign Customer role to new signed-in users
app.Use(async (context, next) =>
{
    if (context.User.Identity?.IsAuthenticated == true &&
        !context.User.IsInRole("Administrator") &&
        !context.User.IsInRole("Customer"))
    {
        var userManager = context.RequestServices
            .GetRequiredService<UserManager<IdentityUser>>();

        var user = await userManager.GetUserAsync(context.User);

        if (user != null &&
            context.User.Identity is ClaimsIdentity identity)
        {
            var role = await userManager.IsInRoleAsync(user, "Administrator")
                ? "Administrator" : "Customer";

            if (await userManager.IsInRoleAsync(user, role) ||
                (await userManager.AddToRoleAsync(user, role)).Succeeded)
            {
                identity.AddClaim(new Claim(identity.RoleClaimType, role));
            }
        }
    }

    await next();
});

app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.MapRazorPages()
    .WithStaticAssets();

app.Run();
