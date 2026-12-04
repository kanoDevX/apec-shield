namespace ApecShield.Infrastructure.Interop;

/// <summary>Stable codes of the import report and of file-level errors.</summary>
internal static class InteropCodes
{
    public const string FileInvalid = "IMPORT_FILE_INVALID";
    public const string FileTooLarge = "IMPORT_FILE_TOO_LARGE";
    public const string XmlInvalid = "IMPORT_XML_INVALID";
    public const string DtdForbidden = "IMPORT_XML_DTD_FORBIDDEN";
    public const string ArchiveUnsafe = "IMPORT_ARCHIVE_UNSAFE";
    public const string EncodingInvalid = "IMPORT_ENCODING_INVALID";
    public const string TooManyQuestions = "IMPORT_TOO_MANY_QUESTIONS";
    public const string ExportNotSupported = "EXPORT_FORMAT_NOT_SUPPORTED";

    // Unsupported items
    public const string TypeNotSupported = "TYPE_NOT_SUPPORTED";
    public const string CalculatedMultiNotSupported = "CALCULATED_MULTI_NOT_SUPPORTED";
    public const string CalculatedTextFormula = "CALCULATED_TEXT_FORMULA_NOT_SUPPORTED";
    public const string NotAQuestion = "NOT_A_QUESTION";
    public const string ParseError = "PARSE_ERROR";

    // Losses
    public const string FeedbackDropped = "FEEDBACK_DROPPED";
    public const string PartialCreditDropped = "PARTIAL_CREDIT_DROPPED";
    public const string NegativeMarksDropped = "NEGATIVE_MARKS_DROPPED";
    public const string ExtraImagesDropped = "EXTRA_IMAGES_DROPPED";
    public const string ImageMissing = "IMAGE_MISSING";
    public const string PointsRounded = "POINTS_ROUNDED";
    public const string DistractorsDropped = "DISTRACTORS_DROPPED";
    public const string WildcardNotSupported = "WILDCARD_NOT_SUPPORTED";
    public const string EmbeddedChoiceAsText = "EMBEDDED_CHOICE_AS_TEXT";
    public const string EmbeddedNumericAsText = "EMBEDDED_NUMERIC_AS_TEXT";
    public const string ImagesInOptionsDropped = "IMAGES_IN_OPTIONS_DROPPED";
    public const string UnitsSimplified = "UNITS_SIMPLIFIED";
    public const string TextFormatSimplified = "TEXT_FORMAT_SIMPLIFIED";
    public const string SharedDatasetAsPrivate = "SHARED_DATASET_AS_PRIVATE";
    public const string SignificantFiguresAsDecimals = "SIGNIFICANT_FIGURES_AS_DECIMALS";
    public const string GeometricToleranceAsRelative = "GEOMETRIC_TOLERANCE_AS_RELATIVE";
    public const string DistributionSimplified = "DISTRIBUTION_SIMPLIFIED";
    public const string DecimalsLimited = "DECIMALS_LIMITED";
}
