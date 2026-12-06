namespace ApecShield.Infrastructure.Ai.Assist;

/// <summary>
/// A request body that still needs the job id and a pseudonym map to be serialized, and the number of questions or
/// essays it carries (for the quota and the audit record).
/// </summary>
internal sealed class PreparedBody
{
    private readonly Func<Guid, PseudonymMap, string> _build;

    public PreparedBody(Func<PseudonymMap, string> build, int questionCount)
        : this((_, map) => build(map), questionCount)
    {
    }

    public PreparedBody(Func<Guid, PseudonymMap, string> build, int questionCount)
    {
        _build = build;
        QuestionCount = questionCount;
    }

    public int QuestionCount { get; }

    public string Build(Guid jobId, PseudonymMap map) => _build(jobId, map);
}
