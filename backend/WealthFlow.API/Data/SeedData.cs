using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using WealthFlow.API.Common.Constants;
using WealthFlow.API.Data.Entities;
using WealthFlow.API.Modules.Banking.Enums;
using WealthFlow.API.Modules.Documents.Enums;

namespace WealthFlow.API.Data;

public static class SeedData
{
    internal const string AdminEmail = "admin@wealthflow.example";
    internal const string SupportEmail = "supportagent@wealthflow.example";

    public static async Task InitializeAsync(IServiceProvider serviceProvider)
    {
        using var scope = serviceProvider.CreateScope();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(SeedData));

        try
        {
            // Ensure database is created and migrated
            await dbContext.Database.MigrateAsync();

            // Seed roles
            foreach (var role in Roles.All)
            {
                if (!await roleManager.RoleExistsAsync(role))
                {
                    await roleManager.CreateAsync(new IdentityRole<Guid>(role));
                    logger.LogInformation("Seeded role: {Role}", role);
                }
            }

            await SeedStaffAsync(userManager, AdminEmail, "ADMIN_PASSWORD", Roles.Admin, logger);
            await SeedStaffAsync(userManager, SupportEmail, "SUPPORT_AGENT_PASSWORD", Roles.SupportAgent, logger);

            // Seed financial products
            await SeedProductsAsync(dbContext, logger);
        }
        catch (Exception ex)
        {
            logger.LogError("Database migration or initialization failed ({FailureType}).", ex.GetType().Name);
            throw;
        }
    }

    private static async Task SeedStaffAsync(
        UserManager<ApplicationUser> userManager,
        string email,
        string passwordVariable,
        string role,
        ILogger logger)
    {
        var password = Environment.GetEnvironmentVariable(passwordVariable);
        if (string.IsNullOrWhiteSpace(password))
            return;

        var existingUser = await userManager.FindByEmailAsync(email);
        if (existingUser is not null)
        {
            if (!await userManager.IsInRoleAsync(existingUser, role))
                throw new InvalidOperationException($"The reserved staff account {email} already exists without the {role} role.");
            return;
        }

        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            CreatedAt = DateTime.UtcNow
        };
        var result = await userManager.CreateAsync(user, password);
        if (!result.Succeeded)
            throw new InvalidOperationException($"Could not create {role}: {string.Join(", ", result.Errors.Select(error => error.Description))}");

        result = await userManager.AddToRoleAsync(user, role);
        if (!result.Succeeded)
        {
            await userManager.DeleteAsync(user);
            throw new InvalidOperationException($"Could not assign the {role} role to the seeded account.");
        }

        logger.LogInformation("Seeded {Role} demo account", role);
    }

    private static async Task SeedProductsAsync(ApplicationDbContext dbContext, ILogger logger)
    {
        if (await dbContext.Products.AnyAsync())
        {
            logger.LogInformation("Products already seeded, skipping.");
            return;
        }

        var products = new List<Product>
        {
            new Product
            {
                Name = "Savings Account",
                Code = "SAV-001",
                Description = "A basic savings account with competitive interest rates and easy access to your funds.",
                Category = "Savings",
                MinAmount = 1000,
                MaxAmount = 10000000,
                InterestRate = 3.50m,
                RiskLevel = "Low",
                EligibilityRequirements = "Minimum age 18 years. Valid KYC documents required.",
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            },
            new Product
            {
                Name = "Personal Loan",
                Code = "PLOAN-001",
                Description = "Unsecured personal loan for various needs with flexible repayment terms.",
                Category = "Loans",
                MinAmount = 50000,
                MaxAmount = 5000000,
                InterestRate = 10.99m,
                RiskLevel = "Medium",
                EligibilityRequirements = "Age 21-60 years. Minimum annual income ₹3,00,000. Good credit score required.",
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            },
            new Product
            {
                Name = "Credit Card",
                Code = "CC-001",
                Description = "Premium credit card with rewards, cashback, and travel benefits.",
                Category = "Cards",
                MinAmount = 0,
                MaxAmount = 1000000,
                InterestRate = 2.95m,
                RiskLevel = "Medium",
                EligibilityRequirements = "Age 21-65 years. Minimum annual income ₹4,00,000. Good credit history.",
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            },
            new Product
            {
                Name = "Fixed Deposit",
                Code = "FD-001",
                Description = "Fixed deposit with guaranteed returns and flexible tenure options.",
                Category = "Investments",
                MinAmount = 5000,
                MaxAmount = 100000000,
                InterestRate = 7.25m,
                RiskLevel = "Very Low",
                EligibilityRequirements = "Minimum age 18 years. Valid KYC documents required.",
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            }
        };

        dbContext.Products.AddRange(products);
        await dbContext.SaveChangesAsync();

        logger.LogInformation("Seeded {Count} financial products.", products.Count);
    }
}
