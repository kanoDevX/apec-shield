using System.IO.Compression;
using System.Text;
using ApecShield.Infrastructure.Interop;
using ApecShield.Infrastructure.Interop.ApecJson;
using ApecShield.Infrastructure.Interop.Moodle;
using ApecShield.Infrastructure.Interop.Qti;

namespace ApecShield.UnitTests.Interop;

/// <summary>Spec §10 #05: XXE, entity expansion and archive bombs are refused before any question is read.</summary>
public sealed class InteropSecurityTests
{
    private const string Xxe = """
        <?xml version="1.0" encoding="UTF-8"?>
        <!DOCTYPE quiz [ <!ENTITY xxe SYSTEM "file:///c:/windows/win.ini"> ]>
        <quiz><question type="truefalse"><name><text>&xxe;</text></name>
        <questiontext><text>&xxe;</text></questiontext>
        <answer fraction="100"><text>true</text></answer></question></quiz>
        """;

    private const string BillionLaughs = """
        <?xml version="1.0"?>
        <!DOCTYPE lolz [
          <!ENTITY lol "lol">
          <!ENTITY lol2 "&lol;&lol;&lol;&lol;&lol;&lol;&lol;&lol;&lol;&lol;">
          <!ENTITY lol3 "&lol2;&lol2;&lol2;&lol2;&lol2;&lol2;&lol2;&lol2;&lol2;&lol2;">
        ]>
        <quiz><question type="essay"><questiontext><text>&lol3;</text></questiontext></question></quiz>
        """;

    [Fact]
    public void MoodleXml_WithExternalEntity_IsRejected() =>
        Should.Throw<InteropFormatException>(() => new MoodleXmlConverter().Parse(InteropSamples.Utf8(Xxe)))
            .Code.ShouldBe(InteropCodes.DtdForbidden);

    [Fact]
    public void MoodleXml_WithEntityExpansion_IsRejected() =>
        Should.Throw<InteropFormatException>(() => new MoodleXmlConverter().Parse(InteropSamples.Utf8(BillionLaughs)))
            .Code.ShouldBe(InteropCodes.DtdForbidden);

    [Fact]
    public void Dtd_AfterTheFirstBytes_IsStillRejectedByTheReader()
    {
        var padded = "<?xml version=\"1.0\"?>\n<!--" + new string(' ', 8000) + "-->\n" + Xxe[(Xxe.IndexOf('\n', StringComparison.Ordinal) + 1)..];

        var error = Should.Throw<InteropFormatException>(() => new MoodleXmlConverter().Parse(InteropSamples.Utf8(padded)));

        error.Code.ShouldBe(InteropCodes.XmlInvalid);
    }

    [Fact]
    public void QtiPackage_WithDtdInAnItem_IsRejected()
    {
        var item = Xxe.Replace("quiz", "assessmentItem", StringComparison.Ordinal);
        var package = Zip(("imsmanifest.xml", Manifest("item.xml")), ("item.xml", Encoding.UTF8.GetBytes(item)));

        Should.Throw<InteropFormatException>(() => new Qti21Converter().Parse(package)).Code.ShouldBe(InteropCodes.DtdForbidden);
    }

    [Fact]
    public void ZipBomb_IsRejected()
    {
        var package = Zip(("questions.asq.json", new byte[20 * 1024 * 1024]));

        Should.Throw<InteropFormatException>(() => new ApecJsonConverter().Parse(package)).Code.ShouldBe(InteropCodes.ArchiveUnsafe);
    }

    [Fact]
    public void QtiImagePath_CannotLeaveThePackage()
    {
        var item = """
            <assessmentItem xmlns="http://www.imsglobal.org/xsd/imsqti_v2p1" identifier="I1" title="T">
              <responseDeclaration identifier="RESPONSE" cardinality="single" baseType="identifier">
                <correctResponse><value>TRUE</value></correctResponse></responseDeclaration>
              <itemBody><p>Вопрос</p><p><img src="../../../secret.png" alt=""/></p>
                <choiceInteraction responseIdentifier="RESPONSE" maxChoices="1">
                  <simpleChoice identifier="TRUE">Верно</simpleChoice><simpleChoice identifier="FALSE">Неверно</simpleChoice>
                </choiceInteraction></itemBody>
            </assessmentItem>
            """;
        var package = Zip(("imsmanifest.xml", Manifest("items/item.xml")), ("items/item.xml", Encoding.UTF8.GetBytes(item)));

        var parsed = new Qti21Converter().Parse(package).Single();

        parsed.Question!.Image.ShouldBeNull();
        parsed.Notes.ShouldContain(InteropCodes.ImageMissing);
    }

    private static byte[] Manifest(string href) => Encoding.UTF8.GetBytes($"""
        <manifest xmlns="http://www.imsglobal.org/xsd/imscp_v1p1" identifier="M">
          <resources><resource identifier="R1" type="imsqti_item_xmlv2p1" href="{href}"/></resources>
        </manifest>
        """);

    internal static byte[] Zip(params (string Name, byte[] Content)[] entries)
    {
        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, content) in entries)
            {
                using var stream = zip.CreateEntry(name, CompressionLevel.Optimal).Open();
                stream.Write(content);
            }
        }

        return buffer.ToArray();
    }
}
