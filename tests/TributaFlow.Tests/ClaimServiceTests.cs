using TributaFlow.Api.Domain;
using Xunit;

namespace TributaFlow.Tests;

public class ClaimServiceTests : IDisposable
{
    private readonly TestApp _app = new();
    public void Dispose() => _app.Dispose();

    [Fact]
    public async Task FullCase_FromReviewToRefundToClosed()
    {
        var id = await _app.DuplicateClaimAtSupervisorAsync();
        var approved = await _app.Claims.ApproveAsync(_app.Tomas, id);
        Assert.Equal(ClaimStatus.Approved, approved.Status);
        Assert.Equal(73.15m, approved.RefundAmount);
        Assert.Contains("73,15 €.", approved.Reply);

        var closed = await _app.Claims.CloseAsync(_app.Nora, id);
        Assert.Equal(ClaimStatus.Closed, closed.Status);
        Assert.Equal("Expediente cerrado", closed.History[^1].Action);
    }

    [Fact]
    public async Task SamePayment_CannotBeRefundedTwice()
    {
        var id = await _app.DuplicateClaimAtSupervisorAsync();
        var first = await _app.Claims.ApproveAsync(_app.Tomas, id);

        var second = await _app.Claims.CreateAsync(_app.Lucia, first.BillId, "Otra vez", "Pagué dos veces");
        await _app.Claims.AddDocumentAsync(_app.Lucia, second.Id, DocumentType.PaymentReceipt, "r.pdf", TestApp.Pdf);
        await _app.Claims.AssignToMeAsync(_app.Nora, second.Id);
        await _app.Claims.ClassifyAsync(_app.Nora, second.Id, ClaimCategory.DuplicatePayment);
        await _app.Claims.SendToSupervisorAsync(_app.Nora, second.Id, "Revisión");

        await Assert.ThrowsAsync<BusinessException>(() => _app.Claims.ApproveAsync(_app.Tomas, second.Id));
    }

    [Fact]
    public async Task Agent_CannotApprove()
    {
        var id = await _app.DuplicateClaimAtSupervisorAsync();
        await Assert.ThrowsAsync<ForbiddenException>(() => _app.Claims.ApproveAsync(_app.Nora, id));
    }

    [Fact]
    public async Task Supervisor_CannotApproveTheirOwnCase()
    {
        var id = _app.ClaimIdOf(_app.Lucia);
        await _app.Claims.AddDocumentAsync(_app.Lucia, id, DocumentType.PaymentReceipt, "r.pdf", TestApp.Pdf);
        await _app.Claims.AssignToMeAsync(_app.Tomas, id);
        await _app.Claims.ClassifyAsync(_app.Tomas, id, ClaimCategory.DuplicatePayment);
        await _app.Claims.SendToSupervisorAsync(_app.Tomas, id, "Revisión");
        await Assert.ThrowsAsync<ForbiddenException>(() => _app.Claims.ApproveAsync(_app.Tomas, id));
    }

    [Fact]
    public async Task SendToSupervisor_WithoutDocuments_Fails()
    {
        var id = _app.ClaimIdOf(_app.Lucia);
        await _app.Claims.AssignToMeAsync(_app.Nora, id);
        await _app.Claims.ClassifyAsync(_app.Nora, id, ClaimCategory.DuplicatePayment);
        await Assert.ThrowsAsync<BusinessException>(() => _app.Claims.SendToSupervisorAsync(_app.Nora, id, "Hola"));
    }

    [Fact]
    public async Task UploadingTheMissingDocument_ReturnsTheCaseToReview()
    {
        var id = _app.ClaimIdOf(_app.Lucia);
        await _app.Claims.AssignToMeAsync(_app.Nora, id);
        await _app.Claims.ClassifyAsync(_app.Nora, id, ClaimCategory.DuplicatePayment);
        await _app.Claims.RequestDocumentsAsync(_app.Nora, id, "Falta el justificante.");

        var wrong = await _app.Claims.AddDocumentAsync(_app.Lucia, id, DocumentType.IdDocument, "dni.pdf", TestApp.Pdf);
        Assert.Equal(ClaimStatus.MissingDocuments, wrong.Status);
        var right = await _app.Claims.AddDocumentAsync(_app.Lucia, id, DocumentType.PaymentReceipt, "r.pdf", TestApp.Pdf);
        Assert.Equal(ClaimStatus.InReview, right.Status);
    }

    [Fact]
    public async Task Citizen_CannotSeeAnotherCitizensClaim() =>
        await Assert.ThrowsAsync<NotFoundException>(() => _app.Claims.GetAsync(_app.Marc, _app.ClaimIdOf(_app.Lucia)));

    [Fact]
    public async Task Agent_CannotWorkOnACaseAssignedToAnotherAgent()
    {
        var id = _app.ClaimIdOf(_app.Lucia);
        await _app.Claims.AssignToMeAsync(_app.Nora, id);
        await Assert.ThrowsAsync<ForbiddenException>(() => _app.Claims.ClassifyAsync(_app.Ivan, id, ClaimCategory.Other));
    }

    [Fact]
    public async Task ASecondOpenClaimForTheSameBill_IsNotAllowed()
    {
        var claim = await _app.Claims.GetAsync(_app.Lucia, _app.ClaimIdOf(_app.Lucia));
        await Assert.ThrowsAsync<BusinessException>(() => _app.Claims.CreateAsync(_app.Lucia, claim.BillId, "Hola", "Otra"));
    }

    [Fact]
    public async Task FakePdf_IsRejected() =>
        await Assert.ThrowsAsync<BusinessException>(() => _app.Claims.AddDocumentAsync(
            _app.Lucia, _app.ClaimIdOf(_app.Lucia), DocumentType.PaymentReceipt, "virus.pdf", "MZ not a pdf"u8.ToArray()));

    [Fact]
    public async Task Citizen_DoesNotSeeInternalInformation()
    {
        var id = _app.ClaimIdOf(_app.Lucia);
        await _app.Claims.AssignToMeAsync(_app.Nora, id);
        await _app.Ai.AnalyzeAsync(_app.Nora, id, default);

        var seen = await _app.Claims.GetAsync(_app.Lucia, id);
        Assert.Empty(seen.AiActions);
        Assert.Null(seen.AssignedTo);
        Assert.DoesNotContain(seen.History, h => h.Action.Contains("asistente"));
        Assert.DoesNotContain(seen.History, h => h.Actor == "Nora Vidal" || h.Detail != null);
    }
}
