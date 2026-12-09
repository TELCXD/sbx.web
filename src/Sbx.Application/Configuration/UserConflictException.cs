namespace Sbx.Application.Configuration;

public enum UserConflictField
{
    UserName,
    Email,
    Other
}

public sealed class UserConflictException : Exception
{
    public UserConflictException(
        UserConflictField field,
        string message,
        Exception? innerException = null)
        : base(message, innerException)
    {
        Field = field;
    }

    public UserConflictField Field { get; }
}
