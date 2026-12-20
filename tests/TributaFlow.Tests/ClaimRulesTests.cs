using TributaFlow.Api.Domain;
using Xunit;

namespace TributaFlow.Tests;

public class ClaimRulesTests
{
    [Fact]
    public void ClosedClaim_CannotMoveToAnyStatus() =>
        Assert.All(Enum.GetValues<ClaimStatus>(), to => Assert.False(ClaimRules.CanMove(ClaimStatus.Closed, to)));

    [Fact]
    public void Agent_CannotSkipTheSupervisor() =>
        Assert.False(ClaimRules.CanMove(ClaimStatus.InReview, ClaimStatus.Approved));

    [Fact]
    public void MissingDocuments_AreCalculatedFromTheCategory()
    {
        var missing = ClaimRules.MissingDocuments(ClaimCategory.DuplicatePayment, [DocumentType.IdDocument]);
        Assert.Equal(DocumentType.PaymentReceipt, Assert.Single(missing));
        Assert.Empty(ClaimRules.MissingDocuments(ClaimCategory.DuplicatePayment, [DocumentType.PaymentReceipt]));
    }

    [Fact]
    public void Refund_ReturnsOnlyTheExtraPayment_AndOnlyOnce()
    {
        Payment[] payments =
        [
            new() { Principal = 100m, Surcharge = 5m, PaidAt = new(2026, 1, 1) },
            new() { Principal = 100m, Surcharge = 10m, PaidAt = new(2026, 1, 2) }
        ];
        Assert.Equal(110m, ClaimRules.Refund(ClaimCategory.DuplicatePayment, payments, 0m));
        Assert.Equal(0m, ClaimRules.Refund(ClaimCategory.DuplicatePayment, payments, 110m));
        Assert.Equal(215m, ClaimRules.Refund(ClaimCategory.NotOwner, payments, 0m));
        Assert.Equal(0m, ClaimRules.Refund(ClaimCategory.WrongData, payments, 0m));
    }
}
