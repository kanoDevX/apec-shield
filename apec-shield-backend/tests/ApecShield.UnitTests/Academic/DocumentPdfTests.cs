using System.Text;
using ApecShield.Domain.Integrity;
using ApecShield.Infrastructure.Documents;
using ApecShield.Infrastructure.Documents.Pdf;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;
using SkiaSharp;

namespace ApecShield.UnitTests.Academic;

public sealed class DocumentPdfTests
{
    private const string KazakhLetters = "ӘәҒғҚқҢңӨөҰұҮүҺһІі";

    private static DocumentStamp Stamp() => new("APEC Petrotechnic Higher College", "ERS-20261205-3F9A1C2B",
        "https://exam.example.test/api/v1/documents/verify/0b6f4b1e-8d5e-4e0f-9a0e-1f2d3c4b5a69",
        new DateTimeOffset(2026, 12, 5, 9, 30, 0, TimeSpan.Zero), "Әлия Сейтқали", TimeZoneInfo.Utc);

    [Theory]
    [InlineData(NotoFontResolver.RegularFace)]
    [InlineData(NotoFontResolver.BoldFace)]
    public void EmbeddedFont_CoversKazakhAndCyrillic(string face)
    {
        using var typeface = SKTypeface.FromStream(new MemoryStream(NotoFontResolver.Load(face)));
        typeface.ShouldNotBeNull();
        using var font = new SKFont(typeface);
        font.ContainsGlyphs(KazakhLetters + "АБВЖЩЭЮЯабвжщэюя").ShouldBeTrue();
    }

    [Fact]
    public void ExamRecordSheet_RendersAPdfWithTheEmbeddedFont()
    {
        var data = new ExamRecordData("Мұнай геологиясы", "GEO-101", "Күз 2026", "Аралық бақылау", ["Әлия Сейтқали"],
            new DateTimeOffset(2026, 12, 1, 4, 0, 0, TimeSpan.Zero),
        [
            new ExamRecordRow("Нұрлан Өтепов", "НГ-21", new GradeLine(19, 20, 95, "A", 5, RecordStatus.Completed)),
            new ExamRecordRow("Ғалым Қасымов", "НГ-21", new GradeLine(null, null, null, null, null, RecordStatus.Absent)),
        ]);

        var pdf = ExamRecordSheetPdf.Render(data, Stamp(), DocumentText.For("kk"));

        Encoding.ASCII.GetString(pdf, 0, 5).ShouldBe("%PDF-");
        var fonts = EmbeddedFonts(pdf); // subset names such as "/ABCDEF+Noto Sans Regular" and "/GHIJKL+Noto Sans,Bold"
        fonts.ShouldContain(name => name.Contains("+Noto Sans Regular", StringComparison.Ordinal));
        fonts.ShouldContain(name => name.Contains("+Noto Sans,Bold", StringComparison.Ordinal));
    }

    /// <summary>Font names of the descriptors that carry an embedded TrueType program (<c>/FontFile2</c>).</summary>
    private static List<string> EmbeddedFonts(byte[] pdf)
    {
        using var document = PdfReader.Open(new MemoryStream(pdf), PdfDocumentOpenMode.Import);
        return document.Internals.GetAllObjects().OfType<PdfDictionary>()
            .Where(d => string.Equals(d.Elements.GetName("/Type"), "/FontDescriptor", StringComparison.Ordinal) && d.Elements.ContainsKey("/FontFile2"))
            .Select(d => d.Elements.GetName("/FontName"))
            .ToList();
    }

    [Theory]
    [InlineData("en")]
    [InlineData("ru")]
    [InlineData("kk")]
    public void IncidentReport_RendersInEveryLanguage(string language)
    {
        var data = new IncidentData("Нұрлан Өтепов", "n.otepov", "НГ-21", "GEO-101 — Мұнай геологиясы", "Емтихан", 1,
            RecordStatus.Terminated, "ForceEnd", new DateTimeOffset(2026, 12, 1, 4, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 12, 1, 4, 40, 0, TimeSpan.Zero), 3,
            [new TimelineEntry(new DateTimeOffset(2026, 12, 1, 4, 10, 0, TimeSpan.Zero), "Tab", "warning")],
            new AiIntegritySummary(RiskLevel.High, 82, "Ұсыныс: қарау қажет.", ["FAST_ANSWERS (high)"], DateTimeOffset.UnixEpoch),
            TeacherVerdict.Confirmed, null);

        var pdf = IncidentReportPdf.Render(data, Stamp(), DocumentText.For(language));

        pdf.Length.ShouldBeGreaterThan(1000);
    }

    [Fact]
    public void Texts_AreLocalised_AndFallBackToEnglish()
    {
        DocumentText.For("kk")[DocumentText.IncidentTitle].ShouldBe("Бұзушылық туралы акт");
        DocumentText.For("ru")[DocumentText.ExamRecordTitle].ShouldBe("Экзаменационная ведомость");
        DocumentText.For("xx")[DocumentText.IncidentTitle].ShouldBe("Violation incident report");
        DocumentText.For("kk").Of("Violation", ApecShield.Domain.Attempts.ViolationType.TabHidden).ShouldBe("Қойындыны ауыстыру");
    }

    [Fact]
    public void Signals_AreParsedTolerantly()
    {
        IncidentDataLoader.Signals("""[{"Code":"FAST_ANSWERS","Severity":"high"},{"code":"IDLE"},{"x":1}]""")
            .ShouldBe(["FAST_ANSWERS (high)", "IDLE"]);
        IncidentDataLoader.Signals("not json").ShouldBeEmpty();
        IncidentDataLoader.Signals("{}").ShouldBeEmpty();
        IncidentDataLoader.Signals(null).ShouldBeEmpty();
    }

    [Fact]
    public void VerifyUrl_PointsToThePublicEndpoint() =>
        DocumentService.VerifyUrl("https://exam.example.test/", Guid.Empty)
            .ShouldBe("https://exam.example.test/api/v1/documents/verify/00000000-0000-0000-0000-000000000000");
}
