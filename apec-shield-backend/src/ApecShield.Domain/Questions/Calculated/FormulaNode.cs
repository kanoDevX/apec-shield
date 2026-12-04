namespace ApecShield.Domain.Questions.Calculated;

/// <summary>A node of the parsed formula. Evaluation is plain IEEE double arithmetic; NaN and ∞ propagate.</summary>
internal abstract class FormulaNode
{
    protected FormulaNode(int depth, int size)
    {
        Depth = depth;
        Size = size;
    }

    /// <summary>Height of the subtree (a leaf is 1).</summary>
    public int Depth { get; }

    /// <summary>Number of nodes in the subtree.</summary>
    public int Size { get; }

    public abstract double Evaluate(double[] values);

    /// <summary>Writes the subtree; <paramref name="names"/> are the variable names by index.</summary>
    public abstract void Render(System.Text.StringBuilder output, FormulaSyntax syntax, string[] names);
}
