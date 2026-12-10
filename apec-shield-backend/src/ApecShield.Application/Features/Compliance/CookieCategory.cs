namespace ApecShield.Application.Features.Compliance;

/// <summary>
/// Cookie categories the platform uses. Only strictly necessary cookies exist; a unit test fails if another category is
/// Added, because that requires an opt-in consent banner with equally prominent Accept and Reject first.
/// </summary>
public enum CookieCategory
{
    StrictlyNecessary = 0,
}
