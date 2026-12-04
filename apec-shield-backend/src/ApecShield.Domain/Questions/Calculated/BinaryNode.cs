namespace ApecShield.Domain.Questions.Calculated;

internal sealed class BinaryNode(char op, FormulaNode left, FormulaNode right)
    : FormulaNode(Math.Max(left.Depth, right.Depth) + 1, left.Size + right.Size + 1)
{
    public override double Evaluate(double[] values)
    {
        var a = left.Evaluate(values);
        var b = right.Evaluate(values);
        return op switch
        {
            '+' => a + b,
            '-' => a - b,
            '*' => a * b,
            '/' => a / b,
            _ => Math.Pow(a, b),
        };
    }

    public override void Render(System.Text.StringBuilder output, FormulaSyntax syntax, string[] names)
    {
        var power = op == '^' && syntax.PowerAsFunction;
        output.Append(power ? syntax.Function("pow") + "(" : "(");
        left.Render(output, syntax, names);
        output.Append(power ? ", " : $" {op} ");
        right.Render(output, syntax, names);
        output.Append(')');
    }
}
