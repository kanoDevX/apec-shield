namespace ApecShield.Domain.Questions.Calculated;

/// <summary>
/// How <see cref="Formula.ToText"/> spells a formula for another system (e.g. Moodle's <c>{a}</c> placeholders and
/// <c>pow()</c>). Output is fully parenthesised, so operator precedence never depends on the target.
/// </summary>
/// <param name="Variable">Spelling of a variable reference.</param>
/// <param name="Function">Spelling of a function name (e.g. <c>ln</c> → <c>log</c>).</param>
/// <param name="Constant">Spelling of <c>pi</c> and <c>e</c>.</param>
/// <param name="PowerAsFunction">Write <c>a ^ b</c> as <c>pow(a, b)</c>.</param>
public sealed record FormulaSyntax(Func<string, string> Variable, Func<string, string> Function, Func<string, string> Constant,
    bool PowerAsFunction)
{
    /// <summary>The syntax <see cref="Formula.Parse"/> reads.</summary>
    public static FormulaSyntax Native { get; } = new(v => v, f => f, c => c, PowerAsFunction: false);
}
