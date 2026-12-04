using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace ApecShield.Infrastructure.Interop;

/// <summary>
/// Secure XML loading for imports (spec §10 #05): DTDs are refused (so no external entities, no entity expansion
/// "billion laughs"), no resolver can fetch anything, and the document size is capped.
/// </summary>
internal static class SafeXml
{
    private static readonly XmlReaderSettings Settings = new()
    {
        DtdProcessing = DtdProcessing.Prohibit,
        XmlResolver = null,
        MaxCharactersInDocument = InteropLimits.MaxXmlCharacters,
        MaxCharactersFromEntities = 0,
        IgnoreProcessingInstructions = true,
        IgnoreComments = true,
        CloseInput = true,
    };

    public static XDocument Load(ReadOnlyMemory<byte> bytes)
    {
        // Refuse a DOCTYPE outright with a clear code (the reader would refuse it too).
        var head = Encoding.UTF8.GetString(bytes.Span[..Math.Min(bytes.Length, 4096)]);
        if (head.Contains("<!DOCTYPE", StringComparison.OrdinalIgnoreCase) || head.Contains("<!ENTITY", StringComparison.OrdinalIgnoreCase))
        {
            throw new InteropFormatException(InteropCodes.DtdForbidden, "Documents with a DTD or entities are not accepted.");
        }

        try
        {
            using var reader = XmlReader.Create(new MemoryStream(bytes.ToArray(), writable: false), Settings);
            return XDocument.Load(reader, LoadOptions.None);
        }
        catch (XmlException ex)
        {
            throw new InteropFormatException(InteropCodes.XmlInvalid, "The XML is not well formed or not allowed.", ex);
        }
    }
}
