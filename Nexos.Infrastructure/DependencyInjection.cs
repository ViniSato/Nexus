using System.IdentityModel.Tokens.Jwt;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using Nexos.Application.Authentication;
using Nexos.Application.Categories;
using Nexos.Application.Dashboard;
using Nexos.Application.Events;
using Nexos.Application.Expenses;
using Nexos.Application.FinancialPlanning;
using Nexos.Application.Groups;
using Nexos.Infrastructure.Authentication;
using Nexos.Infrastructure.Categories;
using Nexos.Infrastructure.Dashboard;
using Nexos.Infrastructure.Events;
using Nexos.Infrastructure.Expenses;
using Nexos.Infrastructure.FinancialPlanning;
using Nexos.Infrastructure.Groups;
using Nexos.Infrastructure.Identity;
using Nexos.Infrastructure.Persistence;

namespace Nexos.Infrastructure;

public static class DependencyInjection
{
    public const string ConnectionStringEnvironmentVariable = "NEXOS_CONNECTION_STRING";

    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        string? connectionString = configuration[ConnectionStringEnvironmentVariable];

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"The {ConnectionStringEnvironmentVariable} environment variable is required.");
        }

        services.AddDbContext<NexosDbContext>(options =>
            options.UseNpgsql(
                connectionString,
                npgsql => npgsql.MigrationsAssembly(typeof(NexosDbContext).Assembly.FullName)));

        services.AddIdentityCore<ApplicationUser>(options =>
            {
                options.User.RequireUniqueEmail = true;
                options.Password.RequiredLength = 8;
            })
            .AddErrorDescriber<RegistrationErrorDescriber>()
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<NexosDbContext>();

        JwtSettings jwtSettings = JwtSettings.LoadFromEnvironment();
        services.AddSingleton(jwtSettings);
        services.AddScoped<IAuthService, IdentityAuthService>();
        services.AddScoped<FinancialProjectionDataLoader>();
        services.AddScoped<IFinancialReportService, FinancialReportService>();
        services.AddScoped<IDashboardService, DashboardService>();
        services.AddScoped<IEventService, EventService>();
        services.AddScoped<IExpenseService, ExpenseService>();
        services.AddScoped<IFinancialCategoryService, FinancialCategoryService>();
        services.AddScoped<IFinancialPlanningService, FinancialPlanningService>();
        services.AddScoped<IGroupService, GroupService>();
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = jwtSettings.Issuer,
                    ValidateAudience = true,
                    ValidAudience = jwtSettings.Audience,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = jwtSettings.SigningKey,
                    NameClaimType = JwtRegisteredClaimNames.Name,
                    ClockSkew = TimeSpan.FromSeconds(30),
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256]
                };
            });
        services.AddAuthorization();

        return services;
    }
}
