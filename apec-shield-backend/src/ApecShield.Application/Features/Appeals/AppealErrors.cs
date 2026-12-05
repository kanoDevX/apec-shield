using ApecShield.Application.Common.Results;
using ApecShield.Domain.Appeals;

namespace ApecShield.Application.Features.Appeals;

public static class AppealErrors
{
    public const string NotFoundCode = "APPEAL_NOT_FOUND";
    public const string ReviewNotVisibleCode = "APPEAL_REVIEW_NOT_VISIBLE";
    public const string QuestionUnknownCode = "APPEAL_QUESTION_UNKNOWN";
    public const string OpenExistsCode = "APPEAL_ALREADY_OPEN";

    public static Error NotFound { get; } = Error.NotFound(NotFoundCode);

    public static Error WindowClosed { get; } = Error.Conflict(AppealWindow.ClosedCode);

    public static Error Disabled { get; } = Error.Conflict(AppealWindow.DisabledCode);

    public static Error ReviewNotVisible { get; } = Error.Conflict(ReviewNotVisibleCode);

    public static Error QuestionUnknown { get; } = Error.Validation(QuestionUnknownCode);

    public static Error OpenExists { get; } = Error.Conflict(OpenExistsCode);
}
