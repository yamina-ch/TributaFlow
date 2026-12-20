using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TributaFlow.Api.Agent;
using TributaFlow.Api.Data;
using TributaFlow.Api.Domain;
using TributaFlow.Api.Services;

namespace TributaFlow.Tests;

/// <summary>A real database in memory with the demo data. Each test gets its own.</summary>
public sealed class TestApp : IDisposable
{
    public static readonly byte[] Pdf = "%PDF-1.7 demo"u8.ToArray();

    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    public AppDb Db { get; }
    public Clock Clock { get; } = new(new FixedTime(new(2026, 5, 12, 10, 0, 0, TimeSpan.Zero)));
    public ClaimService Claims { get; }
    public BillService Bills { get; }
    public AiService Ai { get; }

    public Actor Lucia { get; }
    public Actor Marc { get; }
    public Actor Nora { get; }
    public Actor Ivan { get; }
    public Actor Tomas { get; }

    public TestApp(IClaimAgent? agent = null)
    {
        _connection.Open();
        Db = NewContext();
        Db.Database.EnsureCreated();
        Seeder.SeedAsync(Db, new PasswordHasher<User>(), Clock, "test").GetAwaiter().GetResult();

        Claims = new(Db, Clock);
        Bills = new(Db, Clock);
        Ai = new(Db, Claims, agent ?? new RuleAgent(), Clock);
        (Lucia, Marc, Nora, Ivan, Tomas) = (Find("lucia"), Find("marc"), Find("nora"), Find("ivan"), Find("tomas"));
    }

    public AppDb NewContext() => new(new DbContextOptionsBuilder<AppDb>().UseSqlite(_connection).Options);

    public int ClaimIdOf(Actor citizen) => Db.Claims.First(c => c.CitizenId == citizen.Id).Id;

    /// <summary>Lucía's "paid twice" claim, ready for a supervisor.</summary>
    public async Task<int> DuplicateClaimAtSupervisorAsync()
    {
        var id = ClaimIdOf(Lucia);
        await Claims.AddDocumentAsync(Lucia, id, DocumentType.PaymentReceipt, "receipt.pdf", Pdf);
        await Claims.AssignToMeAsync(Nora, id);
        await Claims.ClassifyAsync(Nora, id, ClaimCategory.DuplicatePayment);
        await Claims.SendToSupervisorAsync(Nora, id, "Lo revisa un supervisor.");
        return id;
    }

    private Actor Find(string name)
    {
        var email = $"{name}@vallmar.test";
        var user = Db.Users.First(u => u.Email == email);
        return new(user.Id, user.Role);
    }

    public void Dispose()
    {
        Db.Dispose();
        _connection.Dispose();
    }

    private class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
