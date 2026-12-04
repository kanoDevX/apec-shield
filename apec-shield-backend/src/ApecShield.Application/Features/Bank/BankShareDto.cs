using ApecShield.Domain.Bank;

namespace ApecShield.Application.Features.Bank;

public sealed record BankShareDto(Guid Id, Guid CategoryId, Guid TeacherId, string TeacherName, BankShareRole Role);
