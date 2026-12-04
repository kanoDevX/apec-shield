namespace ApecShield.Domain.Common;

/// <summary>Length and range limits shared by domain validation and the database mapping.</summary>
public static class DomainLimits
{
    public const int FullName = 150;
    public const int GroupName = 50;
    public const int SubjectName = 200;
    public const int ModuleCode = 30;
    public const int Description = 4000;
    public const int TestTitle = 200;
    public const int Instructions = 8000;
    public const int QuestionText = 20_000;
    public const int OptionText = 2000;
    public const int Explanation = 4000;
    public const int AltText = 300;
    public const int ShortAnswer = 200;
    public const int EssayAnswer = 5000;
    public const int TeacherComment = 2000;
    public const int Reason = 1000;
    public const int HashHex = 64;
    public const int UserAgent = 512;
    public const int EndedReason = 64;
    public const int SmallJson = 4000;
    public const int FileName = 255;
    public const int ContentType = 100;
    public const int ErrorCode = 64;
    public const int ModelName = 100;
    public const int AuditAction = 100;
    public const int EntityType = 100;
    public const int EntityId = 64;
    public const int AccessCodeHash = 200;
    public const int MaxDurationMinutes = 600;
    public const int MaxOptions = 20;
    public const int MaxQuestionsPerTest = 500;
    public const int CategoryName = 200;
    public const int CategoryPath = 200;
    public const int MaxCategoryDepth = 6;
    public const int Tag = 50;
    public const int MaxTagsPerQuestion = 10;
    public const int SearchText = 4000;
    public const int MaxDrawRulesPerTest = 10;
    public const int MaxDrawCount = 200;
    public const int MaxDrawPoolSize = 2000;
    public const int NetworkName = 100;
    public const int Cidr = 50;
    public const int MaxCidrsPerNetwork = 20;
    public const int MaxNetworksPerTest = 10;
    public const int Room = 100;
    public const int AccommodationNote = 500;
}
