using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using SMS.Application.Common.Interfaces;

namespace SMS.Infrastructure.Persistence.Converters;

public class EncryptedConverter : ValueConverter<string?, string?>
{
    public EncryptedConverter(ISensitiveDataProtector protector)
        : base(
            v => v == null ? null : protector.Protect(v),
            v => v == null ? null : protector.Unprotect(v))
    {
    }
}
