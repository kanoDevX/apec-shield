using ApecShield.Domain.Ai;
using ApecShield.Domain.Common;

namespace ApecShield.UnitTests.Ai;

public sealed class AiJobTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 4, 8, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan BaseDelay = TimeSpan.FromSeconds(30);

    [Fact]
    public void FailedDispatch_BacksOffExponentially_ThenFailsAsUnavailable()
    {
        var job = AiJob.QueueAttemptAnalysis(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), automatic: true, ContentLanguage.Ru, Now);
        var delays = new List<TimeSpan>();

        for (var attempt = 1; attempt < AiJob.MaxDispatchAttempts; attempt++)
        {
            job.IsDueForDispatch(Now.AddDays(attempt)).ShouldBeTrue();
            job.BeginDispatch("{}", Now);
            job.DispatchFailed(BaseDelay, Now).ShouldBeTrue();
            job.Status.ShouldBe(AiJobStatus.Queued);
            delays.Add(job.NextDispatchAt!.Value - Now);
        }

        delays.ShouldBe([BaseDelay, BaseDelay * 2, BaseDelay * 4, BaseDelay * 8]);
        job.IsDueForDispatch(Now).ShouldBeFalse();

        job.BeginDispatch("{}", Now);
        job.DispatchFailed(BaseDelay, Now).ShouldBeFalse();
        job.Status.ShouldBe(AiJobStatus.Failed);
        job.ErrorCode.ShouldBe(AiJob.ServiceUnavailableCode);
        job.DispatchAttempts.ShouldBe(AiJob.MaxDispatchAttempts);
    }

    [Fact]
    public void FailedPreparation_CountsAsAnAttempt_ThenFailsWithItsOwnCode()
    {
        var job = AiJob.QueueAttemptAnalysis(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), automatic: true, ContentLanguage.Ru, Now);
        for (var attempt = 1; attempt < AiJob.MaxDispatchAttempts; attempt++)
        {
            job.PreparationFailed(BaseDelay, Now).ShouldBeTrue();
            job.Status.ShouldBe(AiJobStatus.Queued);
            job.NextDispatchAt.ShouldBe(Now + (BaseDelay * Math.Pow(2, attempt - 1)));
        }

        job.PreparationFailed(BaseDelay, Now).ShouldBeFalse();
        job.Status.ShouldBe(AiJobStatus.Failed);
        job.ErrorCode.ShouldBe(AiJob.PreparationFailedCode);
        Should.Throw<DomainException>(() => job.PreparationFailed(BaseDelay, Now)).Code.ShouldBe("AI_JOB_NOT_QUEUED");
    }

    [Fact]
    public void FinishedJobs_CannotChangeAgain()
    {
        var job = AiJob.QueueCohortAnalysis(Guid.NewGuid(), Guid.NewGuid(), automatic: false, ContentLanguage.En, Now);
        job.BeginDispatch("{\"t_1\":\"00000000-0000-0000-0000-000000000001\"}", Now);
        job.Complete("[]", "model/x:free", Now);

        Should.Throw<DomainException>(() => job.Complete("[]", null, Now)).Code.ShouldBe("AI_JOB_ALREADY_FINISHED");
        Should.Throw<DomainException>(() => job.Fail("X_FAILED", Now));
        Should.Throw<DomainException>(() => job.BeginDispatch("{}", Now)).Code.ShouldBe("AI_JOB_NOT_QUEUED");
        job.TargetId.ShouldBe(job.TestId);
    }

    [Fact]
    public void ImportJobs_RequireAFile_AndHaveNoTarget()
    {
        var job = AiJob.QueueImport(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "{\"suggestAnswers\":false}", ContentLanguage.Kk, Now);

        job.TargetId.ShouldBeNull();
        job.IsAutomatic.ShouldBeFalse();
        Should.Throw<DomainException>(() =>
            AiJob.QueueImport(Guid.NewGuid(), Guid.NewGuid(), Guid.Empty, "{}", ContentLanguage.En, Now));
        job.ReleaseInputFile();
        job.InputFileId.ShouldBeNull();
    }
}
