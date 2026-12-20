using TributaFlow.Api.Domain;

namespace TributaFlow.Api.Agent;

public record AgentProposal(ClaimCategory Category, Recommendation Recommendation, string Reason, string Draft);

public interface IClaimAgent
{
    string Name { get; }
    Task<AgentProposal> AnalyzeAsync(string subject, string body, ClaimTools tools, CancellationToken ct);
}

/// <summary>
/// The only things the agent can see. All tools are read-only and tied to ONE claim:
/// the model cannot ask for another citizen's data, because no tool accepts an id.
/// </summary>
public class ClaimTools(Claim claim)
{
    private readonly List<string> _used = [];
    public IReadOnlyCollection<string> Used => _used.Distinct().ToList();

    public object GetBill()
    {
        _used.Add("get_bill");
        return new
        {
            claim.Bill.Concept, claim.Bill.FiscalYear, claim.Bill.Amount,
            DueDate = claim.Bill.DueDate.ToString("yyyy-MM-dd"), Status = claim.Bill.Status.ToString()
        };
    }

    public IReadOnlyList<PaymentFact> GetPayments()
    {
        _used.Add("get_payments");
        return claim.Bill.Payments.OrderBy(p => p.PaidAt).Select(p => new PaymentFact(p.PaidAt.ToString("yyyy-MM-dd"), p.Total)).ToList();
    }

    public DocumentFacts GetDocuments()
    {
        _used.Add("get_documents");
        return new(
            claim.Documents.Select(d => d.DocType.ToString()).ToArray(),
            Enum.GetValues<ClaimCategory>().ToDictionary(
                c => c.ToString(), c => ClaimRules.RequiredDocuments(c).Select(d => d.ToString()).ToArray()));
    }

    public DocumentType[] MissingDocuments(ClaimCategory category) =>
        ClaimRules.MissingDocuments(category, claim.Documents.Select(d => d.DocType));
}

public record PaymentFact(string Date, decimal Total);
public record DocumentFacts(string[] Uploaded, Dictionary<string, string[]> RequiredByCategory);
