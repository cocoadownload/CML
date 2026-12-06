using System.IO;
using CML.Context;
using CML.Models;
using CML.Services;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CML.Desktop.Services
{
    public static class DesktopServiceHost
    {
        private static ServiceProvider? _provider;

        public static IServiceProvider Services => _provider ?? throw new InvalidOperationException("ServiceHost is not initialized.");

        public static void Build()
        {
            AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);

            var localConfig = DesktopConfigStore.Load();

            var config = new ConfigurationBuilder()
                .SetBasePath(AppContext.BaseDirectory)
                .AddJsonFile("appsettings.json", optional: true, reloadOnChange: false)
                .Build();

            var connStr = !string.IsNullOrWhiteSpace(localConfig.ConnectionString)
                ? localConfig.ConnectionString
                : config.GetConnectionString("CMLDBConnection");

            var services = new ServiceCollection();
            services.AddSingleton<IConfiguration>(config);
            services.AddLogging();
            services.AddMemoryCache();
            services.AddDataProtection()
                .SetApplicationName("CML");

            services.Configure<EmailSettings>(config.GetSection("EmailSettings"));
            services.Configure<SmsSettings>(config.GetSection("SmsSettings"));

            services.AddDbContext<AppDbContext>(options => options.UseNpgsql(connStr));

            services.AddIdentityCore<ApplicationUser>(options =>
                {
                    options.Stores.MaxLengthForKeys = 128;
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
                })
                .AddRoles<IdentityRole>()
                .AddEntityFrameworkStores<AppDbContext>()
                .AddDefaultTokenProviders();

            services.AddScoped<ISystemSettingsService, SystemSettingsService>();
            services.AddScoped<IUserHierarchyService, UserHierarchyService>();
            services.AddScoped<IEmailService, SmtpEmailService>();
            services.AddScoped<ISmsService, PluginSmsService>();

            services.AddSingleton<DesktopStorageService>();
            services.AddSingleton<DesktopThemeManager>();
            services.AddSingleton<DesktopSessionService>();

            var old = _provider;
            _provider = services.BuildServiceProvider();
            old?.Dispose();
        }
    }
}
