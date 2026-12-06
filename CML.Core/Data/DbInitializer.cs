using CML.Context;
using CML.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CML.Data
{
    public static class DbInitializer
    {
        public static async Task InitializeAsync(IServiceProvider serviceProvider)
        {
            using var scope = serviceProvider.CreateScope();
            var services = scope.ServiceProvider;
            var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger("CML.DbInitializer");

            try
            {
                var dbContext = services.GetRequiredService<AppDbContext>();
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

                await dbContext.Database.ExecuteSqlRawAsync(
                    "UPDATE \"AspNetUsers\" SET \"IsActive\" = true, \"IsDeleted\" = false WHERE LOWER(\"UserName\") = 'admin';");

                var admin = await userManager.FindByNameAsync("admin");
                if (admin != null)
                {
                    bool updated = false;
                    if (!admin.IsActive) { admin.IsActive = true; updated = true; }
                    if (admin.IsDeleted) { admin.IsDeleted = false; updated = true; }
                    if (admin.JobTitle != "مدیر کل") { admin.JobTitle = "مدیر کل"; updated = true; }
                    if (admin.ManagerId != admin.Id) { admin.ManagerId = admin.Id; updated = true; }
                    if (updated) await userManager.UpdateAsync(admin);

                    if (!await userManager.IsInRoleAsync(admin, "مدیر کل"))
                        await userManager.AddToRoleAsync(admin, "مدیر کل");

                    if (await userManager.IsInRoleAsync(admin, "مدیر"))
                        await userManager.RemoveFromRoleAsync(admin, "مدیر");
                }
                else
                {
                    // در صورتی که دیتابیس کاملاً خالی است، کاربر پیش‌فرض admin ایجاد شود تا دسترسی اولیه امکان‌پذیر باشد
                    var newAdmin = new ApplicationUser
                    {
                        UserName = "admin",
                        FirstName = "مدیر",
                        LastName = "کل",
                        JobTitle = "مدیر کل",
                        IsActive = true,
                        IsDeleted = false,
                        EmailConfirmed = false,
                        PhoneNumberConfirmed = false
                    };
                    var createRes = await userManager.CreateAsync(newAdmin, "Admin1234!");
                    if (createRes.Succeeded)
                    {
                        newAdmin.ManagerId = newAdmin.Id;
                        await userManager.UpdateAsync(newAdmin);
                        await userManager.AddToRoleAsync(newAdmin, "مدیر کل");
                    }
                }

                // ایجاد انواع پیش‌فرض نامه در صورت خالی بودن جدول
                if (!await dbContext.typeOfLetter.AnyAsync())
                {
                    dbContext.typeOfLetter.AddRange(
                        new TypeOfLetter { Type_Id = 0, Type_Title = "واردشده", Type_Description = "وارده" },
                        new TypeOfLetter { Type_Id = 0, Type_Title = "صادرشده", Type_Description = "صادره" },
                        new TypeOfLetter { Type_Id = 0, Type_Title = "مکاتبه داخلی", Type_Description = "داخلی" }
                    );
                    await dbContext.SaveChangesAsync();
                }

                var oldManagers = await userManager.GetUsersInRoleAsync("مدیر");
                foreach (var managerUser in oldManagers)
                {
                    if (admin != null && managerUser.Id == admin.Id) continue;
                    if (!await userManager.IsInRoleAsync(managerUser, "مدیر سایت"))
                        await userManager.AddToRoleAsync(managerUser, "مدیر سایت");
                    await userManager.RemoveFromRoleAsync(managerUser, "مدیر");
                }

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
                            dbContext.RoleHierarchies.RemoveRange(roleHierarchiesToRemove);

                        var childHierarchies = await dbContext.RoleHierarchies
                            .Where(rh => rh.ParentRoleId == legacyRole.Id)
                            .ToListAsync();
                        foreach (var ch in childHierarchies)
                            ch.ParentRoleId = null;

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
    }
}
