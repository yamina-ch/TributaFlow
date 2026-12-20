using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TributaFlow.Api.Data;
using TributaFlow.Api.Domain;
using TributaFlow.Api.Services;

namespace TributaFlow.Api.Controllers;

public record PhaseTotal(DebtPhase Phase, int Bills, decimal Principal, decimal Surcharge);
public record StatsDto(List<PhaseTotal> Debt, Dictionary<ClaimStatus, int> Claims, int AiApproved, int AiRejected, int NotNotified);

[ApiController, Route("api/stats"), Authorize(Roles = nameof(Role.Supervisor))]
public class StatsController(AppDb db, Clock clock) : ControllerBase
{
    [HttpGet]
    public async Task<StatsDto> Get()
    {
        var today = clock.Today;
        var pending = await db.Bills.AsNoTracking().Where(b => b.Status == BillStatus.Pending).ToListAsync();
        var quotes = pending.Select(b => SurchargeCalculator.Quote(b.Amount, DateOnly.FromDateTime(b.DueDate),
            b.EnforcementNotifiedOn is { } n ? DateOnly.FromDateTime(n) : null, today)).ToList();
        var statuses = await db.Claims.AsNoTracking().Select(c => c.Status).ToListAsync();

        return new(
            Enum.GetValues<DebtPhase>().Select(p =>
            {
                var group = quotes.Where(q => q.Phase == p).ToList();
                return new PhaseTotal(p, group.Count, group.Sum(q => q.Principal), group.Sum(q => q.Surcharge));
            }).ToList(),
            Enum.GetValues<ClaimStatus>().ToDictionary(s => s, s => statuses.Count(x => x == s)),
            await db.AiActions.CountAsync(a => a.Decision == AiDecision.Approved),
            await db.AiActions.CountAsync(a => a.Decision == AiDecision.Rejected && a.DecidedById != null),
            quotes.Count(q => q.Phase == DebtPhase.Executive));
    }
}
