using Microsoft.EntityFrameworkCore;
using TributaFlow.Api.Data;
using TributaFlow.Api.Domain;

namespace TributaFlow.Api.Services;

public record PaymentDto(int Id, decimal Principal, decimal Surcharge, decimal Total, DateTime PaidAt);

public record BillDto(
    int Id, string BillNumber, string Citizen, string Concept, int FiscalYear, decimal Amount,
    DateOnly DueDate, DateOnly? EnforcementNotifiedOn, BillStatus Status, DebtQuote? Quote, List<PaymentDto> Payments);

public class BillService(AppDb db, Clock clock)
{
    public async Task<Page<BillDto>> ListAsync(Actor actor, BillStatus? status, string? search, int page, int pageSize)
    {
        (page, pageSize) = (Math.Max(1, page), Math.Clamp(pageSize, 1, 100));
        var query = db.Bills.AsNoTracking();
        if (!actor.IsStaff) query = query.Where(b => b.CitizenId == actor.Id);
        if (status is not null) query = query.Where(b => b.Status == status);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var text = search.Trim();
            query = query.Where(b => b.BillNumber.Contains(text) || b.Citizen.FullName.Contains(text) || b.Concept.Contains(text));
        }

        var total = await query.CountAsync();
        var bills = await query.Include(b => b.Citizen).Include(b => b.Payments)
            .OrderByDescending(b => b.DueDate).ThenBy(b => b.Id)
            .Skip((page - 1) * pageSize).Take(pageSize).AsSplitQuery().ToListAsync();
        return new(bills.Select(ToDto).ToList(), total, page, pageSize);
    }

    public async Task<BillDto> GetAsync(Actor actor, int id) => ToDto(await LoadAsync(actor, id));

    /// <summary>Simulated payment: no real money moves.</summary>
    public async Task<BillDto> PayAsync(Actor actor, int id, decimal expectedTotal)
    {
        var bill = await LoadAsync(actor, id);
        if (bill.CitizenId != actor.Id) throw new ForbiddenException("Solo el titular puede pagar este recibo.");
        if (bill.Status != BillStatus.Pending) throw new BusinessException("Este recibo no está pendiente de pago.");

        var quote = QuoteFor(bill);
        // The surcharge can change at midnight. The citizen must see the new total before paying.
        if (quote.Total != expectedTotal)
            throw new BusinessException("El importe ha cambiado. Revisa el nuevo total antes de pagar.");

        bill.Payments.Add(new Payment { Principal = quote.Principal, Surcharge = quote.Surcharge, PaidAt = clock.UtcNow });
        bill.Status = BillStatus.Paid;
        await db.SaveChangesAsync();
        return ToDto(bill);
    }

    private async Task<Bill> LoadAsync(Actor actor, int id)
    {
        var bill = await db.Bills.Include(b => b.Citizen).Include(b => b.Payments).FirstOrDefaultAsync(b => b.Id == id);
        if (bill is null || (!actor.IsStaff && bill.CitizenId != actor.Id))
            throw new NotFoundException("Recibo no encontrado.");
        return bill;
    }

    private DebtQuote QuoteFor(Bill bill) => SurchargeCalculator.Quote(
        bill.Amount, DateOnly.FromDateTime(bill.DueDate), ToDate(bill.EnforcementNotifiedOn), clock.Today);

    private static DateOnly? ToDate(DateTime? value) => value is null ? null : DateOnly.FromDateTime(value.Value);

    private BillDto ToDto(Bill b) => new(
        b.Id, b.BillNumber, b.Citizen.FullName, b.Concept, b.FiscalYear, b.Amount,
        DateOnly.FromDateTime(b.DueDate), ToDate(b.EnforcementNotifiedOn), b.Status,
        b.Status == BillStatus.Pending ? QuoteFor(b) : null,
        b.Payments.OrderBy(p => p.PaidAt)
            .Select(p => new PaymentDto(p.Id, p.Principal, p.Surcharge, p.Total, p.PaidAt)).ToList());
}
