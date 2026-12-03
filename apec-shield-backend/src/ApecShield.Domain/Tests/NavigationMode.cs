namespace ApecShield.Domain.Tests;

public enum NavigationMode
{
    /// <summary>Students may move between questions freely.</summary>
    Free = 0,

    /// <summary>Forward only; a question cannot be revisited.</summary>
    Linear = 1,
}
