using CML.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using CML.Models;
using CML.Services;

var builder = WebApplication.CreateBuilder(args);

AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);
// Add services to the container.
builder.Services.AddControllersWithViews();
builder.Services.AddMemoryCache();

// Settings & Notification Services
builder.Services.Configure<EmailSettings>(builder.Configuration.GetSection("EmailSettings"));
builder.Services.Configure<SmsSettings>(builder.Configuration.GetSection("SmsSettings"));
builder.Services.AddScoped<ISystemSettingsService, SystemSettingsService>();
builder.Services.AddScoped<IUserHierarchyService, UserHierarchyService>();
builder.Services.AddScoped<IEmailService, SmtpEmailService>();
builder.Services.AddScoped<ISmsService, PluginSmsService>();

builder.Services.AddDbContext<AppDbContext>(
        options => options.UseNpgsql(builder.Configuration.GetConnectionString("CMLDBConnection")));

builder.Services.AddDefaultIdentity<ApplicationUser>(options => {
    options.SignIn.RequireConfirmedAccount = false;
    options.SignIn.RequireConfirmedPhoneNumber = false;
    options.Password.RequireDigit = true;
    options.Password.RequireNonAlphanumeric = false;
    options.Password.RequiredLength = 8;
    options.Password.RequireLowercase = true;
    options.Password.RequireUppercase = false;
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
    options.Lockout.AllowedForNewUsers = true;
    }).AddRoles<IdentityRole>().AddEntityFrameworkStores<AppDbContext>();

builder.Services.Configure<SecurityStampValidatorOptions>(options =>
{
    options.ValidationInterval = TimeSpan.FromMinutes(1);
});

builder.Services.ConfigureApplicationCookie(options =>
{
    // Cookie settings
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
    options.ExpireTimeSpan = TimeSpan.FromMinutes(40);

    options.LoginPath = "/Login";
    options.LogoutPath = "/Logout";
    options.AccessDeniedPath = "/Login";
    options.SlidingExpiration = true;
    options.Events = new CookieAuthenticationEvents
    {
        OnValidatePrincipal = async context =>
        {
            await SecurityStampValidator.ValidatePrincipalAsync(context);
            if (context.Principal?.Identity?.IsAuthenticated != true)
            {
                return;
            }

            var userManager = context.HttpContext.RequestServices.GetRequiredService<UserManager<ApplicationUser>>();
            var user = await userManager.GetUserAsync(context.Principal);
            if (user is not { IsActive: true, IsDeleted: false })
            {
                context.RejectPrincipal();
                await context.HttpContext.SignOutAsync(IdentityConstants.ApplicationScheme);
            }
        }
    };
});

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    var logger = services.GetRequiredService<ILogger<Program>>();

    try
    {
        var dbContext = services.GetRequiredService<AppDbContext>();
        // اعمال خودکار کلیه مایگریشن‌های جدید در هر بار اجرای برنامه
        await dbContext.Database.MigrateAsync();

        var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
        string[] defaultRoles = ["مدیر کل", "مدیر سایت"];
        foreach (var r in defaultRoles)
        {
            if (!await roleManager.RoleExistsAsync(r))
            {
                await roleManager.CreateAsync(new IdentityRole(r));
            }
        }

        // اطمینان از فعال بودن دائمی و حذف نشدن حساب کاربری اصلی مدیر کل (admin) در دیتابیس
        await dbContext.Database.ExecuteSqlRawAsync("UPDATE \"AspNetUsers\" SET \"IsActive\" = true, \"IsDeleted\" = false WHERE LOWER(\"UserName\") = 'admin';");

        var admin = await userManager.FindByNameAsync("admin");
        if (admin != null)
        {
            bool updated = false;
            if (!admin.IsActive)
            {
                admin.IsActive = true;
                updated = true;
            }
            if (admin.IsDeleted)
            {
                admin.IsDeleted = false;
                updated = true;
            }
            if (admin.JobTitle != "مدیر کل")
            {
                admin.JobTitle = "مدیر کل";
                updated = true;
            }
            if (admin.ManagerId != admin.Id)
            {
                admin.ManagerId = admin.Id;
                updated = true;
            }
            if (updated)
            {
                await userManager.UpdateAsync(admin);
            }

            // انتساب نقش اختصاصی مدیر کل به کاربر admin
            if (!await userManager.IsInRoleAsync(admin, "مدیر کل"))
            {
                await userManager.AddToRoleAsync(admin, "مدیر کل");
            }
            if (await userManager.IsInRoleAsync(admin, "مدیر"))
            {
                await userManager.RemoveFromRoleAsync(admin, "مدیر");
            }
        }

        // تبدیل نقش کاربرانی که قبلاً نقش مدیر داشته‌اند به «مدیر سایت» (به جز admin)
        var oldManagers = await userManager.GetUsersInRoleAsync("مدیر");
        foreach (var managerUser in oldManagers)
        {
            if (admin != null && managerUser.Id == admin.Id) continue;

            if (!await userManager.IsInRoleAsync(managerUser, "مدیر سایت"))
            {
                await userManager.AddToRoleAsync(managerUser, "مدیر سایت");
            }
            await userManager.RemoveFromRoleAsync(managerUser, "مدیر");
        }

        // حذف نقش‌های قدیمی «مدیر» و «کاربر» در صورت نبود کاربر منتسب
        foreach (var legacyRoleName in new[] { "مدیر", "کاربر" })
        {
            var legacyRole = await roleManager.FindByNameAsync(legacyRoleName);
            if (legacyRole == null) continue;

            var usersInLegacyRole = await userManager.GetUsersInRoleAsync(legacyRoleName);
            if (usersInLegacyRole.Count == 0)
            {
                var roleHierarchiesToRemove = await dbContext.RoleHierarchies
                    .Where(rh => rh.RoleId == legacyRole.Id)
                    .ToListAsync();
                if (roleHierarchiesToRemove.Count > 0)
                {
                    dbContext.RoleHierarchies.RemoveRange(roleHierarchiesToRemove);
                }

                var childHierarchies = await dbContext.RoleHierarchies
                    .Where(rh => rh.ParentRoleId == legacyRole.Id)
                    .ToListAsync();
                foreach (var ch in childHierarchies)
                {
                    ch.ParentRoleId = null;
                }

                await dbContext.SaveChangesAsync();
                await roleManager.DeleteAsync(legacyRole);
            }
        }
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "خطایی در اعمال مایگریشن‌ها یا مقداردهی اولیه پایگاه داده رخ داده است.");
        throw;
    }
}

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.Use(async (context, next) =>
{
    context.Response.Headers.TryAdd("X-Content-Type-Options", "nosniff");
    context.Response.Headers.TryAdd("X-Frame-Options", "SAMEORIGIN");
    context.Response.Headers.TryAdd("Referrer-Policy", "strict-origin-when-cross-origin");
    context.Response.Headers.TryAdd("Permissions-Policy", "camera=(), microphone=(), geolocation=()");
    context.Response.Headers.TryAdd("Content-Security-Policy", "base-uri 'self'; object-src 'none'; frame-ancestors 'self';");
    await next();
});

app.UseStaticFiles();

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "defaule",
    pattern: "{controller=Home}/{action=Index}/{id?}");


app.Run();
