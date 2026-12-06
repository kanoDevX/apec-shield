namespace ApecShield.Application.Features.Compliance;

/// <summary>
/// Cookie categories the platform uses. Only strictly necessary cookies exist; a unit test fails if another category is
/// added, because that requires an opt-in consent banner with equally prominent Accept and Reject first (spec §14 #05).
/// </summary>
public enum CookieCategory
{
    StrictlyNecessary = 0,
}
