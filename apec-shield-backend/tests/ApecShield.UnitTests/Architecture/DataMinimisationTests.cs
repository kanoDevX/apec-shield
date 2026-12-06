using System.Text.RegularExpressions;
using ApecShield.Infrastructure.Compliance;

namespace ApecShield.UnitTests.Architecture;

/// <summary>
/// Spec §14 #07: no personal field the data inventory does not list. A property whose name looks like personal data the
/// platform decided not to collect fails the build unless it is allow-listed here with a reason, and the committed
/// <c>docs/DATA_INVENTORY.md</c> must match what the <c>[PersonalData]</c> attributes generate.
/// </summary>
public sealed partial class DataMinimisationTests
{
    /// <summary>Allowed matches: entity.property → why it exists.</summary>
    private static readonly Dictionary<string, string> AllowList = new(StringComparer.Ordinal)
    {
        ["AppUser.PhoneNumber"] = "ASP.NET Core Identity column; never written or read by the platform (always NULL).",
        ["AppUser.PhoneNumberConfirmed"] = "ASP.NET Core Identity column; always false.",
    };

    [Fact]
    public void NoEntityProperty_LooksLikeUncollectedPersonalData_UnlessAllowListed()
    {
        var offending = DataInventoryGenerator.DesignModel().GetEntityTypes()
            .Where(e => !e.HasSharedClrType)
            .SelectMany(e => e.GetProperties().Select(p => $"{e.ClrType.Name}.{p.Name}"))
            .Where(name => PersonalPattern().IsMatch(name.Split('.')[1]) && !AllowList.ContainsKey(name))
            .Distinct(StringComparer.Ordinal)
            .ToList();

        offending.ShouldBeEmpty("Remove the field or add it to the allow-list with a reason (and to the data inventory).");
    }

    [Fact]
    public void DataInventory_IsUpToDate_WithThePersonalDataAttributes()
    {
        var committed = File.ReadAllText(Path.Combine(FindRepositoryRoot(), "docs", "DATA_INVENTORY.md"));
        var generated = DataInventoryGenerator.Markdown(DataInventoryGenerator.DesignModel());

        Normalise(committed).ShouldBe(Normalise(generated),
            "Run `dotnet run --project tools/DataInventory` and commit docs/DATA_INVENTORY.md.");
    }

    [Fact]
    public void EveryInventoryEntry_HasAPurposeAndARetention()
    {
        var entries = DataInventoryGenerator.Entries(DataInventoryGenerator.DesignModel());
        entries.Count.ShouldBeGreaterThan(10);
        entries.ShouldAllBe(e => !string.IsNullOrWhiteSpace(e.Purpose) && !string.IsNullOrWhiteSpace(e.Retention));
    }

    private static string Normalise(string text) => text.ReplaceLineEndings("\n").Trim();

    [GeneratedRegex("Birth|Iin|Phone|Address|Passport|Photo|Location", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex PersonalPattern();

    private static string FindRepositoryRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "apec-shield-backend.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }
}
