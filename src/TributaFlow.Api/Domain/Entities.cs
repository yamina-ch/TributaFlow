namespace TributaFlow.Api.Domain;

/// <summary>Entities with a version number: two people cannot overwrite each other's changes.</summary>
public interface IVersioned { int Version { get; set; } }

public class User
{
    public int Id { get; set; }
    public required string Email { get; set; }
    public required string FullName { get; set; }
    public string PasswordHash { get; set; } = "-";
    public Role Role { get; set; }
}

public class Bill : IVersioned
{
    public int Id { get; set; }
    public required string BillNumber { get; set; }
    public int CitizenId { get; set; }
    public User Citizen { get; set; } = null!;
    public required string Concept { get; set; }
    public int FiscalYear { get; set; }
    public decimal Amount { get; set; }
    /// <summary>Last day of the voluntary payment period.</summary>
    public DateTime DueDate { get; set; }
    /// <summary>Day the citizen was notified of the enforcement order (providencia de apremio).</summary>
    public DateTime? EnforcementNotifiedOn { get; set; }
    public BillStatus Status { get; set; }
    public int Version { get; set; }
    public List<Payment> Payments { get; set; } = [];
}

public class Payment
{
    public int Id { get; set; }
    public int BillId { get; set; }
    public Bill Bill { get; set; } = null!;
    public decimal Principal { get; set; }
    public decimal Surcharge { get; set; }
    public DateTime PaidAt { get; set; }
    public decimal Total => Principal + Surcharge;
}

public class Claim : IVersioned
{
    public int Id { get; set; }
    public int BillId { get; set; }
    public Bill Bill { get; set; } = null!;
    public int CitizenId { get; set; }
    public User Citizen { get; set; } = null!;
    public required string Subject { get; set; }
    public required string Body { get; set; }
    public ClaimStatus Status { get; set; }
    public ClaimCategory? Category { get; set; }
    public int? AssignedToId { get; set; }
    public User? AssignedTo { get; set; }
    /// <summary>Who sent the case to a supervisor. That person cannot also approve it.</summary>
    public int? SentById { get; set; }
    public string? Reply { get; set; }
    public decimal? RefundAmount { get; set; }
    public DateTime CreatedAt { get; set; }
    public int Version { get; set; }
    public List<ClaimDocument> Documents { get; set; } = [];
    public List<ClaimHistory> History { get; set; } = [];
    public List<AiAction> AiActions { get; set; } = [];
    public string Number => $"REC-{CreatedAt.Year}-{Id:D5}";
}

public class ClaimDocument
{
    public int Id { get; set; }
    public int ClaimId { get; set; }
    public Claim Claim { get; set; } = null!;
    public DocumentType DocType { get; set; }
    public required string FileName { get; set; }
    public required string ContentType { get; set; }
    public DateTime UploadedAt { get; set; }
}

/// <summary>The file itself lives in its own table, so lists never load the bytes.</summary>
public class DocumentFile
{
    public int Id { get; set; }
    public int DocumentId { get; set; }
    public ClaimDocument Document { get; set; } = null!;
    public required byte[] Content { get; set; }
}

public class ClaimHistory
{
    public int Id { get; set; }
    public int ClaimId { get; set; }
    public Claim Claim { get; set; } = null!;
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    public required string Action { get; set; }
    public ClaimStatus? FromStatus { get; set; }
    public ClaimStatus ToStatus { get; set; }
    public string? Detail { get; set; }
    public DateTime CreatedAt { get; set; }
}

/// <summary>Everything the AI proposed, and what a person decided about it.</summary>
public class AiAction
{
    public int Id { get; set; }
    public int ClaimId { get; set; }
    public Claim Claim { get; set; } = null!;
    public required string Engine { get; set; }
    public ClaimCategory Category { get; set; }
    public Recommendation Recommendation { get; set; }
    public required string Reason { get; set; }
    public required string Draft { get; set; }
    public required string ToolsUsed { get; set; }
    public AiDecision Decision { get; set; }
    public int? DecidedById { get; set; }
    public User? DecidedBy { get; set; }
    public DateTime? DecidedAt { get; set; }
    public DateTime CreatedAt { get; set; }
}
