using ApecShield.Infrastructure.Content;

namespace ApecShield.UnitTests.Content;

/// <summary>XSS vectors from the OWASP filter-evasion cheat sheet must not survive sanitization.</summary>
public sealed class RichTextSanitizerTests
{
    private readonly HtmlRichTextSanitizer _sanitizer = new();

    public static TheoryData<string> Payloads => new()
    {
        "<img src=x onerror=alert(1)>",
        "<a href=\"javascript:alert(1)\">click</a>",
        "<script>alert(1)</script>",
        "<SCRIPT SRC=//xss.example/xss.js></SCRIPT>",
        "<svg/onload=alert(1)>",
        "<body onload=alert(1)>",
        "<iframe src=\"javascript:alert(1)\"></iframe>",
        "<div style=\"background:url(javascript:alert(1))\">x</div>",
        "<p style=\"expression(alert(1))\">x</p>",
        "<a href=\"data:text/html;base64,PHNjcmlwdD5hbGVydCgxKTwvc2NyaXB0Pg==\">x</a>",
        "<IMG SRC=JaVaScRiPt:alert('XSS')>",
        "<IMG SRC=&#106;&#97;&#118;&#97;&#115;&#99;&#114;&#105;&#112;&#116;&#58;&#97;&#108;&#101;&#114;&#116;&#40;&#39;&#88;&#83;&#83;&#39;&#41;>",
        "<object data=\"javascript:alert(1)\"></object>",
        "<embed src=\"javascript:alert(1)\">",
        "<math><mtext><table><mglyph><style><img src=x onerror=alert(1)></style></mglyph></table></mtext></math>",
        "<form action=\"javascript:alert(1)\"><input type=submit></form>",
        "<details open ontoggle=alert(1)>",
        "<span onmouseover=\"alert(1)\" class=\"math\">x</span>",
        "<b onclick=alert(1)>bold</b>",
        "<<script>script>alert(1)<</script>/script>",
        "<meta http-equiv=\"refresh\" content=\"0;url=javascript:alert(1)\">",
        "<link rel=stylesheet href=\"javascript:alert(1)\">",
        "<table background=\"javascript:alert(1)\"><tr><td>x</td></tr></table>",
        "<a href=\"&#x6A;avascript:alert(1)\">x</a>",
    };

    [Theory]
    [MemberData(nameof(Payloads))]
    public void Payload_IsNeutralized(string payload)
    {
        var output = _sanitizer.Sanitize(payload).ToLowerInvariant();

        output.ShouldNotContain("<script");
        output.ShouldNotContain("javascript:");
        output.ShouldNotContain("onerror");
        output.ShouldNotContain("onload");
        output.ShouldNotContain("onclick");
        output.ShouldNotContain("onmouseover");
        output.ShouldNotContain("ontoggle");
        output.ShouldNotContain("<img");
        output.ShouldNotContain("<iframe");
        output.ShouldNotContain("<svg");
        output.ShouldNotContain("<a ");
        output.ShouldNotContain("style=");
        output.ShouldNotContain("data:");
    }

    [Fact]
    public void AllowedFormatting_IsKept()
    {
        const string html = "<p>H<sub>2</sub>O is <b>water</b>, <i>E</i>=<span class=\"math\">mc^2</span></p>" +
                            "<table><tbody><tr><td colspan=\"2\">x</td></tr></tbody></table><pre><code>x = 1</code></pre>";

        _sanitizer.Sanitize(html).ShouldBe(html);
    }

    [Fact]
    public void ClassOtherThanMath_IsRemoved() =>
        _sanitizer.Sanitize("<span class=\"evil\">x</span><p class=\"math\">y</p>").ShouldBe("<span>x</span><p>y</p>");

    [Fact]
    public void UnknownWrappers_KeepTheirText_ScriptContentIsDropped() =>
        _sanitizer.Sanitize("<div>Pasted <font>text</font></div><script>steal()</script>").ShouldBe("Pasted text");

    [Fact]
    public void PlainText_StripsAllMarkup() =>
        _sanitizer.ToPlainText("<b>Na</b>Cl<script>x()</script>").ShouldBe("NaCl");
}
