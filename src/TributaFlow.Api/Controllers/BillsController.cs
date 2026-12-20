using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TributaFlow.Api.Domain;
using TributaFlow.Api.Services;

namespace TributaFlow.Api.Controllers;

public record PayRequest(decimal ExpectedTotal);
public record BatchResult(int Updated);

[ApiController, Route("api/bills")]
public class BillsController(BillService bills, IOverdueBatch batch) : ControllerBase
{
    [HttpGet]
    public Task<Page<BillDto>> List(BillStatus? status, string? search, int page = 1, int pageSize = 20) =>
        bills.ListAsync(Actor.From(User), status, search, page, pageSize);

    [HttpGet("{id:int}")]
    public Task<BillDto> Get(int id) => bills.GetAsync(Actor.From(User), id);

    [HttpPost("{id:int}/payments"), Authorize(Roles = nameof(Role.Citizen))]
    public Task<BillDto> Pay(int id, PayRequest request) => bills.PayAsync(Actor.From(User), id, request.ExpectedTotal);

    [HttpPost("notify-overdue"), Authorize(Roles = nameof(Role.Supervisor))]
    public async Task<BatchResult> NotifyOverdue() => new(await batch.RunAsync());
}
