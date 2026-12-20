using TributaFlow.Api.Domain;

namespace TributaFlow.Api.Services;

public record ClaimListItem(
    int Id, string Number, string Subject, string Citizen, string BillNumber,
    ClaimStatus Status, ClaimCategory? Category, string? AssignedTo, DateTime CreatedAt);

public record DocumentDto(int Id, DocumentType DocType, string FileName, DateTime UploadedAt);

public record HistoryDto(string Action, string Actor, ClaimStatus? FromStatus, ClaimStatus ToStatus, string? Detail, DateTime CreatedAt);

public record AiActionDto(
    int Id, string Engine, ClaimCategory Category, Recommendation Recommendation, string Reason, string Draft,
    string[] ToolsUsed, AiDecision Decision, string? DecidedBy, DateTime? DecidedAt, DateTime CreatedAt);

public record ClaimDto(
    int Id, string Number, string Subject, string Body, string Citizen, int BillId, string BillNumber, string Concept,
    ClaimStatus Status, ClaimCategory? Category, int? AssignedToId, string? AssignedTo, int? SentById, string? Reply,
    decimal? RefundAmount, DateTime CreatedAt, DocumentType[] MissingDocuments,
    List<DocumentDto> Documents, List<HistoryDto> History, List<AiActionDto> AiActions);

public static class ClaimMapper
{
    /// <summary>Citizens see changes of status and their own actions.</summary>
    private static bool IsPublicStep(ClaimHistory h) => h.FromStatus != h.ToStatus && !h.Action.Contains("asistente");

    public static ClaimListItem ToListItem(Claim c) => new(
        c.Id, c.Number, c.Subject, c.Citizen.FullName, c.Bill.BillNumber, c.Status, c.Category, c.AssignedTo?.FullName, c.CreatedAt);

    /// <summary>The citizen sees the steps of the case, but not internal notes, staff names or AI proposals.</summary>
    public static ClaimDto ToDto(Claim c, Actor actor) => new(
        c.Id, c.Number, c.Subject, c.Body, c.Citizen.FullName, c.BillId, c.Bill.BillNumber, c.Bill.Concept,
        c.Status, c.Category, actor.IsStaff ? c.AssignedToId : null, actor.IsStaff ? c.AssignedTo?.FullName : null,
        actor.IsStaff ? c.SentById : null, c.Reply, c.RefundAmount, c.CreatedAt,
        c.Category is null ? [] : ClaimRules.MissingDocuments(c.Category.Value, c.Documents.Select(d => d.DocType)),
        c.Documents.OrderBy(d => d.Id).Select(d => new DocumentDto(d.Id, d.DocType, d.FileName, d.UploadedAt)).ToList(),
        c.History.Where(h => actor.IsStaff || IsPublicStep(h)).OrderBy(h => h.Id).Select(h => new HistoryDto(
            h.Action, actor.IsStaff || h.UserId == actor.Id ? h.User.FullName : "Ayuntamiento",
            h.FromStatus, h.ToStatus, actor.IsStaff ? h.Detail : null, h.CreatedAt)).ToList(),
        !actor.IsStaff ? [] : c.AiActions.OrderByDescending(a => a.Id).Select(a => new AiActionDto(
            a.Id, a.Engine, a.Category, a.Recommendation, a.Reason, a.Draft, a.ToolsUsed.Split(", "),
            a.Decision, a.DecidedBy?.FullName, a.DecidedAt, a.CreatedAt)).ToList());
}
