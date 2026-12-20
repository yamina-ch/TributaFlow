using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using TributaFlow.Api.Domain;

namespace TributaFlow.Api.Data;

public partial class AppDb(DbContextOptions<AppDb> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Bill> Bills => Set<Bill>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<Claim> Claims => Set<Claim>();
    public DbSet<ClaimDocument> ClaimDocuments => Set<ClaimDocument>();
    public DbSet<DocumentFile> DocumentFiles => Set<DocumentFile>();
    public DbSet<ClaimHistory> ClaimHistory => Set<ClaimHistory>();
    public DbSet<AiAction> AiActions => Set<AiAction>();

    public override Task<int> SaveChangesAsync(CancellationToken ct = default)
    {
        // Optimistic concurrency: each update raises the version number.
        foreach (var entry in ChangeTracker.Entries<IVersioned>())
            if (entry.State == EntityState.Modified)
                entry.Entity.Version++;
        return base.SaveChangesAsync(ct);
    }

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<User>(e =>
        {
            e.ToTable("USERS");
            e.HasIndex(x => x.Email).IsUnique();
            e.Property(x => x.Email).HasMaxLength(200);
            e.Property(x => x.FullName).HasMaxLength(200);
            e.Property(x => x.PasswordHash).HasMaxLength(400);
        });
        model.Entity<Bill>(e =>
        {
            e.ToTable("BILLS");
            e.HasIndex(x => x.BillNumber).IsUnique();
            e.Property(x => x.BillNumber).HasMaxLength(30);
            e.Property(x => x.Concept).HasMaxLength(200);
            e.Property(x => x.Amount).HasPrecision(12, 2);
            e.Property(x => x.Version).IsConcurrencyToken();
            e.HasOne(x => x.Citizen).WithMany().HasForeignKey(x => x.CitizenId).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<Payment>(e =>
        {
            e.ToTable("PAYMENTS");
            e.Ignore(x => x.Total);
            e.Property(x => x.Principal).HasPrecision(12, 2);
            e.Property(x => x.Surcharge).HasPrecision(12, 2);
            e.HasOne(x => x.Bill).WithMany(x => x.Payments).HasForeignKey(x => x.BillId).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<Claim>(e =>
        {
            e.ToTable("CLAIMS");
            e.Ignore(x => x.Number);
            e.Property(x => x.Subject).HasMaxLength(200);
            e.Property(x => x.Body).HasMaxLength(2000);
            e.Property(x => x.Reply).HasMaxLength(2000);
            e.Property(x => x.RefundAmount).HasPrecision(12, 2);
            e.Property(x => x.Version).IsConcurrencyToken();
            e.HasOne(x => x.Bill).WithMany().HasForeignKey(x => x.BillId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Citizen).WithMany().HasForeignKey(x => x.CitizenId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.AssignedTo).WithMany().HasForeignKey(x => x.AssignedToId).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<ClaimDocument>(e =>
        {
            e.ToTable("CLAIM_DOCUMENTS");
            e.Property(x => x.FileName).HasMaxLength(200);
            e.Property(x => x.ContentType).HasMaxLength(100);
            e.HasOne(x => x.Claim).WithMany(x => x.Documents).HasForeignKey(x => x.ClaimId).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<DocumentFile>(e =>
        {
            e.ToTable("DOCUMENT_FILES");
            e.HasIndex(x => x.DocumentId).IsUnique();
            e.HasOne(x => x.Document).WithMany().HasForeignKey(x => x.DocumentId).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<ClaimHistory>(e =>
        {
            e.ToTable("CLAIM_HISTORY");
            e.Property(x => x.Action).HasMaxLength(100);
            e.Property(x => x.Detail).HasMaxLength(1000);
            e.HasOne(x => x.Claim).WithMany(x => x.History).HasForeignKey(x => x.ClaimId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<AiAction>(e =>
        {
            e.ToTable("AI_ACTIONS");
            e.Property(x => x.Engine).HasMaxLength(100);
            e.Property(x => x.Reason).HasMaxLength(1000);
            e.Property(x => x.Draft).HasMaxLength(2000);
            e.Property(x => x.ToolsUsed).HasMaxLength(400);
            e.HasOne(x => x.Claim).WithMany(x => x.AiActions).HasForeignKey(x => x.ClaimId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.DecidedBy).WithMany().HasForeignKey(x => x.DecidedById).OnDelete(DeleteBehavior.Restrict);
        });

        var isOracle = Database.ProviderName?.Contains("Oracle") == true;
        var utc = new ValueConverter<DateTime, DateTime>(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));

        foreach (var entity in model.Model.GetEntityTypes())
        foreach (var property in entity.GetProperties())
        {
            property.SetColumnName(ToOracleName(property.Name));      // DueDate -> DUE_DATE

            var type = Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType;
            if (type.IsEnum)                                          // save "Pending", not 0
            {
                property.SetProviderClrType(typeof(string));
                property.SetMaxLength(30);
                property.SetIsUnicode(false);
            }
            else if (type == typeof(DateTime))
            {
                if (property.Name.EndsWith("At")) property.SetValueConverter(utc);
                else if (isOracle) property.SetColumnType("DATE");
            }
        }
    }

    private static string ToOracleName(string name) => WordStart().Replace(name, "_$1").ToUpperInvariant();

    [GeneratedRegex("(?<!^)([A-Z])")]
    private static partial Regex WordStart();
}
