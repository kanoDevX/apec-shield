using ApecShield.Application.Common;
using ApecShield.Application.Common.Results;

namespace ApecShield.Api.Endpoints.Content;

/// <summary>The optional <c>lang</c> query of exports and documents (defaults to the caller's UI language).</summary>
internal static class DocumentLanguage
{
    public const string QueryInvalidCode = "DOCUMENT_QUERY_INVALID";

    public static bool TryResolve(string? lang, string fallback, out string language, out Error? error)
    {
        if (lang is not null && !LanguageCodes.IsSupported(lang))
        {
            language = fallback;
            error = Error.Validation(QueryInvalidCode, [new FieldError("lang", "UNKNOWN_VALUE")]);
            return false;
        }

        language = lang ?? fallback;
        error = null;
        return true;
    }
}
