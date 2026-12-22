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

    /// <summary>Degree programme (university) or grade level (K-12).</summary>
    public ProgramKind Kind { get; private set; } = ProgramKind.Degree;

    /// <summary>K-12 only: KG 1 = -2, KG 2 = -1, KG 3 = 0, then Grade 1 to Grade 12. Orders grades for promotion.</summary>
    public int? GradeOrder { get; private set; }

    /// <summary>K-12 only: kindergarten, primary, middle or secondary.</summary>
    public SchoolStage? Stage { get; private set; }

    public bool IsGradeLevel => Kind == ProgramKind.GradeLevel;

    private Program() { }

    /// <summary>
    /// A K-12 grade stored as a program, so fees, admissions and reports that key on a student's program keep working.
    /// The code and name come from the grade ("G07", "Grade 7"; "KG1", "KG 1").
    /// </summary>
    public static Program CreateGradeLevel(Guid departmentId, int gradeOrder)
    {
        var stage = StageForGrade(gradeOrder);
        var program = new Program(departmentId, GradeCode(gradeOrder), GradeName(gradeOrder), DegreeType.Certificate, 0, 0m)
        {
            Kind = ProgramKind.GradeLevel,
            GradeOrder = gradeOrder,
            Stage = stage
        };
        return program;
    }

    /// <summary>Ethiopian structure: KG 1-3, primary 1-6, middle 7-8, secondary 9-12.</summary>
    public static SchoolStage StageForGrade(int gradeOrder) => gradeOrder switch
    {
        >= -2 and <= 0 => SchoolStage.Kindergarten,
        >= 1 and <= 6 => SchoolStage.Primary,
        7 or 8 => SchoolStage.Middle,
        >= 9 and <= 12 => SchoolStage.Secondary,
        _ => throw new ArgumentOutOfRangeException(nameof(gradeOrder), "Grades run from KG 1 (-2) to Grade 12 (12).")
    };

    public static string GradeName(int gradeOrder)
    {
        StageForGrade(gradeOrder); // validates the range
        return gradeOrder <= 0 ? $"KG {gradeOrder + 3}" : $"Grade {gradeOrder}";
    }

    public static string GradeCode(int gradeOrder)
    {
        StageForGrade(gradeOrder);
        return gradeOrder <= 0 ? $"KG{gradeOrder + 3}" : $"G{gradeOrder:00}";
    }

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
