namespace SMS.Domain.Enums;

public enum UserRoleType
{
    Student = 1,
    Teacher = 2,
    Registrar = 3,
    Secretary = 4,
    Cashier = 5,
    FinanceOfficer = 6,
    DepartmentHead = 7,
    Dean = 8,
    AcademicVP = 9,
    FinanceDirector = 10,
    Guardian = 11,
    SuperAdmin = 99
}

public enum AcademicStanding
{
    GoodStanding = 1,
    AcademicProbation = 2,
    Suspended = 3,
    Dismissed = 4
}

public enum DegreeType
{
    Certificate = 1,
    Diploma = 2,
    Bachelor = 3,
    Master = 4,
    Doctorate = 5
}

public enum SemesterTerm
{
    Fall = 1,
    Spring = 2,
    Summer = 3,
    Winter = 4,
    // K-12 schools: two semesters a year.
    FirstSemester = 5,
    SecondSemester = 6
}

/// <summary>Whether this installation runs a university or a K-12 school. One mode per install.</summary>
public enum InstitutionMode
{
    University = 1,
    K12 = 2
}

/// <summary>A university degree programme, or (in K-12 mode) one grade such as "Grade 7".</summary>
public enum ProgramKind
{
    Degree = 1,
    GradeLevel = 2
}

/// <summary>Stages of the Ethiopian school system: KG, primary (1-6), middle (7-8), secondary (9-12).</summary>
public enum SchoolStage
{
    Kindergarten = 1,
    Primary = 2,
    Middle = 3,
    Secondary = 4
}

public enum PrerequisiteType
{
    HardPrerequisite = 1,
    Corequisite = 2,
    Recommended = 3
}

public enum EnrollmentStatus
{
    Enrolled = 1,
    Dropped = 2,
    Withdrawn = 3,
    Completed = 4,
    Failed = 5
}

public enum QuestionType
{
    MultipleChoice = 1,
    TrueFalse = 2,
    ShortAnswer = 3,
    SubjectiveEssay = 4
}

public enum ExamSittingStatus
{
    InProgress = 1,
    AutoSubmitted = 2,
    ManuallySubmitted = 3,
    Cancelled = 4
}

public enum InvoiceStatus
{
    Draft = 1,
    Issued = 2,
    PartiallyPaid = 3,
    PaidInFull = 4,
    Overdue = 5,
    Cancelled = 6
}

public enum InvoiceItemType
{
    TuitionCredit = 1,
    LabFee = 2,
    RegistrationFee = 3,
    LatePenalty = 4,
    LibraryFee = 5,
    DiscountWaiver = 6
}

/// <summary>How a fee structure charges: per credit each semester (university) or a fixed fee each month (K-12).</summary>
public enum FeeBasis
{
    PerCredit = 1,
    Monthly = 2
}

public enum PaymentMethod
{
    Cash = 1,
    PosTerminal = 2,
    CreditCard = 3,
    BankTransfer = 4,
    Check = 5,
    Chapa = 6,
    Telebirr = 7
}

public enum PaymentStatus
{
    PendingVerification = 1,
    Verified = 2,
    Rejected = 3,
    Reversed = 4
}

public enum FinancialLedgerEntryType
{
    InvoiceDebit = 1,
    PaymentCredit = 2,
    WaiverCredit = 3,
    RefundDebit = 4,
    AdjustmentDebit = 5,
    AdjustmentCredit = 6
}

public enum LeaveType
{
    Sick = 1,
    Annual = 2,
    AcademicConference = 3,
    Maternity = 4,
    Unpaid = 5
}

public enum ApprovalStatus
{
    Pending = 1,
    Approved = 2,
    Rejected = 3,
    Cancelled = 4
}

[Flags]
public enum ScheduleDays
{
    None = 0,
    Monday = 1 << 0,
    Tuesday = 1 << 1,
    Wednesday = 1 << 2,
    Thursday = 1 << 3,
    Friday = 1 << 4,
    Saturday = 1 << 5,
    Sunday = 1 << 6
}

public enum AssignmentSubmissionStatus
{
    Submitted = 1,
    Graded = 2,
    ReturnedForRevision = 3,
    Late = 4
}
