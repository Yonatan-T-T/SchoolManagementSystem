namespace SMS.Domain.Common;

public interface IConcurrencyAware
{
    byte[] RowVersion { get; set; }
}
