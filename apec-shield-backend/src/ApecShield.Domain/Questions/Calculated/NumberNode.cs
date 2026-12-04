using System.Globalization;
using System.Text;

namespace ApecShield.Domain.Questions.Calculated;

/// <summary>A literal, or a named constant (<c>pi</c>, <c>e</c>) when <paramref name="constant"/> is set.</summary>
internal sealed class NumberNode(double value, string? constant = null) : FormulaNode(1, 1)
{
    public override double Evaluate(double[] values) => value;

    public override void Render(StringBuilder output, FormulaSyntax syntax, string[] names) =>
        output.Append(constant is null ? value.ToString("R", CultureInfo.InvariantCulture) : syntax.Constant(constant));
}
