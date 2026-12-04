using ApecShield.Application.Common.Abstractions;
using ApecShield.Application.Common.Auditing;
using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Accommodations;
using ApecShield.Domain.Accommodations;
using ApecShield.Infrastructure.Content;
using ApecShield.Infrastructure.Identity;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Admin;

/// <summary>
/// Standing accommodations (F09). The note is private: it is never audited, only that an accommodation changed and
/// its numbers.
/// </summary>
internal sealed class AccommodationService(ApecShieldDbContext db, ICurrentUser currentUser, IAuditLogger audit, TimeProvider time)
    : IAccommodationService
{
    public const string StudentNotFoundCode = "STUDENT_NOT_FOUND";
    public const string NotFoundCode = "ACCOMMODATION_NOT_FOUND";
    private const string Entity = "StudentAccommodation";

    public async Task<IReadOnlyList<AccommodationDto>> ListAsync(CancellationToken cancellationToken) =>
        await (from a in db.StudentAccommodations.AsNoTracking()
               join u in db.Users on a.StudentId equals u.Id
               orderby u.FullName
               select new AccommodationDto(a.StudentId, u.FullName, u.UserName!, a.TimeMultiplier, a.ExtraMinutes, a.Note, a.UpdatedAt))
            .ToListAsync(cancellationToken);

    public async Task<Result<AccommodationDto>> SaveAsync(Guid studentId, SaveAccommodationRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var student = await (from u in db.Users
                             where u.Id == studentId && db.UserRoles.Any(r => r.UserId == u.Id && r.RoleId == RoleSeed.StudentId)
                             select new { u.FullName, u.UserName }).SingleOrDefaultAsync(cancellationToken);
        if (student is null)
        {
            return Error.NotFound(StudentNotFoundCode);
        }

        var accommodation = await db.StudentAccommodations.SingleOrDefaultAsync(a => a.StudentId == studentId, cancellationToken);
        if (accommodation is null)
        {
            accommodation = StudentAccommodation.Create(studentId);
            db.StudentAccommodations.Add(accommodation);
        }

        accommodation.Set(request.TimeMultiplier, request.ExtraMinutes, request.Note, currentUser.RequiredUserId(), time.GetUtcNow());
        audit.Add(AuditActions.AccommodationSet, Entity, studentId.ToString(),
            new { accommodation.TimeMultiplier, accommodation.ExtraMinutes });
        await db.SaveChangesAsync(cancellationToken);
        return new AccommodationDto(studentId, student.FullName, student.UserName!, accommodation.TimeMultiplier,
            accommodation.ExtraMinutes, accommodation.Note, accommodation.UpdatedAt);
    }

    public async Task<Result> DeleteAsync(Guid studentId, CancellationToken cancellationToken)
    {
        var accommodation = await db.StudentAccommodations.SingleOrDefaultAsync(a => a.StudentId == studentId, cancellationToken);
        if (accommodation is null)
        {
            return Error.NotFound(NotFoundCode);
        }

        db.StudentAccommodations.Remove(accommodation);
        audit.Add(AuditActions.AccommodationRemoved, Entity, studentId.ToString());
        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
