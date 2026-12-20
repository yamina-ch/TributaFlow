namespace TributaFlow.Api.Domain;

public enum DebtPhase { Voluntary, Executive, ReducedEnforcement, OrdinaryEnforcement }

public record DebtQuote(DebtPhase Phase, decimal Rate, decimal Principal, decimal Surcharge, DateOnly? PhaseEndsOn)
{
    public decimal Total => Principal + Surcharge;
}

/// <summary>
/// Surcharges of the executive period (Ley General Tributaria, art. 28):
/// 5% before the enforcement order is notified, 10% inside the art. 62.5 deadline, 20% after it.
/// Simplified: late-payment interest and public holidays are not included.
/// </summary>
public static class SurchargeCalculator
{
    public static DebtQuote Quote(decimal principal, DateOnly dueDate, DateOnly? notifiedOn, DateOnly today)
    {
        if (principal <= 0) throw new ArgumentOutOfRangeException(nameof(principal));

        if (today <= dueDate)
            return Build(DebtPhase.Voluntary, 0m, principal, dueDate);

        if (notifiedOn is null || today < notifiedOn)
            return Build(DebtPhase.Executive, 0.05m, principal, null);

        var deadline = ReducedDeadline(notifiedOn.Value);
        return today <= deadline
            ? Build(DebtPhase.ReducedEnforcement, 0.10m, principal, deadline)
            : Build(DebtPhase.OrdinaryEnforcement, 0.20m, principal, null);
    }

    /// <summary>
    /// Art. 62.5: notified on days 1-15, pay until day 20 of that month;
    /// notified from day 16, pay until day 5 of the next month. Weekends move to Monday.
    /// </summary>
    public static DateOnly ReducedDeadline(DateOnly notifiedOn)
    {
        var firstOfMonth = new DateOnly(notifiedOn.Year, notifiedOn.Month, 1);
        var deadline = notifiedOn.Day <= 15 ? firstOfMonth.AddDays(19) : firstOfMonth.AddMonths(1).AddDays(4);
        return deadline.DayOfWeek switch
        {
            DayOfWeek.Saturday => deadline.AddDays(2),
            DayOfWeek.Sunday => deadline.AddDays(1),
            _ => deadline
        };
    }

    private static DebtQuote Build(DebtPhase phase, decimal rate, decimal principal, DateOnly? endsOn) =>
        new(phase, rate, principal, Math.Round(principal * rate, 2, MidpointRounding.AwayFromZero), endsOn);
}
