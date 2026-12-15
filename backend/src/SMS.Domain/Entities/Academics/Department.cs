using SMS.Domain.Common;
using SMS.Domain.Entities.Security;
using SMS.Domain.Enums;

namespace SMS.Domain.Entities.Academics;

public class Department : BaseEntity
{
    public string Code { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public Guid? DeanId { get; private set; }
    public User? Dean { get; private set; }
    public Guid? HeadId { get; private set; }
    public User? Head { get; private set; }

    public ICollection<Program> Programs { get; private set; } = new List<Program>();
    public ICollection<Course> Courses { get; private set; } = new List<Course>();

    private Department() { }

    public Department(string code, string name, Guid? deanId = null, Guid? headId = null)
    {
        Code = code.Trim().ToUpperInvariant();
        Name = name.Trim();
        DeanId = deanId;
        HeadId = headId;
    }

    public void AssignLeadership(Guid? deanId, Guid? headId)
    {
        DeanId = deanId;
        HeadId = headId;
        MarkUpdated();
    }
}

public class Program : BaseEntity
{
    public Guid DepartmentId { get; private set; }
    public Department Department { get; private set; } = null!;

    public string Code { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public DegreeType DegreeType { get; private set; }
    public int TotalCreditsRequired { get; private set; }
    public decimal MinimumGraduationGpa { get; private set; } = 2.00m;

    private Program() { }

    public Program(
        Guid departmentId,
        string code,
        string name,
        DegreeType degreeType,
        int totalCreditsRequired,
        decimal minimumGraduationGpa = 2.00m)
    {
        DepartmentId = departmentId;
        Code = code.Trim().ToUpperInvariant();
        Name = name.Trim();
        DegreeType = degreeType;
        TotalCreditsRequired = totalCreditsRequired;
        MinimumGraduationGpa = minimumGraduationGpa;
    }

    public void Update(string name, DegreeType degreeType, int totalCredits, decimal minGpa)
    {
        Name = name.Trim();
        DegreeType = degreeType;
        TotalCreditsRequired = totalCredits;
        MinimumGraduationGpa = minGpa;
        MarkUpdated();
    }
}
