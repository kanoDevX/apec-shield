using ApecShield.Application.Features.Compliance;
using ApecShield.Domain.Compliance;
using ApecShield.Domain.Questions;
using ApecShield.Infrastructure.Admin.BulkImport;
using ApecShield.Infrastructure.Compliance;
using ApecShield.Infrastructure.Compliance.Legal;
using ApecShield.Infrastructure.Notifications.Email;
using ApecShield.Infrastructure.Options;

namespace ApecShield.UnitTests.Platform;

/// <summary>Backend prompt 16: cookie registry, legal templates and rendering, unsubscribe tokens, deadlines, alt text.</summary>
public sealed class LegalPrivacyComplianceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 4, 9, 0, 0, TimeSpan.Zero); // a Friday

    [Fact]
    public void CookieRegistry_HasOnlyStrictlyNecessaryCookies_AndNoOtherCategoryExists()
    {
        // Adding an analytics/marketing category must fail CI until an opt-in consent banner exists (spec §14 #05).
        Enum.GetNames<CookieCategory>().ShouldBe([nameof(CookieCategory.StrictlyNecessary)]);
        CookieRegistry.Cookies.ShouldAllBe(c => c.Category == CookieCategory.StrictlyNecessary);
        CookieRegistry.Cookies.Select(c => c.Name).ShouldBeUnique();
        CookieRegistry.Cookies.ShouldAllBe(c => c.Purpose.Length > 10 && c.Lifetime.Length > 0);
    }

    [Fact]
    public void CookieRegistry_ReportsUnregisteredCookies_FromSetCookieHeaders()
    {
        CookieRegistry.Unregistered(
        [
            "as_access=abc; path=/; secure; httponly; samesite=strict",
            "XSRF-TOKEN=t; path=/; secure; samesite=strict",
            "_ga=GA1.1; path=/; max-age=63072000",
        ]).ShouldBe(["_ga"]);
        CookieRegistry.Unregistered(["as_refresh=; expires=Thu, 01 Jan 1970 00:00:00 GMT"]).ShouldBeEmpty();
    }

    [Fact]
    public void LegalMarkdown_IsSanitised_AndPlaceholdersAreFilledOrVisiblyMarked()
    {
        var html = LegalMarkdownRenderer.Render(
            "# {{College.LegalName}}\n\n<script>alert(1)</script> [x](javascript:alert(1)) [ok](https://apec.kz) BIN {{College.Bin}}",
            new Dictionary<string, string>(StringComparer.Ordinal) { ["College.LegalName"] = "APEC" });

        html.ShouldContain("<h1");
        html.ShouldContain("APEC");
        html.ShouldNotContain("<script", Case.Insensitive);
        html.ShouldNotContain("javascript:", Case.Insensitive);
        html.ShouldContain("href=\"https://apec.kz\"");
        html.ShouldContain("[not set: College.Bin]");
    }

    [Theory]
    [InlineData(LegalDocumentKind.Privacy, "College.LegalName,College.Address,College.Bin,College.DpoContact")]
    [InlineData(LegalDocumentKind.Terms, "College.LegalName,College.Address,College.Bin")]
    [InlineData(LegalDocumentKind.Cookies, "CookieTable,College.SupportEmail")]
    public void LegalTemplates_ExistInThreeLanguages_WithTheirPlaceholders(LegalDocumentKind kind, string required)
    {
        foreach (var language in LegalTemplates.Languages)
        {
            var (title, body) = LegalTemplates.Load(kind, language);
            title.ShouldNotBeNullOrWhiteSpace();
            var placeholders = LegalMarkdownRenderer.Placeholders(body);
            foreach (var key in required.Split(','))
            {
                placeholders.ShouldContain(key, $"{kind}/{language}");
            }
        }
    }

    [Fact]
    public void Terms_SayTheServiceIsFree_AndCarryTheAcademicIntegrityRules()
    {
        string[] free = ["free of charge", "бесплатн", "тегін"];
        for (var i = 0; i < LegalTemplates.Languages.Count; i++)
        {
            var (_, body) = LegalTemplates.Load(LegalDocumentKind.Terms, LegalTemplates.Languages[i]);
            body.ShouldContain(free[i], Case.Insensitive);
            LegalMarkdownRenderer.Placeholders(body).ShouldContain("AcademicIntegrityRules");
        }
    }

    [Fact]
    public void UnsubscribeToken_RoundTrips_ExpiresAfter60Days_AndRejectsTampering()
    {
        var tokens = new UnsubscribeTokens(Microsoft.Extensions.Options.Options.Create(
            new SecurityOptions { IpHashKey = Convert.ToBase64String(Enumerable.Range(1, 32).Select(i => (byte)i).ToArray()) }));
        var user = Guid.NewGuid();
        var token = tokens.Create(user, UnsubscribeTokens.AllEvents, Now);

        tokens.Read(token, Now.AddDays(59)).ShouldBe((user, UnsubscribeTokens.AllEvents));
        tokens.Read(token, Now.AddDays(60).AddSeconds(1)).ShouldBeNull();
        tokens.Read(token[..^2] + (token[^2] == 'A' ? "B" : "A") + token[^1], Now).ShouldBeNull();
        tokens.Read("not-a-token", Now).ShouldBeNull();
        tokens.Read(null, Now).ShouldBeNull();
    }

    [Fact]
    public void DataRequestDeadline_CountsWorkingDaysOnly()
    {
        DataRequestTexts.AddWorkingDays(Now, 1).DayOfWeek.ShouldBe(DayOfWeek.Monday);
        DataRequestTexts.AddWorkingDays(Now, 10).ShouldBe(Now.AddDays(14));
        DataRequestTexts.AddWorkingDays(Now, 0).ShouldBe(Now);
    }

    [Theory]
    [InlineData("", false)]
    [InlineData("no", false)]
    [InlineData("нет", false)]
    [InlineData("жоқ", false)]
    [InlineData("YES", true)]
    [InlineData("да", true)]
    [InlineData("иә", true)]
    [InlineData("1", true)]
    [InlineData("maybe", null)]
    public void BulkImport_IsMinorColumn_AcceptsYesNoInThreeLanguages(string value, bool? expected) =>
        StudentFileReader.ParseMinor(value).ShouldBe(expected);

    [Theory]
    [InlineData(null, false)]
    [InlineData("Ок", false)]
    [InlineData(QuestionImageRules.AltTextPlaceholder, false)]
    [InlineData("A right triangle with sides 3, 4 and 5", true)]
    public void AltText_MustBeFiveTo250Characters_AndNotThePlaceholder(string? altText, bool usable) =>
        QuestionImageRules.IsUsable(altText).ShouldBe(usable);
}
