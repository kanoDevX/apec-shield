using System.Text.Json;

namespace ApecShield.IntegrationTests.Scenario;

/// <summary>
/// The ten questions of the scenario (one point each, eight question types) and how a well-prepared student
/// answers each of them from what the exam API serves (opaque per-attempt ids, shuffled order).
/// </summary>
public static class ScenarioQuestions
{
    public const int Count = 10;

    public static IReadOnlyList<object> Bodies { get; } =
    [
        Choice("SingleChoice", "Q01 Unit of permeability?", ("Darcy", true), ("Pascal", false), ("Kelvin", false)),
        Choice("SingleChoice", "Q02 Main component of natural gas?", ("Methane", true), ("Propane", false)),
        Choice("MultipleChoice", "Q03 Reservoir rocks?", ("Yes: sandstone", true), ("Yes: limestone", true), ("Shale cap", false)),
        new { type = "TrueFalse", text = "Q04 Oil is lighter than water.", points = 1, answerKey = new { type = "trueFalse", value = true } },
        new { type = "TrueFalse", text = "Q05 Mud weight is irrelevant for kicks.", points = 1, answerKey = new { type = "trueFalse", value = false } },
        new
        {
            type = "ShortAnswer", text = "Q06 Ratio of pore volume to bulk volume?", points = 1,
            answerKey = new { type = "shortAnswer", accepted = new[] { "porosity" } },
        },
        new { type = "Numeric", text = "Q07 g in m/s2?", points = 1, answerKey = new { type = "numeric", value = 9.81m, tolerance = 0.01m } },
        new
        {
            type = "FillInTheBlanks", text = "Q08 Pressure is measured in [[b1]].", points = 1,
            answerKey = new { type = "fillInTheBlanks", blanks = new[] { new { id = "b1", accepted = new[] { "Pa" } } } },
        },
        Choice("Ordering", "Q09 Order the well operations.", ("1 Spud", false), ("2 Drill", false), ("3 Case", false)),
        new
        {
            type = "Matching", text = "Q10 Match the property.", points = 1,
            answerKey = new
            {
                type = "matching",
                pairs = new[] { new { id = "p1", left = "Porosity", right = "Pore volume" }, new { id = "p2", left = "Permeability", right = "Flow" } },
            },
        },
    ];

    private static readonly Dictionary<string, string> MatchingKey = new(StringComparer.Ordinal)
    {
        ["Porosity"] = "Pore volume",
        ["Permeability"] = "Flow",
    };

    /// <summary>The correct answer to a served question, in the request shape of <c>PUT .../answer</c>.</summary>
    public static object CorrectAnswer(JsonElement question)
    {
        var text = question.GetProperty("text").GetString()!;
        var options = question.GetProperty("options").EnumerateArray().ToList();
        return text[..3] switch
        {
            "Q01" or "Q02" => new { type = "singleChoice", optionId = IdOf(options, t => t is "Darcy" or "Methane") },
            "Q03" => new { type = "multipleChoice", optionIds = options.Where(o => Text(o).StartsWith("Yes", StringComparison.Ordinal)).Select(Id).ToList() },
            "Q04" => new { type = "trueFalse", value = true },
            "Q05" => new { type = "trueFalse", value = false },
            "Q06" => new { type = "shortAnswer", text = "Porosity" },
            "Q07" => new { type = "numeric", value = 9.81m },
            "Q08" => new { type = "fillInTheBlanks", blanks = new Dictionary<string, string>(StringComparer.Ordinal) { ["b1"] = "Pa" } },
            "Q09" => new { type = "ordering", optionIds = options.OrderBy(Text, StringComparer.Ordinal).Select(Id).ToList() },
            "Q10" => Matching(options, question.GetProperty("matchTargets").EnumerateArray().ToList()),
            _ => throw new InvalidOperationException("Unknown scenario question " + text),
        };
    }

    private static object Matching(List<JsonElement> lefts, List<JsonElement> targets) => new
    {
        type = "matching",
        pairs = lefts.ToDictionary(Id, l => IdOf(targets, t => string.Equals(t, MatchingKey[Text(l)], StringComparison.Ordinal)),
            StringComparer.Ordinal),
    };

    private static object Choice(string type, string text, params (string Text, bool IsCorrect)[] options) => new
    {
        type,
        text,
        points = 1,
        options = options.Select(o => new { text = o.Text, isCorrect = o.IsCorrect }).ToList(),
        answerKey = new { type = "choice" },
    };

    private static string Text(JsonElement option) => option.GetProperty("text").GetString()!;

    private static string Id(JsonElement option) => option.GetProperty("id").GetString()!;

    private static string IdOf(List<JsonElement> options, Func<string, bool> match) => Id(options.Single(o => match(Text(o))));
}
