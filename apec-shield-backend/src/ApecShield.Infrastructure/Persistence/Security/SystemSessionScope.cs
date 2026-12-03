namespace ApecShield.Infrastructure.Persistence.Security;

/// <summary>
/// Per-scope switch for background services and start-up tasks: once activated, connections opened in
/// this DI scope run with role <c>System</c>. Never activate it inside an HTTP request.
/// </summary>
public sealed class SystemSessionScope
{
    public bool IsActive { get; private set; }

    public void Activate() => IsActive = true;
}
