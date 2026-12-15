using Microsoft.AspNetCore.Authorization;

namespace SMS.Application.Common.Security;

public static class Policies
{
    // Role-Based Policies
    public const string RequireStudent = "RequireStudent";
    public const string RequireTeacher = "RequireTeacher";
    public const string RequireRegistrar = "RequireRegistrar";
    public const string RequireSecretary = "RequireSecretary";
    public const string RequireCashier = "RequireCashier";
    public const string RequireFinanceManager = "RequireFinanceManager";
    public const string RequireDepartmentHead = "RequireDepartmentHead";
    public const string RequireDean = "RequireDean";
    public const string RequireAcademicVP = "RequireAcademicVP";
    public const string RequireManagement = "RequireManagement";

    // Separation of Duties Policies
    public const string CanRecordPayments = "CanRecordPayments";        // Cashier only
    public const string CanVerifyPayments = "CanVerifyPayments";        // Cashier / FinanceOfficer only
    public const string CanApproveWaivers = "CanApproveWaivers";        // FinanceDirector / Dean only (NOT Cashier)
    public const string CanReversePayments = "CanReversePayments";      // FinanceDirector only (NOT Cashier)
    public const string CanConfigureCalendar = "CanConfigureCalendar";  // Registrar only (NOT Cashier/Teacher)
    public const string CanSubmitGrades = "CanSubmitGrades";            // Teacher only
    public const string CanApproveGradeChange = "CanApproveGradeChange";// Registrar / Dean only (NOT Teacher)
}

public class MustOwnStudentResourceRequirement : IAuthorizationRequirement { }

public class MustBeAssignedSectionInstructorRequirement : IAuthorizationRequirement { }
