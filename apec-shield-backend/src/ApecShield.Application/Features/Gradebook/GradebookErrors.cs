namespace ApecShield.Application.Features.Gradebook;

public static class GradebookErrors
{
    public const string ScaleNotFoundCode = "GRADING_SCALE_NOT_FOUND";
    public const string ScaleNameTakenCode = "GRADING_SCALE_NAME_TAKEN";
    public const string ScaleInUseCode = "GRADING_SCALE_IN_USE";
    public const string ScaleDefaultCode = "GRADING_SCALE_IS_DEFAULT";
    public const string ItemTestInvalidCode = "GRADEBOOK_TEST_INVALID";
    public const string ItemDuplicateCode = "GRADEBOOK_TEST_DUPLICATE";
    public const string ItemNotFoundCode = "GRADEBOOK_ITEM_NOT_FOUND";
    public const string StudentNotInModuleCode = "GRADEBOOK_STUDENT_NOT_IN_MODULE";
    public const string WeightsNot100Code = "GRADEBOOK_WEIGHTS_NOT_100";
}
