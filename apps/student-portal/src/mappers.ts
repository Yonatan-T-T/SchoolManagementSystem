import type {
  CourseRegistrationPreviewDto,
  EnrolledSectionSummaryDto,
  StudentDashboardDto,
  StudentInvoiceDto,
  CourseGradeItemDto,
  StudentGradeReportDto,
} from "@sms/api-client";
import type { AcademicGrade, CourseSection, Invoice, StudentProfile } from "./types/student";

const DAY_ABBREVIATIONS: Record<string, string> = {
  Monday: "Mon",
  Tuesday: "Tue",
  Wednesday: "Wed",
  Thursday: "Thu",
  Friday: "Fri",
  Saturday: "Sat",
  Sunday: "Sun",
};

/** "Monday, Wednesday" + "09:00:00" + "10:30:00" -> "Mon / Wed 09:00 - 10:30". */
export function scheduleLabel(days: string, start: string, end: string): string {
  const dayPart = days
    .split(",")
    .map((d) => d.trim())
    .filter((d) => d && d !== "None")
    .map((d) => DAY_ABBREVIATIONS[d] ?? d)
    .join(" / ");
  const hhmm = (t: string) => t.slice(0, 5);
  return `${dayPart || "TBA"} ${hhmm(start)} - ${hhmm(end)}`;
}

export function toAvailableSection(s: CourseRegistrationPreviewDto): CourseSection {
  return {
    id: s.courseSectionId,
    courseCode: s.courseCode,
    courseTitle: s.courseTitle,
    sectionNumber: s.sectionNumber,
    credits: s.credits,
    instructorName: s.instructorName || "To be announced",
    schedule: scheduleLabel(s.scheduleDays, s.startTime, s.endTime),
    room: s.roomNumber || "TBA",
    availableSeats: s.availableSeats,
    isEligible: s.isEligible,
    prerequisite: s.ineligibilityReason ?? "Requirements met",
  };
}

export function toEnrolledSection(e: EnrolledSectionSummaryDto): CourseSection {
  return {
    id: e.courseSectionId,
    enrollmentId: e.enrollmentId,
    status: String(e.status),
    courseCode: e.courseCode,
    courseTitle: e.courseTitle,
    sectionNumber: e.sectionNumber,
    credits: e.credits,
    instructorName: e.instructorName || "To be announced",
    schedule: scheduleLabel(e.scheduleDays, e.startTime, e.endTime),
    room: e.roomNumber || "TBA",
    availableSeats: 0,
    isEligible: true,
    prerequisite: "Enrolled",
  };
}

export function toInvoice(i: StudentInvoiceDto): Invoice {
  const fees = i.items
    .filter((it) => it.feeCategory !== "Tuition" && it.feeCategory !== "TuitionCredit" && it.feeCategory !== "DiscountWaiver")
    .reduce((sum, it) => sum + it.amount, 0);
  const status: Invoice["status"] = i.balanceRemaining <= 0 ? "Paid" : i.paidAmount > 0 ? "Partial" : "Unpaid";
  return {
    id: i.invoiceId,
    number: i.invoiceNumber,
    semester: i.periodLabel ?? i.semesterName,
    dueDate: i.dueDateUtc.slice(0, 10),
    status,
    tuition: i.totalAmount - fees,
    fees,
    total: i.totalAmount,
    paid: i.paidAmount,
    balance: i.balanceRemaining,
    isMonthly: !!i.billingMonth,
    items: i.items.map((it) => ({ id: it.lineItemId, description: it.description, amount: it.amount, kind: it.feeCategory })),
  };
}

export function toStudentProfile(
  dashboard: StudentDashboardDto | undefined,
  user: { email?: string; fullName: string; studentId?: string; studentIdNumber?: string } | null
): StudentProfile {
  return {
    id: dashboard?.studentId ?? user?.studentId ?? "",
    studentIdNumber: dashboard?.studentIdNumber ?? user?.studentIdNumber ?? "",
    fullName: dashboard?.fullName ?? user?.fullName ?? "",
    email: user?.email ?? "",
    programName: dashboard?.programName ?? "",
    departmentName: dashboard?.departmentName ?? "",
    academicStanding: dashboard?.academicStanding ?? "GoodStanding",
    cumulativeGpa: dashboard?.cumulativeGpa ?? 0,
    totalCreditsEarned: dashboard?.totalCreditsEarned ?? 0,
    hasActiveFinancialHold: dashboard?.hasActiveFinancialHold ?? false,
    hasActiveAcademicHold: dashboard?.hasActiveAcademicHold ?? false,
    outstandingBalance: dashboard?.outstandingBalance ?? 0,
    financialHoldReason: dashboard?.financialHoldReason ?? undefined,
  };
}

export function toGrades(report: StudentGradeReportDto | undefined): AcademicGrade[] {
  if (!report) return [];
  return report.semesters.flatMap((sem) =>
    sem.courses.map((c: CourseGradeItemDto) => ({
      courseCode: c.courseCode,
      courseTitle: c.courseTitle,
      continuousScore: c.continuousAssessmentScore,
      examScore: c.examScore,
      finalScore: c.finalScore,
      letterGrade: c.letterGrade,
      gradePoints: c.gradePoints,
    }))
  );
}
