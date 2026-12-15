using SMS.Domain.Entities.Exams;
using SMS.Domain.Enums;
using Xunit;

namespace SMS.UnitTests.Academics;

public class ServerTimedExamEngineTests
{
    [Fact]
    public void ExamSitting_WhenWithinDuration_IsNotExpired()
    {
        DateTime startedAt = DateTime.UtcNow.AddMinutes(-10);
        int durationMinutes = 30; // Deadline is in 20 minutes

        var sitting = new ExamSitting(Guid.NewGuid(), Guid.NewGuid(), durationMinutes, startedAt);

        Assert.Equal(ExamSittingStatus.InProgress, sitting.Status);
        Assert.False(sitting.IsExpired(DateTime.UtcNow));
        Assert.True(sitting.ServerDeadlineUtc > DateTime.UtcNow);
    }

    [Fact]
    public void ExamSitting_WhenPastDurationAndGracePeriod_IsExpired()
    {
        DateTime startedAt = DateTime.UtcNow.AddMinutes(-35);
        int durationMinutes = 30; // Expired 5 minutes ago (well past 30-sec grace period)

        var sitting = new ExamSitting(Guid.NewGuid(), Guid.NewGuid(), durationMinutes, startedAt);

        Assert.True(sitting.IsExpired(DateTime.UtcNow));
    }

    [Fact]
    public void ExamSitting_Submit_TransitionsStatusToAutoSubmitted()
    {
        DateTime startedAt = DateTime.UtcNow.AddMinutes(-35);
        var sitting = new ExamSitting(Guid.NewGuid(), Guid.NewGuid(), 30, startedAt);
        DateTime nowUtc = DateTime.UtcNow;

        sitting.Submit(nowUtc, isAutoSubmitted: true);

        Assert.Equal(ExamSittingStatus.AutoSubmitted, sitting.Status);
        Assert.Equal(nowUtc, sitting.SubmittedAtUtc);
    }

    [Fact]
    public void ExamSitting_SubmitTwice_ThrowsInvalidOperationException()
    {
        DateTime startedAt = DateTime.UtcNow.AddMinutes(-10);
        var sitting = new ExamSitting(Guid.NewGuid(), Guid.NewGuid(), 30, startedAt);
        sitting.Submit(DateTime.UtcNow, isAutoSubmitted: false);

        Assert.Throws<InvalidOperationException>(() => sitting.Submit(DateTime.UtcNow, isAutoSubmitted: false));
    }

    [Fact]
    public void ExamSitting_UpdateScore_RoundsAndStoresScoreCorrectly()
    {
        DateTime startedAt = DateTime.UtcNow.AddMinutes(-10);
        var sitting = new ExamSitting(Guid.NewGuid(), Guid.NewGuid(), 30, startedAt);

        sitting.UpdateScore(87.546m);

        Assert.Equal(87.55m, sitting.TotalScoreEarned);
    }

    [Fact]
    public void ExamQuestion_MultipleChoice_CorrectOptionVerification()
    {
        Guid examId = Guid.NewGuid();
        var question = new ExamQuestion(examId, 1, "Which data structure uses LIFO?", QuestionType.MultipleChoice, 5m);
        var optCorrect = new ExamQuestionOption(question.Id, "Stack", true, 1);
        var optWrong = new ExamQuestionOption(question.Id, "Queue", false, 2);

        Assert.True(optCorrect.IsCorrect);
        Assert.False(optWrong.IsCorrect);
        Assert.Equal(5m, question.Points);
    }
}
