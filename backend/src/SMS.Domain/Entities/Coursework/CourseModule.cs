using SMS.Domain.Common;
using SMS.Domain.Entities.Academics;
using SMS.Domain.Entities.Security;

namespace SMS.Domain.Entities.Coursework;

public class CourseModule : BaseEntity
{
    public Guid CourseSectionId { get; private set; }
    public CourseSection CourseSection { get; private set; } = null!;

    public string Title { get; private set; } = string.Empty;
    public string Description { get; private set; } = string.Empty;
    public int DisplayOrder { get; private set; }

    public ICollection<ModuleAttachment> Attachments { get; private set; } = new List<ModuleAttachment>();

    private CourseModule() { }

    public CourseModule(Guid courseSectionId, string title, string description, int displayOrder = 0)
    {
        CourseSectionId = courseSectionId;
        Title = title.Trim();
        Description = description.Trim();
        DisplayOrder = displayOrder;
    }

    public void Update(string title, string description, int displayOrder)
    {
        Title = title.Trim();
        Description = description.Trim();
        DisplayOrder = displayOrder;
        MarkUpdated();
    }
}

public class ModuleAttachment : BaseEntity
{
    public Guid ModuleId { get; private set; }
    public CourseModule Module { get; private set; } = null!;

    public string OriginalFileName { get; private set; } = string.Empty;
    public string StoredFileName { get; private set; } = string.Empty;
    public string ContentType { get; private set; } = string.Empty;
    public long FileSizeBytes { get; private set; }
    public string StorageUrl { get; private set; } = string.Empty;

    private ModuleAttachment() { }

    public ModuleAttachment(
        Guid moduleId,
        string originalFileName,
        string storedFileName,
        string contentType,
        long fileSizeBytes,
        string storageUrl)
    {
        ModuleId = moduleId;
        OriginalFileName = originalFileName.Trim();
        StoredFileName = storedFileName.Trim();
        ContentType = contentType.Trim();
        FileSizeBytes = fileSizeBytes;
        StorageUrl = storageUrl.Trim();
    }
}

public class CourseAnnouncement : BaseEntity
{
    public Guid CourseSectionId { get; private set; }
    public CourseSection CourseSection { get; private set; } = null!;

    public string Title { get; private set; } = string.Empty;
    public string ContentHtml { get; private set; } = string.Empty;
    public Guid AuthorId { get; private set; }
    public User Author { get; private set; } = null!;

    public bool IsPinned { get; private set; }

    private CourseAnnouncement() { }

    public CourseAnnouncement(Guid courseSectionId, string title, string contentHtml, Guid authorId, bool isPinned = false)
    {
        CourseSectionId = courseSectionId;
        Title = title.Trim();
        ContentHtml = contentHtml.Trim();
        AuthorId = authorId;
        IsPinned = isPinned;
    }

    public void Update(string title, string contentHtml, bool isPinned)
    {
        Title = title.Trim();
        ContentHtml = contentHtml.Trim();
        IsPinned = isPinned;
        MarkUpdated();
    }
}
