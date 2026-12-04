using System.Text;
using ApecShield.Infrastructure.Ai.Import;

namespace ApecShield.UnitTests.Ai;

public sealed class AiImportFileInspectorTests
{
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0x0D];
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0, 0x10];

    [Theory]
    [InlineData("questions.docx", "application/vnd.openxmlformats-officedocument.wordprocessingml.document")]
    [InlineData("QUESTIONS.DOCX", "application/vnd.openxmlformats-officedocument.wordprocessingml.document")]
    public void ValidDocx_IsAccepted(string name, string contentType)
    {
        var result = AiImportFileInspector.Inspect(OfficePackages.Docx(), name);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ContentType.ShouldBe(contentType);
    }

    [Fact]
    public void ValidXlsx_PdfImagesAndText_AreAccepted()
    {
        AiImportFileInspector.Inspect(OfficePackages.Xlsx(), "q.xlsx").IsSuccess.ShouldBeTrue();
        AiImportFileInspector.Inspect("%PDF-1.7\n..."u8, "q.pdf").Value.ContentType.ShouldBe("application/pdf");
        AiImportFileInspector.Inspect(Png, "scan.png").Value.ContentType.ShouldBe("image/png");
        AiImportFileInspector.Inspect(Jpeg, "scan.jpeg").Value.ContentType.ShouldBe("image/jpeg");
        AiImportFileInspector.Inspect("1. Вопрос?\nа) да"u8, "q.txt").Value.ContentType.ShouldBe("text/plain");
        AiImportFileInspector.Inspect("﻿text;a"u8, "q.csv").Value.ContentType.ShouldBe("text/csv");
        AiImportFileInspector.Inspect(Encoding.Unicode.GetPreamble().Concat(Encoding.Unicode.GetBytes("Сұрақ 1")).ToArray(), "q.txt")
            .IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void ZipBomb_IsRejected()
    {
        var result = AiImportFileInspector.Inspect(OfficePackages.ZipBombDocx(), "bomb.docx");

        result.IsSuccess.ShouldBeFalse();
        result.Error.Code.ShouldBe(AiImportFileInspector.ArchiveUnsafe);
    }

    [Fact]
    public void TooManyEntries_IsRejected() =>
        AiImportFileInspector.Inspect(OfficePackages.ManyEntriesDocx(AiImportFileInspector.MaxZipEntries + 1), "many.docx")
            .Error!.Code.ShouldBe(AiImportFileInspector.ArchiveUnsafe);

    [Theory]
    [MemberData(nameof(MacroWorkbooks))]
    public void MacroWorkbooks_AreRejected(byte[] content, string name) =>
        AiImportFileInspector.Inspect(content, name).Error!.Code.ShouldBe(AiImportFileInspector.MacrosNotAllowed);

    public static TheoryData<byte[], string> MacroWorkbooks() => new()
    {
        { OfficePackages.XlsxWithMacros(), "macro.xlsx" },
        { OfficePackages.Xlsm(), "renamed.xlsx" },
    };

    [Theory]
    [MemberData(nameof(Mismatches))]
    public void ContentThatDoesNotMatchTheExtension_IsRejected(byte[] content, string name) =>
        AiImportFileInspector.Inspect(content, name).Error!.Code.ShouldBe(AiImportFileInspector.ContentMismatch);

    public static TheoryData<byte[], string> Mismatches() => new()
    {
        { OfficePackages.Xlsx(), "workbook-renamed.docx" },
        { "%PDF-1.7"u8.ToArray(), "fake.docx" },
        { "plain text"u8.ToArray(), "fake.pdf" },
        { Png, "image.jpg" },
        { OfficePackages.Docx(), "archive.txt" },
        { "a\0b"u8.ToArray(), "nul.csv" },
        { [0x50, 0x4B, 0x03, 0x04, 1, 2, 3], "broken.docx" },
    };

    [Theory]
    [InlineData("tool.exe")]
    [InlineData("page.html")]
    [InlineData("image.webp")]
    [InlineData("noextension")]
    public void ExtensionsOutsideTheAllowList_AreRejected(string name) =>
        AiImportFileInspector.Inspect("%PDF-1.7"u8, name).Error!.Code.ShouldBe(AiImportFileInspector.TypeNotAllowed);

    [Fact]
    public void InvalidUtf8_IsRejectedAsEncodingError() =>
        AiImportFileInspector.Inspect(new byte[] { 0x41, 0xC3, 0x28 }, "bad.txt").Error!.Code
            .ShouldBe(AiImportFileInspector.EncodingInvalid);
}
