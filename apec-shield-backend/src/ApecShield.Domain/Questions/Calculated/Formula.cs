namespace ApecShield.Domain.Questions.Calculated;

/// <summary>
/// A teacher's formula of a calculated question, parsed by a small recursive-descent parser into an AST — no
/// <c>eval</c>, no scripting engine, no reflection. Grammar (usual precedence, <c>^</c> right-associative and
/// binding tighter than unary minus, so <c>-2^2 = -4</c>):
/// <code>
/// expression := term (("+" | "-") term)*
/// term       := unary (("*" | "/") unary)*
/// unary      := ("-" | "+") unary | power
/// power      := primary ("^" unary)?
/// primary    := number | constant | variable | function "(" expression ("," expression)* ")" | "(" expression ")"
/// </code>
/// Limits: <see cref="MaxLength"/> characters, AST depth <see cref="MaxDepth"/>, <see cref="MaxNodes"/> nodes.
/// </summary>
public sealed class Formula
{
    public const int MaxLength = 500;
    public const int MaxDepth = 32;
    public const int MaxNodes = 200;

    /// <summary>Bounds the parser's recursion (parentheses add recursion but no AST depth).</summary>
    private const int MaxRecursion = 4 * MaxDepth;

    private readonly FormulaNode _root;
    private readonly string[] _variables;

    private Formula(FormulaNode root, string[] variables, IReadOnlySet<string> used)
    {
        _root = root;
        _variables = variables;
        UsedVariables = used;
    }

    /// <summary>The variables the formula actually refers to.</summary>
    public IReadOnlySet<string> UsedVariables { get; }

    /// <summary>Parses <paramref name="text"/>; names in <paramref name="variables"/> (case-sensitive) are allowed.</summary>
    /// <exception cref="FormulaException">The formula is invalid (code and position).</exception>
    public static Formula Parse(string? text, IReadOnlyList<string> variables)
    {
        ArgumentNullException.ThrowIfNull(variables);
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new FormulaException(FormulaErrors.Empty, 0);
        }

        if (text.Length > MaxLength)
        {
            throw new FormulaException(FormulaErrors.TooLong, MaxLength);
        }

        var parser = new Parser(FormulaTokenizer.Tokenize(text), variables);
        var root = parser.ParseAll();
        return new Formula(root, [.. variables], parser.Used);
    }

    /// <summary>Like <see cref="Parse"/>, reporting the problem instead of throwing.</summary>
    public static Formula? TryParse(string? text, IReadOnlyList<string> variables, out FormulaException? error)
    {
        try
        {
            error = null;
            return Parse(text, variables);
        }
        catch (FormulaException ex)
        {
            error = ex;
            return null;
        }
    }

    /// <summary>Evaluates with the given values (every declared variable must have one). May return NaN or ∞.</summary>
    public double Evaluate(IReadOnlyDictionary<string, double> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        var slots = new double[_variables.Length];
        for (var i = 0; i < slots.Length; i++)
        {
            slots[i] = values.TryGetValue(_variables[i], out var value)
                ? value
                : throw new KeyNotFoundException($"No value for variable '{_variables[i]}'.");
        }

        return _root.Evaluate(slots);
    }

    /// <summary>The formula in another system's syntax, fully parenthesised (e.g. for an export).</summary>
    public string ToText(FormulaSyntax syntax)
    {
        ArgumentNullException.ThrowIfNull(syntax);
        var output = new System.Text.StringBuilder();
        _root.Render(output, syntax, _variables);
        return output.ToString();
    }

    private sealed class Parser(List<FormulaToken> tokens, IReadOnlyList<string> variables)
    {
        private int _index;
        private int _recursion;

        public HashSet<string> Used { get; } = new(StringComparer.Ordinal);

        private FormulaToken Current => tokens[_index];

        public FormulaNode ParseAll()
        {
            var root = ParseExpression();
            if (Current.Kind == FormulaTokenKind.CloseParen)
            {
                throw new FormulaException(FormulaErrors.UnbalancedParentheses, Current.Position);
            }

            if (Current.Kind != FormulaTokenKind.End)
            {
                throw new FormulaException(FormulaErrors.Invalid, Current.Position);
            }

            return root;
        }

        private FormulaNode ParseExpression()
        {
            Enter();
            var node = ParseTerm();
            while (IsOperator('+') || IsOperator('-'))
            {
                var op = Advance();
                node = Checked(new BinaryNode(op.Text[0], node, ParseTerm()), op.Position);
            }

            _recursion--;
            return node;
        }

        private FormulaNode ParseTerm()
        {
            var node = ParseUnary();
            while (IsOperator('*') || IsOperator('/'))
            {
                var op = Advance();
                node = Checked(new BinaryNode(op.Text[0], node, ParseUnary()), op.Position);
            }

            return node;
        }

        private FormulaNode ParseUnary()
        {
            Enter();
            FormulaNode node;
            if (IsOperator('-'))
            {
                var op = Advance();
                node = Checked(new NegateNode(ParseUnary()), op.Position);
            }
            else if (IsOperator('+'))
            {
                Advance();
                node = ParseUnary();
            }
            else
            {
                node = ParsePower();
            }

            _recursion--;
            return node;
        }

        private FormulaNode ParsePower()
        {
            var node = ParsePrimary();
            if (IsOperator('^'))
            {
                var op = Advance();
                node = Checked(new BinaryNode('^', node, ParseUnary()), op.Position);
            }

            return node;
        }

        private FormulaNode ParsePrimary()
        {
            var token = Current;
            switch (token.Kind)
            {
                case FormulaTokenKind.Number:
                    Advance();
                    return new NumberNode(token.Number);
                case FormulaTokenKind.Identifier:
                    Advance();
                    return Current.Kind == FormulaTokenKind.OpenParen ? ParseCall(token) : Name(token);
                case FormulaTokenKind.OpenParen:
                    Advance();
                    var inner = ParseExpression();
                    Expect(FormulaTokenKind.CloseParen, token.Position);
                    return inner;
                default:
                    throw new FormulaException(FormulaErrors.Invalid, token.Position);
            }
        }

        private FormulaNode Name(FormulaToken token)
        {
            for (var i = 0; i < variables.Count; i++)
            {
                if (string.Equals(variables[i], token.Text, StringComparison.Ordinal))
                {
                    Used.Add(token.Text);
                    return new VariableNode(i);
                }
            }

            if (FormulaFunction.Constants.TryGetValue(token.Text, out var constant))
            {
                return new NumberNode(constant, token.Text.ToLowerInvariant());
            }

            throw new FormulaException(
                FormulaFunction.All.ContainsKey(token.Text) ? FormulaErrors.Invalid : FormulaErrors.UnknownVariable,
                token.Position);
        }

        private FormulaNode ParseCall(FormulaToken name)
        {
            if (!FormulaFunction.All.TryGetValue(name.Text, out var function))
            {
                throw new FormulaException(FormulaErrors.UnknownFunction, name.Position);
            }

            var open = Advance();
            var arguments = new List<FormulaNode> { ParseExpression() };
            while (Current.Kind == FormulaTokenKind.Comma)
            {
                Advance();
                arguments.Add(ParseExpression());
            }

            Expect(FormulaTokenKind.CloseParen, open.Position);
            if (arguments.Count < function.MinArgs || arguments.Count > function.MaxArgs)
            {
                throw new FormulaException(FormulaErrors.ArgumentCount, name.Position);
            }

            return Checked(new CallNode(function, [.. arguments]), name.Position);
        }

        private void Expect(FormulaTokenKind kind, int openedAt)
        {
            if (Current.Kind == kind)
            {
                Advance();
                return;
            }

            throw Current.Kind == FormulaTokenKind.End
                ? new FormulaException(FormulaErrors.UnbalancedParentheses, openedAt)
                : new FormulaException(FormulaErrors.Invalid, Current.Position);
        }

        private void Enter()
        {
            if (++_recursion > MaxRecursion)
            {
                throw new FormulaException(FormulaErrors.TooDeep, Current.Position);
            }
        }

        private static FormulaNode Checked(FormulaNode node, int position)
        {
            if (node.Depth > MaxDepth)
            {
                throw new FormulaException(FormulaErrors.TooDeep, position);
            }

            return node.Size > MaxNodes ? throw new FormulaException(FormulaErrors.TooComplex, position) : node;
        }

        private bool IsOperator(char op) =>
            Current.Kind == FormulaTokenKind.Operator && Current.Text[0] == op;

        private FormulaToken Advance() => tokens[_index++];
    }
}
