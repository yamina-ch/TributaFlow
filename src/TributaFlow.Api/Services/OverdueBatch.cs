using System.Data;
using Microsoft.EntityFrameworkCore;
using TributaFlow.Api.Data;
using TributaFlow.Api.Domain;

namespace TributaFlow.Api.Services;

/// <summary>Marks every overdue bill as notified. Returns how many bills changed.</summary>
public interface IOverdueBatch { Task<int> RunAsync(); }

/// <summary>Oracle: one PL/SQL call changes thousands of rows without moving them to the API.</summary>
public class OracleOverdueBatch(AppDb db, Clock clock) : IOverdueBatch
{
    public async Task<int> RunAsync()
    {
        await db.Database.OpenConnectionAsync();
        try
        {
            await using var command = db.Database.GetDbConnection().CreateCommand();
            command.CommandText = "BEGIN PKG_COLLECTION.NOTIFY_OVERDUE(:p_today, :p_count); END;";

            var today = command.CreateParameter();
            today.ParameterName = "p_today";
            today.DbType = DbType.Date;
            today.Value = clock.Today.ToDateTime(TimeOnly.MinValue);
            command.Parameters.Add(today);

            var count = command.CreateParameter();
            count.ParameterName = "p_count";
            count.DbType = DbType.Int32;
            count.Direction = ParameterDirection.Output;
            command.Parameters.Add(count);

            await command.ExecuteNonQueryAsync();
            return Convert.ToInt32(count.Value);
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }
    }
}

/// <summary>Same result in C#, for the quick SQLite mode.</summary>
public class LinqOverdueBatch(AppDb db, Clock clock) : IOverdueBatch
{
    public async Task<int> RunAsync()
    {
        var today = clock.Today.ToDateTime(TimeOnly.MinValue);
        var bills = await db.Bills
            .Where(b => b.Status == BillStatus.Pending && b.DueDate < today && b.EnforcementNotifiedOn == null)
            .ToListAsync();
        foreach (var bill in bills) bill.EnforcementNotifiedOn = today;
        await db.SaveChangesAsync();
        return bills.Count;
    }
}
