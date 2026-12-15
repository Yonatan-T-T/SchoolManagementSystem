using SMS.Domain.Common;

namespace SMS.Domain.Entities.Students;

/// <summary>A note an advisor keeps about an advisee. Private unless the advisor chooses to share it.</summary>
public class AdvisingNote : BaseEntity
{
    public Guid StudentId { get; private set; }
    public Guid AuthorUserId { get; private set; }
    public string Text { get; private set; } = string.Empty;
    public bool VisibleToStudent { get; private set; }

    private AdvisingNote() { }

    public AdvisingNote(Guid studentId, Guid authorUserId, string text, bool visibleToStudent)
    {
        StudentId = studentId;
        AuthorUserId = authorUserId;
        Text = text.Trim();
        VisibleToStudent = visibleToStudent;
    }
}
