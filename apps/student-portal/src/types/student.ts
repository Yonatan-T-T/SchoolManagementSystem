export interface StudentProfile {
  id: string;
  studentIdNumber: string;
  fullName: string;
  email: string;
  programName: string;
  departmentName: string;
  academicStanding: "GoodStanding" | "AcademicProbation" | "Suspended" | "Dismissed";
  cumulativeGpa: number;
  totalCreditsEarned: number;
  hasActiveFinancialHold: boolean;
  hasActiveAcademicHold: boolean;
  outstandingBalance: number;
  financialHoldReason?: string;
}

export interface CourseSection {
  id: string;
  /** Set for sections the student holds an enrollment in; needed to drop. */
  enrollmentId?: string;
  status?: string;
  courseCode: string;
  courseTitle: string;
  sectionNumber: string;
  credits: number;
  instructorName: string;
  schedule: string;
  room: string;
  availableSeats: number;
  isEligible: boolean;
  prerequisite: string;
}

export interface Invoice {
  id: string;
  number: string;
  semester: string;
  dueDate: string;
  status: "Paid" | "Unpaid" | "Partial";
  tuition: number;
  fees: number;
  total: number;
  paid: number;
  balance: number;
  /** K-12 monthly bill: true; the period above is then the month ("September 2026"). */
  isMonthly: boolean;
  items: { id: string; description: string; amount: number; kind: string }[];
}

export interface ExamQuestion {
  id: string;
  prompt: string;
  options: string[];
  answer?: string;
}

export interface ExamSitting {
  id: string;
  title: string;
  durationMinutes: number;
  deadlineUtc: string;
  questions: ExamQuestion[];
}

export interface AcademicGrade {
  courseCode: string;
  courseTitle: string;
  continuousScore: number;
  examScore: number;
  finalScore: number;
  letterGrade: string;
  gradePoints: number;
}
