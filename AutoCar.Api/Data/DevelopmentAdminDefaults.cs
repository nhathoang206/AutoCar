using AutoCar.Api.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace AutoCar.Api.Data;

public static class DevelopmentAdminDefaults
{
    private const string DemoPhone = "0900000000";
    private const string AdoptionAction = "AdoptDevelopmentDemoAccount";
    private const string IdPrefix = "autocar-demo-";

    private sealed record Account(string Key, string Email, string FullName, string Role);

    private static readonly Account[] Accounts =
    [
        new("admin", "admin@autocar.local", "Quản trị AutoCar", "Admin"),
        new("sales", "sales@autocar.local", "Tư vấn AutoCar", "Sales"),
        new("customer1", "customer1@autocar.local", "Nguyễn Minh Anh", "Customer"),
        new("customer2", "customer2@autocar.local", "Trần Hoàng Nam", "Customer"),
        new("customer3", "customer3@autocar.local", "Lê Thanh Hà", "Customer"),
        new("customer4", "customer4@autocar.local", "Phạm Gia Huy", "Customer"),
        new("customer5", "customer5@autocar.local", "Võ Ngọc Mai", "Customer")
    ];

    public static bool IsDemoEmail(string? email) =>
        Accounts.Any(account => string.Equals(account.Email, email, StringComparison.OrdinalIgnoreCase));

    public static bool CanSignIn(AppUser user, IHostEnvironment environment) =>
        environment.IsDevelopment() ||
        (!IsDemoEmail(user.Email) && !user.Id.StartsWith(IdPrefix, StringComparison.Ordinal));

    internal static async Task<(AppUser Admin, AppUser Sales, AppUser Customer)> SeedAccounts(
        IServiceProvider services, IConfiguration config, AppDbContext db)
    {
        if (db.Database.IsNpgsql())
            throw new CloudOperationException("Cloud demo account adoption is disabled. Existing password hashes must be preserved.");
        var roles = services.GetRequiredService<RoleManager<IdentityRole>>();
        var users = services.GetRequiredService<UserManager<AppUser>>();
        var adminName = Required(config, "Seed:Demo:AdminUserName").Trim();
        var adminPassword = Required(config, "Seed:Demo:AdminPassword");
        var customerPassword = Required(config, "Seed:Demo:CustomerPassword");

        foreach (var role in new[] { "Admin", "Sales", "Customer" })
        {
            if (!await roles.RoleExistsAsync(role))
                Check(await roles.CreateAsync(new IdentityRole(role)), $"create role {role}");
        }

        var seeded = new Dictionary<string, AppUser>();
        foreach (var account in Accounts)
        {
            var id = IdPrefix + account.Key;
            var userName = account.Role == "Admin" ? adminName : account.Email;
            var password = account.Role == "Admin" ? adminPassword : customerPassword;
            var user = await users.FindByEmailAsync(account.Email);
            if (user == null)
            {
                user = new AppUser
                {
                    Id = id,
                    UserName = userName,
                    Email = account.Email,
                    FullName = account.FullName,
                    PhoneNumber = DemoPhone,
                    LockoutEnabled = true
                };
                Check(await users.CreateAsync(user, password), $"create {account.Email}");
            }
            else if (user.Id != id && !await db.AuditLogs.AnyAsync(log =>
                         log.ActorId == user.Id && log.Action == AdoptionAction))
            {
                // Older seeds used random IDs. Only adopt accounts matching the original seed
                // profile, or the administrator recorded by the previous defaults updater.
                var existingRoles = await users.GetRolesAsync(user);
                var hasLegacyProfile = user.FullName == account.FullName && user.PhoneNumber == DemoPhone &&
                    (existingRoles.Count == 0 || existingRoles.Contains(account.Role));
                var hasLegacyAdminAudit = account.Role == "Admin" && await db.AuditLogs.AnyAsync(log =>
                    log.ActorId == user.Id && log.Action == "DevelopmentAdminDefaults");
                if (!hasLegacyProfile && !hasLegacyAdminAudit)
                    throw new InvalidOperationException(
                        $"Seed account conflict for {account.Email}. Review the existing account before seeding.");

                await AdoptLegacyAccount(users, db, user, userName, password);
            }

            if (!await users.IsInRoleAsync(user, account.Role))
                Check(await users.AddToRoleAsync(user, account.Role), $"assign {account.Role} to {account.Email}");
            seeded.Add(account.Key, user);
        }

        return (seeded["admin"], seeded["sales"], seeded["customer1"]);
    }

    private static async Task AdoptLegacyAccount(UserManager<AppUser> users, AppDbContext db,
        AppUser user, string userName, string password)
    {
        if (user.UserName != userName || !await users.CheckPasswordAsync(user, password))
        {
            foreach (var validator in users.PasswordValidators)
                Check(await validator.ValidateAsync(users, user, password), $"validate password for {user.Email}");

            user.UserName = userName;
            user.PasswordHash = users.PasswordHasher.HashPassword(user, password);
            user.SecurityStamp = Guid.NewGuid().ToString();
            user.ConcurrencyStamp = Guid.NewGuid().ToString();
            user.LockoutEnd = null;
            user.AccessFailedCount = 0;
            Check(await users.UpdateAsync(user), $"update {user.Email}");
            await db.RefreshSessions.Where(session => session.UserId == user.Id && !session.Revoked)
                .ExecuteUpdateAsync(update => update.SetProperty(session => session.Revoked, true));
        }

        db.AuditLogs.Add(new AuditLog { ActorId = user.Id, Action = AdoptionAction, Resource = $"User/{user.Id}" });
        await db.SaveChangesAsync();
    }

    private static string Required(IConfiguration config, string key) =>
        config[key] is { } value && !string.IsNullOrWhiteSpace(value)
            ? value
            : throw new InvalidOperationException($"Configure {key} for Development seeding.");

    private static void Check(IdentityResult result, string operation)
    {
        if (!result.Succeeded)
            throw new InvalidOperationException(
                $"Could not {operation}: {string.Join(", ", result.Errors.Select(error => error.Code))}.");
    }
}
