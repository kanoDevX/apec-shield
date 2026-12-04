using System.Text;

namespace ApecShield.Domain.Questions.Calculated;

internal sealed class NegateNode(FormulaNode operand) : FormulaNode(operand.Depth + 1, operand.Size + 1)
{
    public override double Evaluate(double[] values) => -operand.Evaluate(values);

    public override void Render(StringBuilder output, FormulaSyntax syntax, string[] names)
    {
        output.Append("(-");
        operand.Render(output, syntax, names);
        output.Append(')');
    }
}
