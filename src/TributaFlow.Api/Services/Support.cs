using System.Security.Claims;
using TributaFlow.Api.Domain;

namespace TributaFlow.Api.Services;

/// <summary>Time comes from here, so tests can choose "today".</summary>
public class Clock(TimeProvider time)
{
    private static readonly TimeZoneInfo Madrid = TimeZoneInfo.FindSystemTimeZoneById("Europe/Madrid");
    public DateTime UtcNow => time.GetUtcNow().UtcDateTime;
    public DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(UtcNow, Madrid));
}

/// <summary>The person who makes the request.</summary>
public record Actor(int Id, Role Role)
{
    public bool IsStaff => Role is Role.Agent or Role.Supervisor;

    public static Actor From(ClaimsPrincipal user) => new(
        int.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!),
        Enum.Parse<Role>(user.FindFirstValue(ClaimTypes.Role)!));
}

public record Page<T>(IReadOnlyList<T> Items, int Total, int PageNumber, int PageSize);
