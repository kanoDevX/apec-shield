namespace ApecShield.Domain.Bank;

/// <summary>What a teacher may do with a category (and its subtree) another teacher shared.</summary>
public enum BankShareRole
{
    /// <summary>Read questions, add them to own tests, use the category in draw rules.</summary>
    Viewer = 0,

    /// <summary>Also edit questions (each edit is a new version). Category management stays with the owner.</summary>
    Editor = 1,
}
