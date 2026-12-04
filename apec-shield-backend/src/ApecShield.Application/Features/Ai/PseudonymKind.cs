namespace ApecShield.Application.Features.Ai;

/// <summary>What a pseudonym stands for; its prefix is the first letter of the ref (<c>a_</c>, <c>t_</c>, <c>q_</c>).</summary>
public enum PseudonymKind
{
    Attempt = 0,
    Test = 1,
    Question = 2,
}
