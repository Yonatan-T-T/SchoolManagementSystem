using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SMS.Application.Features.OnlinePayments;
using SMS.Domain.Entities.Finance;
using SMS.Domain.Enums;
using SMS.Domain.ValueObjects;
using SMS.Infrastructure.Persistence;

namespace SMS.UnitTests.Integration;

public class OnlinePaymentTests
{
    private static async Task<T> Send<T>(TestHarness h, IRequest<T> request)
    {
        using var s = h.NewScope();
        return await s.ServiceProvider.GetRequiredService<IMediator>().Send(request);
    }

    /// <summary>Gives the seeded student a balance and (optionally) a financial hold.</summary>
    private static async Task Owe(TestHarness h, Scenario sc, decimal amount, bool hold = false)
    {
        using var s = h.NewScope();
        var db = s.ServiceProvider.GetRequiredService<SMSDbContext>();
        var acc = new FinancialAccount(sc.StudentId, "ACC-T1");
        acc.ApplyDebit(new Money(amount, Money.DefaultCurrency));
        db.FinancialAccounts.Add(acc);
        if (hold)
        {
            db.FinancialHolds.Add(new FinancialHold(sc.StudentId, "Unpaid tuition", new Money(amount, Money.DefaultCurrency), new Money(100, Money.DefaultCurrency)));
            (await db.Students.FirstAsync(x => x.Id == sc.StudentId)).SetFinancialHold(true);
        }
        await db.SaveChangesAsync();
    }

    private static async Task<decimal> Balance(TestHarness h, Scenario sc)
    {
        using var s = h.NewScope();
        return (await s.ServiceProvider.GetRequiredService<SMSDbContext>().FinancialAccounts.FirstAsync(a => a.StudentId == sc.StudentId)).CurrentBalance.Amount;
    }

    private static Task<InitiatedPaymentDto> Start(TestHarness h, Scenario sc, decimal amount, OnlinePaymentProvider p = OnlinePaymentProvider.Chapa, string? phone = null) =>
        Send(h, new InitiateOnlinePaymentCommand(sc.StudentId, sc.UserId, p, amount, phone));

    [Fact]
    public async Task SuccessfulPayment_CreditsTheAccount_IssuesAReceipt_AndLiftsTheHold()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();
        await Owe(h, sc, 1000, hold: true);

        var started = await Start(h, sc, 950, OnlinePaymentProvider.Telebirr, "0911223344");
        Assert.Contains("?pay=SMS-TELEBIRR-", started.CheckoutUrl);
        Assert.Equal(1000, await Balance(h, sc)); // nothing changes until the gateway confirms

        var done = await Send(h, new SettleOnlinePaymentCommand(started.TxRef, OnlinePaymentStatus.Succeeded, "TBR123", null));
        Assert.Equal("Succeeded", done.Status);
        Assert.StartsWith("REC-", done.ReceiptNumber);
        Assert.Equal(50, await Balance(h, sc));

        using var s = h.NewScope();
        var db = s.ServiceProvider.GetRequiredService<SMSDbContext>();
        var pay = await db.StudentPayments.SingleAsync();
        Assert.Equal(PaymentMethod.Telebirr, pay.PaymentMethod);
        Assert.Equal(PaymentStatus.Verified, pay.Status);
        Assert.Single(await db.FinancialLedgerEntries.Where(e => e.CorrelatedPaymentId == pay.Id).ToListAsync());
        Assert.False((await db.Students.FirstAsync(x => x.Id == sc.StudentId)).HasActiveFinancialHold);
        Assert.Contains(await db.Notifications.ToListAsync(), n => n.UserId == sc.UserId && n.Title == "Payment received");
    }

    [Fact]
    public async Task RepeatedConfirmation_NeverPaysTwice()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();
        await Owe(h, sc, 500);
        var started = await Start(h, sc, 200);

        await Send(h, new SettleOnlinePaymentCommand(started.TxRef, OnlinePaymentStatus.Succeeded, "A", null));
        var again = await Send(h, new SettleOnlinePaymentCommand(started.TxRef, OnlinePaymentStatus.Succeeded, "A", null));
        await Send(h, new SettleOnlinePaymentCommand(started.TxRef, OnlinePaymentStatus.Failed, null, "late failure"));

        Assert.Equal("Succeeded", again.Status);
        Assert.Equal(300, await Balance(h, sc));
        using var s = h.NewScope();
        Assert.Equal(1, await s.ServiceProvider.GetRequiredService<SMSDbContext>().StudentPayments.CountAsync());
    }

    [Fact]
    public async Task DeclinedOrCancelled_LeavesTheBalanceAlone_AndCannotBeRevived()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();
        await Owe(h, sc, 500);
        var a = await Start(h, sc, 100);
        var b = await Start(h, sc, 100, OnlinePaymentProvider.Telebirr, "0922334455");

        Assert.Equal("Failed", (await Send(h, new SettleOnlinePaymentCommand(a.TxRef, OnlinePaymentStatus.Failed, null, "declined"))).Status);
        Assert.Equal("Cancelled", (await Send(h, new SettleOnlinePaymentCommand(b.TxRef, OnlinePaymentStatus.Cancelled, null, "cancelled"))).Status);
        Assert.Equal("Failed", (await Send(h, new SettleOnlinePaymentCommand(a.TxRef, OnlinePaymentStatus.Succeeded, "X", null))).Status);
        Assert.Equal(500, await Balance(h, sc));
    }

    [Fact]
    public async Task AnExpiredSession_CannotBePaid()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();
        await Owe(h, sc, 500);
        var started = await Start(h, sc, 100);
        using (var s = h.NewScope())
        {
            var db = s.ServiceProvider.GetRequiredService<SMSDbContext>();
            var sess = await db.OnlinePaymentSessions.SingleAsync();
            db.Entry(sess).Property(x => x.ExpiresAtUtc).CurrentValue = DateTime.UtcNow.AddMinutes(-1);
            await db.SaveChangesAsync();
        }

        Assert.Equal("Expired", (await Send(h, new GetCheckoutQuery(started.TxRef))).Status);
        Assert.Equal("Expired", (await Send(h, new SettleOnlinePaymentCommand(started.TxRef, OnlinePaymentStatus.Succeeded, "X", null))).Status);
        Assert.Equal(500, await Balance(h, sc));
    }

    [Fact]
    public async Task Initiation_ChecksAmountPhoneAndLimits()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() => Start(h, sc, 50)); // nothing owed
        await Owe(h, sc, 500);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Start(h, sc, 501)); // more than owed
        await Assert.ThrowsAsync<SMS.Application.Common.Exceptions.ValidationException>(() => Start(h, sc, 50, OnlinePaymentProvider.Telebirr)); // no phone
        await Assert.ThrowsAsync<SMS.Application.Common.Exceptions.ValidationException>(() => Start(h, sc, 50, OnlinePaymentProvider.Telebirr, "12345"));
        await Assert.ThrowsAsync<SMS.Application.Common.Exceptions.ValidationException>(() => Start(h, sc, 0));

        await Start(h, sc, 10); await Start(h, sc, 10); await Start(h, sc, 10);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Start(h, sc, 10)); // too many open sessions
    }

    [Fact]
    public async Task UnknownReference_IsNotFound_AndHistoryListsAttempts()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();
        await Owe(h, sc, 500);
        await Assert.ThrowsAsync<KeyNotFoundException>(() => Send(h, new GetCheckoutQuery("SMS-CHAPA-NOPE")));
        var started = await Start(h, sc, 100);
        await Send(h, new SettleOnlinePaymentCommand(started.TxRef, OnlinePaymentStatus.Succeeded, "R", null));
        var list = await Send(h, new ListOnlinePaymentsQuery(sc.StudentId));
        Assert.Single(list);
        Assert.NotNull(list[0].ReceiptNumber);
        var opts = await Send(h, new GetPaymentOptionsQuery(sc.StudentId));
        Assert.True(opts.Enabled);
        Assert.Equal(400, opts.OutstandingBalance);
    }
}
