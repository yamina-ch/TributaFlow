using System.Data;
using Microsoft.EntityFrameworkCore;
using TributaFlow.Api.Data;
using TributaFlow.Api.Domain;
using TributaFlow.Api.Services;
using Xunit;

namespace TributaFlow.Tests;

public class ConcurrencyTests
{
    [Fact]
    public async Task TwoPeopleChangingTheSameBill_OnlyTheFirstWins()
    {
        using var app = new TestApp();
        await using var first = app.NewContext();
        await using var second = app.NewContext();
        var a = await first.Bills.FirstAsync();
        var b = await second.Bills.FirstAsync();

        a.Status = BillStatus.Cancelled;
        await first.SaveChangesAsync();
        b.Status = BillStatus.Paid;
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync());
    }
}

/// <summary>Runs only when ORACLE_TEST_CONNECTION exists (GitHub Actions sets it).</summary>
public sealed class OracleFactAttribute : FactAttribute
{
    public static readonly string? Connection = Environment.GetEnvironmentVariable("ORACLE_TEST_CONNECTION");
    public OracleFactAttribute()
    {
        if (string.IsNullOrEmpty(Connection)) Skip = "ORACLE_TEST_CONNECTION is not set.";
    }
}

public class OracleTests
{
    private static AppDb NewContext() => new(new DbContextOptionsBuilder<AppDb>().UseOracle(OracleFactAttribute.Connection!).Options);

    [OracleFact]
    public async Task PlSqlAndCSharp_GiveTheSameSurcharge()
    {
        await using var db = NewContext();
        await db.Database.OpenConnectionAsync();
        var due = new DateOnly(2026, 3, 31);
        for (var notified = new DateOnly(2026, 5, 1); notified < new DateOnly(2026, 7, 1); notified = notified.AddDays(1))
        for (var days = -1; days < 40; days += 4)
        {
            var today = notified.AddDays(days);
            await using var command = db.Database.GetDbConnection().CreateCommand();
            command.CommandText = "SELECT PKG_COLLECTION.SURCHARGE_RATE(:d, :n, :t) FROM DUAL";
            foreach (var date in new[] { due, notified, today })
            {
                var p = command.CreateParameter();
                p.DbType = DbType.Date;
                p.Value = date.ToDateTime(TimeOnly.MinValue);
                command.Parameters.Add(p);
            }
            var rate = Convert.ToDecimal(await command.ExecuteScalarAsync());
            Assert.Equal(SurchargeCalculator.Quote(100m, due, notified, today).Rate, rate);
        }
    }

    [OracleFact]
    public async Task Batch_And_ClosedClaimTrigger_Work()
    {
        await using var db = NewContext();
        var clock = new Clock(TimeProvider.System);
        await Seeder.SeedAsync(db, new Microsoft.AspNetCore.Identity.PasswordHasher<User>(), clock, "test");
        Assert.True(await new OracleOverdueBatch(db, clock).RunAsync() >= 0);
        Assert.Equal(0, await new OracleOverdueBatch(db, clock).RunAsync());

        await using var transaction = await db.Database.BeginTransactionAsync();
        var claim = await db.Claims.FirstAsync();
        claim.Status = ClaimStatus.Closed;
        await db.SaveChangesAsync();
        claim.Subject = "changed";
        await Assert.ThrowsAnyAsync<Exception>(() => db.SaveChangesAsync());
    }
}
