using Microsoft.Extensions.Configuration;
using SMS.Application.Features.OnlinePayments;
using SMS.Domain.Entities.Finance;

namespace SMS.Infrastructure.Services;

/// <summary>
/// Stand-in for Chapa and Telebirr until there is a merchant agreement. The "checkout" is a page in the student
/// portal that looks like a hosted gateway page and reports success or failure back. No money moves.
/// Payments:Mode = Simulated | Disabled. A real gateway adapter replaces this class.
/// </summary>
public class SimulatedPaymentGateway : IPaymentGateway
{
    private readonly string _mode;
    private readonly string _portalUrl;

    public SimulatedPaymentGateway(IConfiguration config) : this(config["Payments:Mode"] ?? "Disabled", config["Payments:StudentPortalUrl"] ?? "") { }

    private SimulatedPaymentGateway(string mode, string portalUrl)
    {
        _mode = mode;
        _portalUrl = portalUrl.TrimEnd('/');
    }

    /// <summary>For tests and tools that have no configuration.</summary>
    public static SimulatedPaymentGateway WithMode(string mode) => new(mode, "");

    public bool IsSimulated => string.Equals(_mode, "Simulated", StringComparison.OrdinalIgnoreCase);
    public bool IsEnabled => IsSimulated;
    public string CheckoutUrl(OnlinePaymentProvider provider, string txRef) => $"{_portalUrl}/?pay={Uri.EscapeDataString(txRef)}";
}
