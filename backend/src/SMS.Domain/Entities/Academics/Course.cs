using SMS.Domain.Common;
using SMS.Domain.Enums;

namespace SMS.Domain.Entities.Academics;

public class Course : BaseEntity
{
    public Guid DepartmentId { get; private set; }
    public Department Department { get; private set; } = null!;

    public string Code { get; private set; } = string.Empty; // e.g. "CS101"
    public string Title { get; private set; } = string.Empty;
    public string Description { get; private set; } = string.Empty;
    public int Credits { get; private set; }
    public int LectureHours { get; private set; }
    public int LabHours { get; private set; }
    public bool HasLabFee { get; private set; }
    public bool IsActive { get; private set; } = true;

    public ICollection<CoursePrerequisite> Prerequisites { get; private set; } = new List<CoursePrerequisite>();
    public ICollection<CoursePrerequisite> RequiredFor { get; private set; } = new List<CoursePrerequisite>();
    public ICollection<CourseSection> Sections { get; private set; } = new List<CourseSection>();

    private Course() { }

    public Course(
        Guid departmentId,
        string code,
        string title,
        string description,
        int credits,
        int lectureHours,
        int labHours,
        bool hasLabFee = false)
    {
        DepartmentId = departmentId;
        Code = code.Trim().ToUpperInvariant();
        Title = title.Trim();
        Description = description.Trim();
        Credits = credits;
        LectureHours = lectureHours;
        LabHours = labHours;
        HasLabFee = hasLabFee;
        IsActive = true;
    }

    public void Update(string title, string description, int credits, int lectureHours, int labHours, bool hasLabFee)
    {
        Title = title.Trim();
        Description = description.Trim();
        Credits = credits;
        LectureHours = lectureHours;
        LabHours = labHours;
        HasLabFee = hasLabFee;
        MarkUpdated();
    }

    public void SetActive(bool active)
    {
        IsActive = active;
        MarkUpdated();
    }
}

public class CoursePrerequisite
{
    public Guid CourseId { get; private set; }
    public Course Course { get; private set; } = null!;

    public Guid PrerequisiteCourseId { get; private set; }
    public Course PrerequisiteCourse { get; private set; } = null!;

    public string MinimumGrade { get; private set; } = "D"; // e.g. "C", "D"
    public PrerequisiteType Type { get; private set; }

    private CoursePrerequisite() { }

    public CoursePrerequisite(Guid courseId, Guid prerequisiteCourseId, string minimumGrade = "D", PrerequisiteType type = PrerequisiteType.HardPrerequisite)
    {
        CourseId = courseId;
        PrerequisiteCourseId = prerequisiteCourseId;
        MinimumGrade = minimumGrade.Trim().ToUpperInvariant();
        Type = type;
    }
}
