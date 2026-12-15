namespace SMS.Application.Common.Exceptions;

public class ExamTimeExpiredException : Exception
{
    public Guid SittingId { get; }
    public DateTime ServerDeadlineUtc { get; }

    public ExamTimeExpiredException(Guid sittingId, DateTime deadlineUtc)
        : base($"Exam time has expired (Deadline: {deadlineUtc:yyyy-MM-dd HH:mm:ss UTC}). The exam has been automatically submitted.")
    {
        SittingId = sittingId;
        ServerDeadlineUtc = deadlineUtc;
    }
}
