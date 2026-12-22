using System.Text.RegularExpressions;

namespace SMS.Application.Common.Security;

/// <summary>Which endpoints refuse a mutation that carries no idempotency key: the ones that move money or take a seat.</summary>
public static partial class IdempotencyPolicy
{
    [GeneratedRegex(@"^/api/(cashier/payments/record|finance/invoices/generate-semester|finance/waivers/apply|finance/refunds/process|student/[^/]+/(register|drop))/?$", RegexOptions.IgnoreCase)]
    private static partial Regex MandatoryRoutes();

    public static bool IsKeyRequired(string path) => MandatoryRoutes().IsMatch(path);

    // Replies that carry a secret (sign-in tokens, a sign-in slip's one-time password) are never kept for replay.
    [GeneratedRegex(@"^/api/(auth|school-accounts)(/|$)", RegexOptions.IgnoreCase)]
    private static partial Regex SecretRoutes();

    public static bool IsNeverStored(string path) => SecretRoutes().IsMatch(path);
}
