using System.Text;

namespace ApecShield.Domain.Questions.Calculated;

internal sealed class VariableNode(int index) : FormulaNode(1, 1)
{
    public override double Evaluate(double[] values) => values[index];

    public override void Render(StringBuilder output, FormulaSyntax syntax, string[] names) => output.Append(syntax.Variable(names[index]));
}
