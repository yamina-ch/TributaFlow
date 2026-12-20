using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TributaFlow.Api.Domain;
using TributaFlow.Api.Services;

namespace TributaFlow.Api.Controllers;

public record CreateClaimRequest(int BillId, [MaxLength(200)] string Subject, [MaxLength(2000)] string Body);
public record ClassifyRequest(ClaimCategory Category);
public record ReplyRequest([MaxLength(2000)] string Reply);
public record ApproveRequest([MaxLength(2000)] string? Reply);
public record DecisionRequest(bool Approve, [MaxLength(2000)] string? Draft);

[ApiController, Route("api/claims")]
public class ClaimsController(ClaimService claims, AiService ai) : ControllerBase
{
    private const string Staff = nameof(Role.Agent) + "," + nameof(Role.Supervisor);
    private Actor Me => Actor.From(User);

    [HttpGet]
    public Task<Page<ClaimListItem>> List(ClaimStatus? status, bool mine = false, int page = 1, int pageSize = 20) =>
        claims.ListAsync(Me, status, mine, page, pageSize);

    [HttpGet("{id:int}")]
    public Task<ClaimDto> Get(int id) => claims.GetAsync(Me, id);

    [HttpPost, Authorize(Roles = nameof(Role.Citizen))]
    public async Task<ActionResult<ClaimDto>> Create(CreateClaimRequest request)
    {
        var claim = await claims.CreateAsync(Me, request.BillId, request.Subject, request.Body);
        return CreatedAtAction(nameof(Get), new { id = claim.Id }, claim);
    }

    [HttpPost("{id:int}/assign"), Authorize(Roles = Staff)]
    public Task<ClaimDto> Assign(int id) => claims.AssignToMeAsync(Me, id);

    [HttpPost("{id:int}/classify"), Authorize(Roles = Staff)]
    public Task<ClaimDto> Classify(int id, ClassifyRequest request) => claims.ClassifyAsync(Me, id, request.Category);

    [HttpPost("{id:int}/request-documents"), Authorize(Roles = Staff)]
    public Task<ClaimDto> RequestDocuments(int id, ReplyRequest request) => claims.RequestDocumentsAsync(Me, id, request.Reply);

    [HttpPost("{id:int}/send-to-supervisor"), Authorize(Roles = Staff)]
    public Task<ClaimDto> SendToSupervisor(int id, ReplyRequest request) => claims.SendToSupervisorAsync(Me, id, request.Reply);

    [HttpPost("{id:int}/approve"), Authorize(Roles = nameof(Role.Supervisor))]
    public Task<ClaimDto> Approve(int id, ApproveRequest request) => claims.ApproveAsync(Me, id, request.Reply);

    [HttpPost("{id:int}/reject"), Authorize(Roles = Staff)]
    public Task<ClaimDto> Reject(int id, ReplyRequest request) => claims.RejectAsync(Me, id, request.Reply);

    [HttpPost("{id:int}/close"), Authorize(Roles = Staff)]
    public Task<ClaimDto> Close(int id) => claims.CloseAsync(Me, id);

    [HttpPost("{id:int}/documents"), Authorize(Roles = nameof(Role.Citizen)), RequestSizeLimit(FileRules.MaxBytes + 10_000)]
    public async Task<ClaimDto> Upload(int id, [FromForm] DocumentType docType, IFormFile file)
    {
        using var memory = new MemoryStream();
        await file.CopyToAsync(memory);
        return await claims.AddDocumentAsync(Me, id, docType, file.FileName, memory.ToArray());
    }

    [HttpGet("{id:int}/documents/{documentId:int}")]
    public async Task<IActionResult> Download(int id, int documentId)
    {
        var (name, type, content) = await claims.GetDocumentAsync(Me, id, documentId);
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(content, type, name);
    }

    [HttpPost("{id:int}/ai/analyze"), Authorize(Roles = Staff)]
    public Task<ClaimDto> Analyze(int id, CancellationToken ct) => ai.AnalyzeAsync(Me, id, ct);

    [HttpPost("{id:int}/ai/{actionId:int}/decision"), Authorize(Roles = Staff)]
    public Task<ClaimDto> Decide(int id, int actionId, DecisionRequest request) =>
        ai.DecideAsync(Me, id, actionId, request.Approve, request.Draft);
}
