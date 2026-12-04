using ApecShield.Application.Features.Export;

namespace ApecShield.UnitTests.Results;

public sealed class SpreadsheetTextTests
{
    [Theory]
    [InlineData("=HYPERLINK(\"http://x\",\"y\")", "'=HYPERLINK(\"http://x\",\"y\")")]
    [InlineData("+7 701 000 00 00", "'+7 701 000 00 00")]
    [InlineData("-1", "'-1")]
    [InlineData("@SUM(A1)", "'@SUM(A1)")]
    [InlineData("\tcmd", "'\tcmd")]
    [InlineData("\rcmd", "'\rcmd")]
    [InlineData("Әлия Нұрланқызы", "Әлия Нұрланқызы")]
    [InlineData("a=b", "a=b")]
    [InlineData(null, "")]
    public void Neutralise_PrefixesDangerousLeadingCharacters(string? value, string expected) =>
        SpreadsheetText.Neutralise(value).ShouldBe(expected);

    [Fact]
    public void CsvField_QuotesAndNeutralises()
    {
        SpreadsheetText.CsvField("=cmd|' /C calc'!A0").ShouldBe("'=cmd|' /C calc'!A0");
        SpreadsheetText.CsvField("Ivanov, Ivan").ShouldBe("\"Ivanov, Ivan\"");
        SpreadsheetText.CsvField("say \"hi\"").ShouldBe("\"say \"\"hi\"\"\"");
        SpreadsheetText.CsvField("=1+1,2").ShouldBe("\"'=1+1,2\"");
    }

    [Theory]
    [InlineData("Мұнай геологиясы: аралық тест", "APEC-Shield_Мұнай_геологиясы_аралық_тест_2026-12-04.xlsx")]
    [InlineData("../../etc/passwd", "APEC-Shield_etc_passwd_2026-12-04.xlsx")]
    [InlineData("\"; rm -rf /", "APEC-Shield_rm_-rf_2026-12-04.xlsx")]
    [InlineData("???", "APEC-Shield_Test_2026-12-04.xlsx")]
    public void FileName_KeepsLettersDigitsDashAndUnderscoreOnly(string title, string expected) =>
        SpreadsheetText.FileName(title, new DateOnly(2026, 12, 4), "xlsx").ShouldBe(expected);
}
