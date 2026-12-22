using System.Collections.Concurrent;
using System.Reflection;
using MediatR;
using SMS.Domain.ValueObjects;
using ValidationException = SMS.Application.Common.Exceptions.ValidationException;

namespace SMS.Application.Common.Behaviors;

/// <summary>
/// The institution keeps its books in one currency (<see cref="Money.DefaultCurrency"/>, ETB). Any command or query
/// that carries a <c>Currency</c> value from a client must use it, so a stray "USD" can never reach the ledger.
/// </summary>
public class SingleCurrencyBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private static readonly ConcurrentDictionary<Type, PropertyInfo?> CurrencyProperty = new();

    public Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        var property = CurrencyProperty.GetOrAdd(request.GetType(), t =>
        {
            var p = t.GetProperty("Currency", BindingFlags.Public | BindingFlags.Instance);
            return p?.PropertyType == typeof(string) ? p : null;
        });

        if (property?.GetValue(request) is string currency &&
            !string.IsNullOrWhiteSpace(currency) &&
            !string.Equals(currency.Trim(), Money.DefaultCurrency, StringComparison.OrdinalIgnoreCase))
        {
            throw new ValidationException("Currency", $"Amounts must be in {Money.DefaultCurrency}. '{currency}' is not accepted.");
        }

        return next();
    }
}
