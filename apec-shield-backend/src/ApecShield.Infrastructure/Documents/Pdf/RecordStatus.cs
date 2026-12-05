namespace ApecShield.Infrastructure.Documents.Pdf;

/// <summary>Status of a student's line in a record sheet.</summary>
internal enum RecordStatus
{
    Completed = 0,
    Terminated = 1,
    Absent = 2,
    Pending = 3,
    InProgress = 4,
}
