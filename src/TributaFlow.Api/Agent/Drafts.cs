using TributaFlow.Api.Domain;

namespace TributaFlow.Api.Agent;

/// <summary>Safe reply templates. They never promise money.</summary>
public static class Drafts
{
    public static string For(ClaimCategory category, Recommendation recommendation, DocumentType[] missing)
    {
        var middle = recommendation switch
        {
            Recommendation.RequestDocuments =>
                $"Para continuar necesitamos este documento: {string.Join(", ", missing.Select(Label))}. Puedes añadirlo en la página de tu reclamación.",
            Recommendation.SendToSupervisor =>
                "Hemos revisado tu documentación y un supervisor tomará la decisión final.",
            Recommendation.Reject when category == ClaimCategory.DuplicatePayment =>
                "Hemos revisado los pagos de este recibo y solo aparece uno. Por eso no podemos hacer una devolución.",
            Recommendation.Reject =>
                "Hemos revisado tu caso y no podemos aceptar la reclamación.",
            _ => "Una persona de nuestro equipo está revisando tu caso."
        };
        return $"Hola:\n\nGracias por escribirnos. {middle}\n\nUn saludo,\nOficina de Tributos de Vallmar";
    }

    /// <summary>Written by the code after a supervisor approves, with the amount the code calculated.</summary>
    public static string Approved(decimal refund)
    {
        var money = refund > 0 ? $" Te devolveremos {refund:0.00} €.".Replace(".", ",").Replace(" €,", " €.") : "";
        return $"Hola:\n\nHemos aprobado tu reclamación.{money}\n\nUn saludo,\nOficina de Tributos de Vallmar";
    }

    public static string Label(DocumentType type) => type switch
    {
        DocumentType.PaymentReceipt => "justificante de pago",
        DocumentType.PropertyDeed => "escritura o contrato de venta",
        DocumentType.CadastralCertificate => "certificado catastral",
        DocumentType.IdDocument => "documento de identidad",
        _ => "otro documento"
    };
}
