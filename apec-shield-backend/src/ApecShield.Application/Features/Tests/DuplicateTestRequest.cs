namespace ApecShield.Application.Features.Tests;

/// <remarks>
/// <c>TargetModuleId</c>: Another module of the same teacher; <c>null</c> copies into the same module.<br/>
/// </remarks>
public sealed record DuplicateTestRequest(Guid? TargetModuleId = null);
