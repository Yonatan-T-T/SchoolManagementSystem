namespace SMS.Application.Common.Exceptions;

public class ForbiddenAccessException : Exception
{
    public ForbiddenAccessException()
        : base("Access Denied: You do not have permission to access or modify this resource.")
    {
    }

    public ForbiddenAccessException(string message)
        : base(message)
    {
    }
}
