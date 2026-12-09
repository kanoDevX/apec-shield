using System.Text;
using System.Text.RegularExpressions;
using ApecShield.Infrastructure.Admin.BulkImport;

namespace ApecShield.UnitTests.Admin;

public sealed class CredentialSlipRendererTests
{
    private static string Render(int count) =>
        Encoding.UTF8.GetString(CredentialSlipRenderer.Render(
            [.. Enumerable.Range(1, count).Select(i => new CredentialSlipRenderer.Entry($"Student {i}", "ТЭ-25-1", $"student.{i}", "Pa55<word>"))],
            "kk", "https://shield.example", "APEC"));

    [Fact]
    public void PutsEightCardsOnEachA4Sheet()
    {
        var html = Render(17);

        Regex.Count(html, "<div class=\"sheet\">").ShouldBe(3);
        Regex.Count(html, "<section class=\"card\">").ShouldBe(17);
        html.ShouldContain("@page{size:A4");
        html.ShouldContain("dashed");
    }

    [Fact]
    public void EncodesUserData()
    {
        var html = Render(1);

        html.ShouldNotContain("Pa55<word>");
        html.ShouldContain("Pa55&lt;word&gt;");
        html.ShouldContain("<html lang=\"kk\">");
    }
}
