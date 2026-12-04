namespace ApecShield.Domain.Questions.Calculated;

internal sealed class CallNode(FormulaFunction function, FormulaNode[] arguments)
    : FormulaNode(arguments.Max(a => a.Depth) + 1, arguments.Sum(a => a.Size) + 1)
{
    public override double Evaluate(double[] values)
    {
        var args = new double[arguments.Length];
        for (var i = 0; i < args.Length; i++)
        {
            args[i] = arguments[i].Evaluate(values);
        }

        return function.Apply(args);
    }

    public override void Render(System.Text.StringBuilder output, FormulaSyntax syntax, string[] names)
    {
        output.Append(syntax.Function(function.Name)).Append('(');
        for (var i = 0; i < arguments.Length; i++)
        {
            if (i > 0)
            {
                output.Append(", ");
            }

            arguments[i].Render(output, syntax, names);
        }

        output.Append(')');
    }
}
