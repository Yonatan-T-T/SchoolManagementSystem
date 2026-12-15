using MediatR;
using Microsoft.Extensions.DependencyInjection;
using SMS.Application.Features.FinancePortal.Commands;
using SMS.Application.Features.Notifications;
using SMS.Application.Features.StudentPortal.Commands;
using SMS.Domain.Entities.Security;
using SMS.Infrastructure.Persistence;

namespace SMS.UnitTests.Integration;

public class NotificationTests
{
    [Fact]
    public async Task RejectingADepositSlip_NotifiesThatStudent()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();

        Guid paymentId;
        using (var s = h.NewScope())
            paymentId = await s.ServiceProvider.GetRequiredService<IMediator>()
                .Send(new UploadDepositSlipCommand(sc.StudentId, sc.SemesterId, 100m, "USD", "BR1", "/storage/uploads/x.pdf"));

        using (var s = h.NewScope())
            await s.ServiceProvider.GetRequiredService<IMediator>()
                .Send(new VerifyBankDepositSlipCommand(sc.UserId, paymentId, false, "Amount does not match the bank statement"));

        using var scope = h.NewScope();
        var rows = scope.ServiceProvider.GetRequiredService<SMSDbContext>().Notifications.Where(n => n.UserId == sc.UserId).ToList();
        Assert.Single(rows);
        Assert.Contains("rejected", rows[0].Title, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("bank statement", rows[0].Message);
    }

    [Fact]
    public async Task Users_OnlySeeAndClearTheirOwnNotifications()
    {
        var me = Guid.NewGuid();
        var other = Guid.NewGuid();
        using var h = new TestHarness(me, null, "Student");
        using (var s = h.NewScope())
        {
            var db = s.ServiceProvider.GetRequiredService<SMSDbContext>();
            db.Notifications.Add(new Notification(me, "Mine", "m"));
            db.Notifications.Add(new Notification(other, "Theirs", "t"));
            await db.SaveChangesAsync();
        }

        using var s2 = h.NewScope();
        var mediator = s2.ServiceProvider.GetRequiredService<IMediator>();
        var list = await mediator.Send(new GetMyNotificationsQuery());
        Assert.Equal(1, list.UnreadCount);
        Assert.Equal("Mine", Assert.Single(list.Items).Title);

        Assert.Equal(1, await mediator.Send(new MarkNotificationReadCommand(null)));
        Assert.Equal(0, (await mediator.Send(new GetMyNotificationsQuery())).UnreadCount);
        // The other user's message was untouched.
        var db2 = s2.ServiceProvider.GetRequiredService<SMSDbContext>();
        Assert.Null(db2.Notifications.Single(n => n.UserId == other).ReadAtUtc);
    }
}
