using TributaFlow.Api.Agent;
using TributaFlow.Api.Data;
using TributaFlow.Api.Domain;

namespace TributaFlow.Api.Services;

/// <summary>Human in the loop: the agent proposes, a person decides, and everything is saved.</summary>
public class AiService(AppDb db, ClaimService claims, IClaimAgent agent, Clock clock)
{
    public async Task<ClaimDto> AnalyzeAsync(Actor actor, int claimId, CancellationToken ct)
    {
        var claim = await claims.LoadAsync(actor, claimId);
        claims.RequireInReview(claim, actor);

        var tools = new ClaimTools(claim);
        var proposal = Guardrail(await agent.AnalyzeAsync(claim.Subject, claim.Body, tools, ct), tools);

        // A new proposal replaces the one that was still waiting.
        foreach (var old in claim.AiActions.Where(a => a.Decision == AiDecision.Pending))
        {
            old.Decision = AiDecision.Rejected;
            old.DecidedAt = clock.UtcNow;
        }

        claim.AiActions.Add(new AiAction
        {
            Engine = agent.Name, Category = proposal.Category, Recommendation = proposal.Recommendation,
            Reason = Cut(proposal.Reason, 1000), Draft = Cut(proposal.Draft, 2000),
            ToolsUsed = tools.Used.Count == 0 ? "-" : string.Join(", ", tools.Used),
            CreatedAt = clock.UtcNow
        });
        claims.AddHistory(claim, actor, "Análisis del asistente", agent.Name);
        await db.SaveChangesAsync();
        return await claims.GetAsync(actor, claimId);
    }

    public async Task<ClaimDto> DecideAsync(Actor actor, int claimId, int actionId, bool approve, string? editedDraft)
    {
        var claim = await claims.LoadAsync(actor, claimId);
        claims.RequireInReview(claim, actor);
        var action = claim.AiActions.FirstOrDefault(a => a.Id == actionId) ?? throw new NotFoundException("Propuesta no encontrada.");
        if (action.Decision != AiDecision.Pending) throw new BusinessException("Esta propuesta ya tiene una decisión.");

        action.Decision = approve ? AiDecision.Approved : AiDecision.Rejected;
        action.DecidedById = actor.Id;
        action.DecidedAt = clock.UtcNow;
        claims.AddHistory(claim, actor, approve ? "Propuesta del asistente aprobada" : "Propuesta del asistente rechazada", null);

        if (approve)
        {
            var reply = string.IsNullOrWhiteSpace(editedDraft) ? action.Draft : editedDraft;
            claims.Classify(claim, actor, action.Category);
            switch (action.Recommendation)
            {
                case Recommendation.RequestDocuments: claims.RequestDocuments(claim, actor, reply); break;
                case Recommendation.SendToSupervisor: claims.SendToSupervisor(claim, actor, reply); break;
                case Recommendation.Reject: claims.Reject(claim, actor, reply); break;
                case Recommendation.ManualReview: break; // only the category changes
            }
        }

        await db.SaveChangesAsync();
        return await claims.GetAsync(actor, claimId);
    }

    /// <summary>The model may be wrong about documents. The code has the last word.</summary>
    private static AgentProposal Guardrail(AgentProposal proposal, ClaimTools tools)
    {
        var missing = tools.MissingDocuments(proposal.Category);
        var recommendation = proposal.Recommendation;
        if (missing.Length > 0 && recommendation != Recommendation.ManualReview) recommendation = Recommendation.RequestDocuments;
        if (missing.Length == 0 && recommendation == Recommendation.RequestDocuments) recommendation = Recommendation.ManualReview;
        if (recommendation == proposal.Recommendation) return proposal;

        return proposal with
        {
            Recommendation = recommendation,
            Reason = "Corregido por las reglas de documentación. " + proposal.Reason,
            Draft = Drafts.For(proposal.Category, recommendation, missing)
        };
    }

    private static string Cut(string text, int max) =>
        string.IsNullOrWhiteSpace(text) ? "-" : text.Length <= max ? text : text[..max];
}
