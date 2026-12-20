using TributaFlow.Api.Domain;
using TributaFlow.Api.Services;
using Xunit;

namespace TributaFlow.Tests;

public class BillServiceTests : IDisposable
{
    private readonly TestApp _app = new();
    public void Dispose() => _app.Dispose();

    private async Task<BillDto> LateBillAsync() => (await _app.Bills.ListAsync(_app.Lucia, BillStatus.Pending, null, 1, 50))
        .Items.First(b => b.Quote!.Phase == DebtPhase.Executive);

    [Fact]
    public async Task Pay_SavesTheSurcharge()
    {
        var bill = await LateBillAsync();
        var paid = await _app.Bills.PayAsync(_app.Lucia, bill.Id, 101.22m); // 96.40 + 5%
        Assert.Equal(BillStatus.Paid, paid.Status);
        Assert.Equal(4.82m, paid.Payments.Single().Surcharge);
    }

    [Fact]
    public async Task Pay_WithAnOldTotal_Fails()
    {
        var bill = await LateBillAsync();
        await Assert.ThrowsAsync<BusinessException>(() => _app.Bills.PayAsync(_app.Lucia, bill.Id, bill.Amount));
    }

    [Fact]
    public async Task Pay_Twice_Fails()
    {
        var bill = await LateBillAsync();
        await _app.Bills.PayAsync(_app.Lucia, bill.Id, bill.Quote!.Total);
        await Assert.ThrowsAsync<BusinessException>(() => _app.Bills.PayAsync(_app.Lucia, bill.Id, bill.Quote.Total));
    }

    [Fact]
    public async Task Citizen_SeesOnlyTheirOwnBills()
    {
        var mine = await _app.Bills.ListAsync(_app.Lucia, null, null, 1, 50);
        Assert.Equal(4, mine.Total);
        Assert.All(mine.Items, b => Assert.Equal("Lucía Ferrer", b.Citizen));
    }

    [Fact]
    public async Task OverdueBatch_NotifiesEachBillOnlyOnce()
    {
        var batch = new LinqOverdueBatch(_app.Db, _app.Clock);
        Assert.Equal(2, await batch.RunAsync());
        Assert.Equal(0, await batch.RunAsync());
    }
}
