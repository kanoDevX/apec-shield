namespace ApecShield.Infrastructure.Interop;

/// <summary>The whole file is unreadable (not just one question); <see cref="Code"/> is returned to the client.</summary>
public sealed class InteropFormatException : Exception
{
    public InteropFormatException()
    {
        Code = InteropCodes.FileInvalid;
    }

    public InteropFormatException(string message)
        : base(message)
    {
        Code = InteropCodes.FileInvalid;
    }

    public InteropFormatException(string message, Exception innerException)
        : base(message, innerException)
    {
        Code = InteropCodes.FileInvalid;
    }

    public InteropFormatException(string code, string message, Exception? innerException = null)
        : base(message, innerException)
    {
        Code = code;
    }

    public string Code { get; }
}
