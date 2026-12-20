using Microsoft.EntityFrameworkCore;
using TributaFlow.Api.Agent;
using TributaFlow.Api.Data;
using TributaFlow.Api.Domain;

namespace TributaFlow.Api.Services;

/// <summary>All changes to a claim go through this class. Screens and the AI use the same rules.</summary>
public class ClaimService(AppDb db, Clock clock)
{
    public async Task<Page<ClaimListItem>> ListAsync(Actor actor, ClaimStatus? status, bool mine, int page, int pageSize)
    {
        (page, pageSize) = (Math.Max(1, page), Math.Clamp(pageSize, 1, 100));
        var query = db.Claims.AsNoTracking();
        if (!actor.IsStaff) query = query.Where(c => c.CitizenId == actor.Id);
        else if (mine) query = query.Where(c => c.AssignedToId == actor.Id);
        if (status is not null) query = query.Where(c => c.Status == status);

        var total = await query.CountAsync();
        var claims = await query.Include(c => c.Citizen).Include(c => c.Bill).Include(c => c.AssignedTo)
            .OrderByDescending(c => c.Id).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return new(claims.Select(ClaimMapper.ToListItem).ToList(), total, page, pageSize);
    }

    public async Task<ClaimDto> GetAsync(Actor actor, int id) => ClaimMapper.ToDto(await LoadAsync(actor, id), actor);

    public async Task<ClaimDto> CreateAsync(Actor actor, int billId, string subject, string body)
    {
        if (string.IsNullOrWhiteSpace(subject) || string.IsNullOrWhiteSpace(body))
            throw new BusinessException("Escribe un asunto y una explicación.");

        var bill = await db.Bills.FirstOrDefaultAsync(b => b.Id == billId && b.CitizenId == actor.Id)
            ?? throw new NotFoundException("Recibo no encontrado.");
        if (bill.Status == BillStatus.Cancelled) throw new BusinessException("Este recibo está anulado.");

        var open = await db.Claims.CountAsync(c => c.BillId == billId
            && c.Status != ClaimStatus.Closed && c.Status != ClaimStatus.Rejected && c.Status != ClaimStatus.Approved);
        if (open > 0) throw new BusinessException("Ya tienes una reclamación abierta para este recibo.");

        var claim = new Claim
        {
            BillId = billId, CitizenId = actor.Id, Subject = subject.Trim(), Body = body.Trim(),
            Status = ClaimStatus.Pending, CreatedAt = clock.UtcNow
        };
        AddHistory(claim, actor, "Reclamación creada", null);
        db.Claims.Add(claim);
        await db.SaveChangesAsync();
        return await GetAsync(actor, claim.Id);
    }

    public Task<ClaimDto> AssignToMeAsync(Actor actor, int id) => ChangeAsync(actor, id, claim =>
    {
        RequireStaff(actor);
        Move(claim, actor, ClaimStatus.InReview, "Expediente asignado");
        claim.AssignedToId = actor.Id;
    });

    public Task<ClaimDto> ClassifyAsync(Actor actor, int id, ClaimCategory category) => ChangeAsync(actor, id, claim =>
    {
        RequireInReview(claim, actor);
        Classify(claim, actor, category);
    });

    public Task<ClaimDto> RequestDocumentsAsync(Actor actor, int id, string reply) =>
        ChangeAsync(actor, id, claim => RequestDocuments(claim, actor, reply));

    public Task<ClaimDto> SendToSupervisorAsync(Actor actor, int id, string reply) =>
        ChangeAsync(actor, id, claim => SendToSupervisor(claim, actor, reply));

    public Task<ClaimDto> RejectAsync(Actor actor, int id, string reply) =>
        ChangeAsync(actor, id, claim => Reject(claim, actor, reply));

    public async Task<ClaimDto> ApproveAsync(Actor actor, int id, string? reply = null)
    {
        if (actor.Role != Role.Supervisor) throw new ForbiddenException("Solo un supervisor puede aprobar.");
        var claim = await LoadAsync(actor, id);
        if (claim.SentById == actor.Id)
            throw new ForbiddenException("No puedes aprobar un expediente que has enviado tú.");

        var category = claim.Category ?? throw new BusinessException("El expediente no tiene categoría.");
        var earlier = await db.Claims.AsNoTracking().Where(c => c.BillId == claim.BillId && c.RefundAmount != null).ToListAsync();
        var refund = ClaimRules.Refund(category, claim.Bill.Payments, earlier.Sum(c => c.RefundAmount ?? 0m));
        if (category == ClaimCategory.DuplicatePayment && refund == 0m)
            throw new BusinessException("No hay ningún pago duplicado que devolver.");

        Move(claim, actor, ClaimStatus.Approved, "Reclamación aprobada", refund > 0 ? $"Devolución: {refund:0.00} €".Replace('.', ',') : null);
        claim.Reply = CleanReply(string.IsNullOrWhiteSpace(reply) ? Drafts.Approved(refund) : reply);
        claim.RefundAmount = refund > 0 ? refund : null;
        if (category == ClaimCategory.NotOwner) claim.Bill.Status = BillStatus.Cancelled;
        // The bill always gets a new version: two approvals for the same bill cannot both succeed.
        db.Entry(claim.Bill).State = EntityState.Modified;
        await db.SaveChangesAsync();
        return await GetAsync(actor, id);
    }

    public Task<ClaimDto> CloseAsync(Actor actor, int id) => ChangeAsync(actor, id, claim =>
    {
        RequireStaff(actor);
        Move(claim, actor, ClaimStatus.Closed, "Expediente cerrado");
    });

    public async Task<ClaimDto> AddDocumentAsync(Actor actor, int id, DocumentType type, string fileName, byte[] content)
    {
        var claim = await LoadAsync(actor, id);
        if (claim.CitizenId != actor.Id) throw new ForbiddenException("Solo el ciudadano puede añadir documentos.");
        if (claim.Status is not (ClaimStatus.Pending or ClaimStatus.InReview or ClaimStatus.MissingDocuments))
            throw new BusinessException("Este expediente ya no admite documentos.");

        var document = new ClaimDocument
        {
            DocType = type, FileName = FileRules.SafeName(fileName),
            ContentType = FileRules.DetectType(content), UploadedAt = clock.UtcNow
        };
        claim.Documents.Add(document);
        db.DocumentFiles.Add(new DocumentFile { Document = document, Content = content });

        var missing = ClaimRules.MissingDocuments(claim.Category ?? ClaimCategory.Other, claim.Documents.Select(d => d.DocType));
        if (claim.Status == ClaimStatus.MissingDocuments && missing.Length == 0)
            Move(claim, actor, ClaimStatus.InReview, "Documentación completa");
        else
            AddHistory(claim, actor, "Documento añadido", document.FileName);

        await db.SaveChangesAsync();
        return await GetAsync(actor, id);
    }

    public async Task<(string Name, string ContentType, byte[] Content)> GetDocumentAsync(Actor actor, int id, int documentId)
    {
        var claim = await LoadAsync(actor, id);
        var document = claim.Documents.FirstOrDefault(d => d.Id == documentId) ?? throw new NotFoundException("Documento no encontrado.");
        var file = await db.DocumentFiles.AsNoTracking().FirstAsync(f => f.DocumentId == documentId);
        return (document.FileName, document.ContentType, file.Content);
    }

    // ---- Steps shared with AiService. They change the claim but do not save it. ----

    internal async Task<Claim> LoadAsync(Actor actor, int id)
    {
        var claim = await db.Claims
            .Include(c => c.Citizen).Include(c => c.AssignedTo)
            .Include(c => c.Bill).ThenInclude(b => b.Payments)
            .Include(c => c.Documents)
            .Include(c => c.History).ThenInclude(h => h.User)
            .Include(c => c.AiActions).ThenInclude(a => a.DecidedBy)
            .AsSplitQuery()
            .FirstOrDefaultAsync(c => c.Id == id);
        if (claim is null || (!actor.IsStaff && claim.CitizenId != actor.Id))
            throw new NotFoundException("Reclamación no encontrada.");
        return claim;
    }

    internal void RequireInReview(Claim claim, Actor actor)
    {
        RequireStaff(actor);
        if (claim.Status != ClaimStatus.InReview) throw new BusinessException("El expediente no está en revisión.");
        if (claim.AssignedToId != actor.Id) throw new ForbiddenException("Este expediente está asignado a otra persona.");
    }

    internal void Classify(Claim claim, Actor actor, ClaimCategory category)
    {
        if (claim.Category == category) return;
        claim.Category = category;
        AddHistory(claim, actor, "Categoría cambiada", category.ToString(), claim.Status);
    }

    internal void RequestDocuments(Claim claim, Actor actor, string reply)
    {
        RequireInReview(claim, actor);
        if (Missing(claim).Length == 0) throw new BusinessException("No falta ningún documento obligatorio.");
        Move(claim, actor, ClaimStatus.MissingDocuments, "Documentación solicitada");
        claim.Reply = CleanReply(reply);
    }

    internal void SendToSupervisor(Claim claim, Actor actor, string reply)
    {
        RequireInReview(claim, actor);
        if (Missing(claim).Length > 0) throw new BusinessException("Faltan documentos obligatorios.");
        Move(claim, actor, ClaimStatus.PendingSupervisor, "Enviado al supervisor");
        claim.Reply = CleanReply(reply);
        claim.SentById = actor.Id;
    }

    internal void Reject(Claim claim, Actor actor, string reply)
    {
        if (claim.Status == ClaimStatus.PendingSupervisor)
        {
            if (actor.Role != Role.Supervisor) throw new ForbiddenException("Ahora solo puede decidir un supervisor.");
        }
        else RequireInReview(claim, actor);
        Move(claim, actor, ClaimStatus.Rejected, "Reclamación rechazada");
        claim.Reply = CleanReply(reply);
    }

    internal void AddHistory(Claim claim, Actor actor, string action, string? detail, ClaimStatus? from = null) =>
        claim.History.Add(new ClaimHistory
        {
            UserId = actor.Id, Action = action, Detail = detail,
            FromStatus = from, ToStatus = claim.Status, CreatedAt = clock.UtcNow
        });

    private async Task<ClaimDto> ChangeAsync(Actor actor, int id, Action<Claim> change)
    {
        var claim = await LoadAsync(actor, id);
        change(claim);
        await db.SaveChangesAsync();
        return await GetAsync(actor, id);
    }

    private void Move(Claim claim, Actor actor, ClaimStatus to, string action, string? detail = null)
    {
        if (!ClaimRules.CanMove(claim.Status, to))
            throw new BusinessException($"No se puede pasar de {claim.Status} a {to}.");
        var from = claim.Status;
        claim.Status = to;
        AddHistory(claim, actor, action, detail, from);
    }

    private static DocumentType[] Missing(Claim claim) => ClaimRules.MissingDocuments(
        claim.Category ?? throw new BusinessException("Primero elige una categoría."), claim.Documents.Select(d => d.DocType));

    private static string CleanReply(string reply)
    {
        var text = reply?.Trim() ?? "";
        if (text.Length is 0 or > 2000) throw new BusinessException("Escribe una respuesta de entre 1 y 2000 caracteres.");
        return text;
    }

    private static void RequireStaff(Actor actor)
    {
        if (!actor.IsStaff) throw new ForbiddenException("Solo el personal del ayuntamiento puede hacer esto.");
    }
}
