namespace TributaFlow.Api.Domain;

/// <summary>Pure business rules. No database and no HTTP here, so they are very easy to test.</summary>
public static class ClaimRules
{
    private static readonly Dictionary<ClaimStatus, ClaimStatus[]> Allowed = new()
    {
        [ClaimStatus.Pending] = [ClaimStatus.InReview],
        [ClaimStatus.InReview] = [ClaimStatus.MissingDocuments, ClaimStatus.PendingSupervisor, ClaimStatus.Rejected],
        [ClaimStatus.MissingDocuments] = [ClaimStatus.InReview],
        [ClaimStatus.PendingSupervisor] = [ClaimStatus.Approved, ClaimStatus.Rejected],
        [ClaimStatus.Approved] = [ClaimStatus.Closed],
        [ClaimStatus.Rejected] = [ClaimStatus.Closed],
        [ClaimStatus.Closed] = []
    };

    public static bool CanMove(ClaimStatus from, ClaimStatus to) => Allowed[from].Contains(to);

    public static DocumentType[] RequiredDocuments(ClaimCategory category) => category switch
    {
        ClaimCategory.DuplicatePayment => [DocumentType.PaymentReceipt],
        ClaimCategory.NotOwner => [DocumentType.PropertyDeed],
        ClaimCategory.WrongAmount => [DocumentType.CadastralCertificate],
        ClaimCategory.WrongData => [DocumentType.IdDocument],
        _ => []
    };

    public static DocumentType[] MissingDocuments(ClaimCategory category, IEnumerable<DocumentType> uploaded) =>
        RequiredDocuments(category).Except(uploaded).ToArray();

    /// <summary>
    /// Money the town hall owes back. Earlier refunds on the same bill are subtracted,
    /// so the same payment can never be refunded twice.
    /// </summary>
    public static decimal Refund(ClaimCategory category, IReadOnlyCollection<Payment> payments, decimal alreadyRefunded)
    {
        var paid = payments.Sum(p => p.Total);
        var owed = category switch
        {
            ClaimCategory.DuplicatePayment => payments.OrderBy(p => p.PaidAt).Select(p => p.Total).FirstOrDefault(),
            ClaimCategory.NotOwner => 0m,
            _ => paid
        };
        return Math.Max(0m, paid - owed - alreadyRefunded);
    }
}
