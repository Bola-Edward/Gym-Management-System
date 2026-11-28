using GymManagementSystem.DAL.Data.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace GymManagementSystem.DAL.Data.Seeder
{
    public static class IdentitySeeder
    {
        public static async Task SeedAsync(UserManager<ApplicationUser> userManager,
            RoleManager<ApplicationRole> roleManager,
            IConfiguration configuration)
        {
            // ── Roles ─────────────────────────────────────────────────────────────
            if (!await roleManager.RoleExistsAsync(IdentityRoleNames.SuperAdmin))
            {
                var superAdminRole = new ApplicationRole
                {
                    Name = IdentityRoleNames.SuperAdmin,
                    DisplayName = "Super Administrator",
                    Id = Guid.NewGuid()
                };

                // FIX H4: was not awaited (used .Result), risking deadlocks and
                //          non-deterministic role creation order.
                var result = await roleManager.CreateAsync(superAdminRole);
                if (!result.Succeeded)
                {
                    throw new Exception("Failed to create SuperAdmin role");
                }
            }

            if (!await roleManager.RoleExistsAsync(IdentityRoleNames.Admin))
            {
                var adminRole = new ApplicationRole
                {
                    Name = IdentityRoleNames.Admin,
                    DisplayName = "Administrator",
                    Id = Guid.NewGuid()
                };
                var result = await roleManager.CreateAsync(adminRole);
                if (!result.Succeeded)
                {
                    throw new Exception("Failed to create Admin role");
                }
            }

            // ── SuperAdmin user ────────────────────────────────────────────────────
            // FIX C4: Read from the correct flat config keys (IdentitySeed:SuperAdminEmail,
            //         IdentitySeed:SuperAdminPassword) instead of the wrong nested path
            //         (IdentitySeed:SuperAdmin:Email) that caused the hardcoded fallbacks
            //         to be used unconditionally.
            //         No hardcoded fallback passwords — if credentials are absent, seeding
            //         is skipped and a warning is written to the console.
            var superAdminEmail = configuration["IdentitySeed:SuperAdminEmail"];
            var superAdminPassword = configuration["IdentitySeed:SuperAdminPassword"];

            if (string.IsNullOrWhiteSpace(superAdminEmail) || string.IsNullOrWhiteSpace(superAdminPassword))
            {
                Console.WriteLine("[WARN] IdentitySeed:SuperAdminEmail or IdentitySeed:SuperAdminPassword " +
                                  "is not configured. Skipping SuperAdmin user seeding. " +
                                  "Set these values via environment variables or user-secrets.");
            }
            else if (await userManager.FindByEmailAsync(superAdminEmail) == null)
            {
                var superAdminUser = new ApplicationUser
                {
                    Id = Guid.NewGuid(),
                    UserName = superAdminEmail,
                    Email = superAdminEmail,
                    FullName = "Main Super Admin",
                    EmailConfirmed = true,
                    PhoneNumberConfirmed = true,
                    SecurityStamp = Guid.NewGuid().ToString()
                };

                var createResult = await userManager.CreateAsync(superAdminUser, superAdminPassword);

                if (createResult.Succeeded &&
                    !await userManager.IsInRoleAsync(superAdminUser, IdentityRoleNames.SuperAdmin))
                {
                    await userManager.AddToRoleAsync(superAdminUser, IdentityRoleNames.SuperAdmin);
                }
                else if (!createResult.Succeeded)
                {
                    throw new Exception(
                        $"Failed to create SuperAdmin user: {string.Join(", ", createResult.Errors.Select(e => e.Description))}");
                }
            }

            // ── Admin user ─────────────────────────────────────────────────────────
            var adminEmail = configuration["IdentitySeed:AdminEmail"];
            var adminPassword = configuration["IdentitySeed:AdminPassword"];

            if (string.IsNullOrWhiteSpace(adminEmail) || string.IsNullOrWhiteSpace(adminPassword))
            {
                Console.WriteLine("[WARN] IdentitySeed:AdminEmail or IdentitySeed:AdminPassword " +
                                  "is not configured. Skipping Admin user seeding. " +
                                  "Set these values via environment variables or user-secrets.");
            }
            else if (await userManager.FindByEmailAsync(adminEmail) == null)
            {
                var adminUser = new ApplicationUser
                {
                    Id = Guid.NewGuid(),
                    UserName = adminEmail,
                    Email = adminEmail,
                    FullName = "Gym Admin",
                    EmailConfirmed = true,
                    PhoneNumberConfirmed = true,
                    SecurityStamp = Guid.NewGuid().ToString()
                };

                var createResult = await userManager.CreateAsync(adminUser, adminPassword);

                if (createResult.Succeeded &&
                    !await userManager.IsInRoleAsync(adminUser, IdentityRoleNames.Admin))
                {
                    await userManager.AddToRoleAsync(adminUser, IdentityRoleNames.Admin);
                }
                else if (!createResult.Succeeded)
                {
                    throw new Exception(
                        $"Failed to create Admin user: {string.Join(", ", createResult.Errors.Select(e => e.Description))}");
                }
            }

        }
    }
}
