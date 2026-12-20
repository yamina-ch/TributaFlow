using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using TributaFlow.Api;
using TributaFlow.Api.Agent;
using TributaFlow.Api.Data;
using TributaFlow.Api.Domain;
using TributaFlow.Api.Services;

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;
var services = builder.Services;

// ---- Database: Oracle (Docker) or SQLite (quick mode) ----
var useOracle = config["Database:Provider"] == "Oracle";
var connection = config.GetConnectionString("Default")
    ?? throw new InvalidOperationException("Missing ConnectionStrings:Default");
services.AddDbContext<AppDb>(o => { if (useOracle) o.UseOracle(connection); else o.UseSqlite(connection); });
if (useOracle) services.AddScoped<IOverdueBatch, OracleOverdueBatch>();
else services.AddScoped<IOverdueBatch, LinqOverdueBatch>();

// ---- Application ----
services.AddSingleton(TimeProvider.System);
services.AddSingleton<Clock>();
services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();
services.AddScoped<BillService>();
services.AddScoped<ClaimService>();
services.AddScoped<AiService>();

// ---- AI agent: free rules by default, real model when there is a key ----
var agentOptions = config.GetSection("Agent").Get<AgentOptions>() ?? new AgentOptions();
services.AddSingleton(agentOptions);
if (agentOptions.Provider == "Anthropic")
{
    if (agentOptions.ApiKey == "") throw new InvalidOperationException("Agent:ApiKey is required for Anthropic.");
    services.AddHttpClient<IClaimAgent, AnthropicAgent>(c => c.Timeout = TimeSpan.FromSeconds(60));
}
else services.AddSingleton<IClaimAgent, RuleAgent>();

// ---- Security: HttpOnly cookie. Every endpoint needs login unless it says otherwise ----
services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(o =>
{
    o.Cookie.Name = "tributaflow";
    o.Cookie.HttpOnly = true;
    o.Cookie.SameSite = SameSiteMode.Strict;
    o.ExpireTimeSpan = TimeSpan.FromHours(8);
    o.Events.OnRedirectToLogin = c => { c.Response.StatusCode = 401; return Task.CompletedTask; };
    o.Events.OnRedirectToAccessDenied = c => { c.Response.StatusCode = 403; return Task.CompletedTask; };
});
services.AddAuthorization(o => o.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = 429;
    o.AddPolicy("login", http => RateLimitPartition.GetFixedWindowLimiter(
        http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(1) }));
});

services.AddControllers().AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
services.AddProblemDetails();
services.AddExceptionHandler<ErrorHandler>();
services.AddHealthChecks();

var app = builder.Build();

app.UseExceptionHandler();
app.UseDefaultFiles();
app.UseStaticFiles();
app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapHealthChecks("/health").AllowAnonymous();
app.Map("/api/{**path}", () => Results.NotFound()).AllowAnonymous();
app.MapFallbackToFile("index.html").AllowAnonymous();

await PrepareDatabaseAsync();
app.Run();

async Task PrepareDatabaseAsync()
{
    for (var attempt = 1; ; attempt++)
    {
        try
        {
            using var scope = app.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDb>();
            // Oracle tables come from the scripts in /db. SQLite creates them from the C# model.
            if (!useOracle) await db.Database.EnsureCreatedAsync();
            if (config["Demo:Password"] is { Length: > 0 } password)
                await Seeder.SeedAsync(db, scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>(),
                    scope.ServiceProvider.GetRequiredService<Clock>(), password);
            return;
        }
        catch (Exception e) when (useOracle && attempt < 30)
        {
            app.Logger.LogInformation("Waiting for Oracle ({Attempt}/30): {Message}", attempt, e.Message);
            await Task.Delay(TimeSpan.FromSeconds(5));
        }
    }
}
