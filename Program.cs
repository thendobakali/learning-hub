using Lms.Data;
using Lms.Infrastructure;
using Lms.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// DemoMode (appsettings.Development.json) = no login, "Viewing as" switcher and dummy data.
// It is refused outside Development so it can never reach a real server by accident.
var demo = builder.Configuration.GetValue<bool>("DemoMode");
if (demo && !builder.Environment.IsDevelopment())
    throw new InvalidOperationException("DemoMode is only allowed in the Development environment.");

builder.Services.AddDbContext<AppDbContext>(o => o.UseSqlServer(builder.Configuration.GetConnectionString("Default"),
    sql => { if (!demo) sql.EnableRetryOnFailure(); }));   // Azure SQL can drop connections briefly

builder.Services.AddIdentityCore<ApplicationUser>(o =>
    {
        o.User.RequireUniqueEmail = true;
        o.Password.RequiredLength = 10;
        o.Lockout.MaxFailedAccessAttempts = 5;
        o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
        o.Lockout.AllowedForNewUsers = true;
    })
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<AppDbContext>()
    .AddClaimsPrincipalFactory<LmsClaimsFactory>()
    .AddSignInManager()
    .AddDefaultTokenProviders();

var auth = builder.Services.AddAuthentication(demo ? DemoAuthHandler.SchemeName : IdentityConstants.ApplicationScheme);
auth.AddIdentityCookies();
if (demo) auth.AddScheme<AuthenticationSchemeOptions, DemoAuthHandler>(DemoAuthHandler.SchemeName, null);
builder.Services.ConfigureApplicationCookie(o =>
{
    o.LoginPath = "/Account/Login";
    o.AccessDeniedPath = "/Account/Denied";
    o.Cookie.Name = "lms.auth";
    o.Cookie.HttpOnly = true;
    o.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    o.ExpireTimeSpan = TimeSpan.FromHours(8);
    o.SlidingExpiration = true;
});
// Re-check the security stamp often, so role changes, resets and lock-outs take effect quickly.
builder.Services.Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = TimeSpan.FromMinutes(5));

// Everything requires a signed-in user unless marked [AllowAnonymous] (the login page).
builder.Services.AddAuthorization(o => o.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
builder.Services.AddScoped<DemoDirectory>();
builder.Services.AddScoped<CourseAccess>();
builder.Services.AddControllersWithViews(o =>
{
    o.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
    o.Filters.Add(new MustChangePasswordFilter());
});

var app = builder.Build();
if (!app.Environment.IsDevelopment()) { app.UseExceptionHandler("/Home/Error"); app.UseHsts(); app.UseHttpsRedirection(); }
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllerRoute("default", "{controller=Home}/{action=Index}/{id?}");

using (var scope = app.Services.CreateScope())
{
    if (demo) await DemoData.EnsureSeededAsync(scope.ServiceProvider);
    else await ProductionSetup.RunAsync(scope.ServiceProvider, app.Configuration, app.Logger);
}

app.Run();
