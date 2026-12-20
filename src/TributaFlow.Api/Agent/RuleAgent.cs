using System.Globalization;
using System.Text;
using TributaFlow.Api.Domain;

namespace TributaFlow.Api.Agent;

/// <summary>Free engine without internet. It is not an AI model: it looks for key words and checks facts.</summary>
public class RuleAgent : IClaimAgent
{
    private static readonly (ClaimCategory Category, string[] Words)[] Keywords =
    [
        (ClaimCategory.DuplicatePayment, ["dos veces", "duplicad", "doble", "segundo pago", "cobrado otra vez", "ya pague"]),
        (ClaimCategory.NotOwner, ["vendi", "propietari", "ya no es mi", "titular", "no soy el dueno", "no soy la duena"]),
        (ClaimCategory.WrongAmount, ["importe", "demasiado", "valor catastral", "metros", "muy caro", "mal calculad"]),
        (ClaimCategory.WrongData, ["direccion", "apellido", "mi nombre", "dni", "datos", "telefono"])
    ];

    public string Name => "Reglas (sin IA)";

    public Task<AgentProposal> AnalyzeAsync(string subject, string body, ClaimTools tools, CancellationToken ct)
    {
        var category = Classify($"{subject} {body}");
        tools.GetBill();
        tools.GetDocuments();
        var missing = tools.MissingDocuments(category);

        var (recommendation, reason) = category switch
        {
            ClaimCategory.Other => (Recommendation.ManualReview, "El texto no encaja en ninguna categoría conocida."),
            _ when missing.Length > 0 =>
                (Recommendation.RequestDocuments, $"Falta: {string.Join(", ", missing.Select(Drafts.Label))}."),
            ClaimCategory.DuplicatePayment when tools.GetPayments().Count < 2 =>
                (Recommendation.Reject, "El recibo tiene menos de dos pagos registrados."),
            ClaimCategory.DuplicatePayment =>
                (Recommendation.SendToSupervisor, $"Hay {tools.GetPayments().Count} pagos registrados y está el justificante."),
            _ => (Recommendation.SendToSupervisor, "La documentación obligatoria está completa.")
        };
        return Task.FromResult(new AgentProposal(category, recommendation, reason, Drafts.For(category, recommendation, missing)));
    }

    public static ClaimCategory Classify(string text)
    {
        var plain = RemoveAccents(text.ToLowerInvariant());
        var best = Keywords.Select(k => (k.Category, Hits: k.Words.Count(plain.Contains))).MaxBy(x => x.Hits);
        return best.Hits == 0 ? ClaimCategory.Other : best.Category;
    }

    private static string RemoveAccents(string text) => string.Concat(
        text.Normalize(NormalizationForm.FormD).Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark));
}
