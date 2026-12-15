import { z } from "zod";

// ==========================================
// 1. AUTHENTICATION & IDENTITY
// ==========================================
export const LoginSchema = z.object({
  email: z.string().trim().email("Please provide a valid university email address."),
  password: z.string().min(8, "Password must be at least 8 characters long."),
  mfaCode: z.string().regex(/^\d{6}$/, "MFA code must be exactly 6 digits.").optional(),
});
export type LoginInput = z.infer<typeof LoginSchema>;

export const MfaSetupVerifySchema = z.object({
  code: z.string().regex(/^\d{6}$/, "Verification code must be exactly 6 digits."),
});
export type MfaSetupVerifyInput = z.infer<typeof MfaSetupVerifySchema>;

export const RegisterUserSchema = z.object({
  email: z.string().trim().email("Valid university email required."),
  password: z
    .string()
    .min(10, "Password must be at least 10 characters.")
    .regex(/[A-Z]/, "Must contain at least one uppercase letter.")
    .regex(/[a-z]/, "Must contain at least one lowercase letter.")
    .regex(/[0-9]/, "Must contain at least one number.")
    .regex(/[^A-Za-z0-9]/, "Must contain at least one special character."),
  firstName: z.string().trim().min(2, "First name must be at least 2 characters.").max(50),
  lastName: z.string().trim().min(2, "Last name must be at least 2 characters.").max(50),
  roles: z.array(z.string()).min(1, "At least one role must be assigned."),
});
export type RegisterUserInput = z.infer<typeof RegisterUserSchema>;

// ==========================================
// 2. COURSE REGISTRATION & ADD / DROP
// ==========================================
export const CourseRegistrationSchema = z.object({
  studentId: z.string().uuid("Invalid student ID format."),
  courseSectionId: z.string().uuid("Invalid section ID format."),
  semesterId: z.string().uuid("Invalid semester ID format."),
});
export type CourseRegistrationInput = z.infer<typeof CourseRegistrationSchema>;

export const BulkCourseRegistrationSchema = z.object({
  studentId: z.string().uuid("Invalid student ID format."),
  semesterId: z.string().uuid("Invalid semester ID format."),
  courseSectionIds: z.array(z.string().uuid("Invalid section ID.")).min(1, "Select at least one course section."),
});
export type BulkCourseRegistrationInput = z.infer<typeof BulkCourseRegistrationSchema>;

export const CourseDropSchema = z.object({
  enrollmentId: z.string().uuid("Invalid enrollment ID format."),
  reason: z.string().trim().min(5, "Drop reason must be at least 5 characters.").max(256),
});
export type CourseDropInput = z.infer<typeof CourseDropSchema>;

// ==========================================
// 3. COURSEWORK, LMS & MATERIALS
// ==========================================
export const CreateAssignmentSchema = z.object({
  courseSectionId: z.string().uuid("Invalid course section ID."),
  title: z.string().trim().min(3, "Title must be at least 3 characters.").max(128),
  description: z.string().trim().min(10, "Description must be at least 10 characters.").max(4000),
  maxScore: z.number().positive().max(100, "Max score cannot exceed 100."),
  deadlineUtc: z.string().datetime("Must be a valid ISO 8601 UTC timestamp."),
  allowedFileExtensions: z.array(z.string()).default([".pdf", ".docx", ".zip"]),
});
export type CreateAssignmentInput = z.infer<typeof CreateAssignmentSchema>;

export const AssignmentSubmissionSchema = z.object({
  assignmentId: z.string().uuid("Invalid assignment ID."),
  studentComments: z.string().max(500).optional(),
});
export type AssignmentSubmissionInput = z.infer<typeof AssignmentSubmissionSchema>;

// ==========================================
// 4. ONLINE EXAMINATION SYSTEM
// ==========================================
export const CreateExamSchema = z.object({
  courseSectionId: z.string().uuid("Invalid course section ID."),
  title: z.string().trim().min(3, "Exam title must be at least 3 characters.").max(128),
  durationMinutes: z.number().int().min(10, "Exam must be at least 10 minutes.").max(240, "Exam cannot exceed 4 hours."),
  startWindowUtc: z.string().datetime("Valid start UTC timestamp required."),
  endWindowUtc: z.string().datetime("Valid end UTC timestamp required."),
  totalMarks: z.number().positive().max(100),
  passMarks: z.number().positive().max(100),
});
export type CreateExamInput = z.infer<typeof CreateExamSchema>;

export const StartExamSchema = z.object({
  examId: z.string().uuid("Invalid exam ID."),
});
export type StartExamInput = z.infer<typeof StartExamSchema>;

export const SubmitExamAnswerSchema = z.object({
  sittingId: z.string().uuid("Invalid exam sitting ID."),
  questionId: z.string().uuid("Invalid question ID."),
  selectedOptionId: z.string().uuid().optional(),
  studentResponseText: z.string().max(4000).optional(),
});
export type SubmitExamAnswerInput = z.infer<typeof SubmitExamAnswerSchema>;

export const FinishExamSchema = z.object({
  sittingId: z.string().uuid("Invalid exam sitting ID."),
});
export type FinishExamInput = z.infer<typeof FinishExamSchema>;

// ==========================================
// 5. GRADING & GRADE CHANGE WORKFLOW
// ==========================================
export const GradeSubmissionSchema = z.object({
  enrollmentId: z.string().uuid("Invalid enrollment ID."),
  continuousAssessmentScore: z.number().min(0, "Score cannot be negative.").max(100, "Score cannot exceed 100."),
  examScore: z.number().min(0, "Score cannot be negative.").max(100, "Score cannot exceed 100."),
});
export type GradeSubmissionInput = z.infer<typeof GradeSubmissionSchema>;

export const GradeChangeRequestSchema = z.object({
  gradeRecordId: z.string().uuid("Invalid grade record ID."),
  newContinuousScore: z.number().min(0).max(100),
  newExamScore: z.number().min(0).max(100),
  justification: z.string().trim().min(10, "Justification must be at least 10 characters.").max(500),
});
export type GradeChangeRequestInput = z.infer<typeof GradeChangeRequestSchema>;

export const ReviewGradeChangeSchema = z.object({
  requestId: z.string().uuid("Invalid request ID."),
  decision: z.enum(["Approved", "Rejected"]),
  decisionNotes: z.string().max(500).optional(),
});
export type ReviewGradeChangeInput = z.infer<typeof ReviewGradeChangeSchema>;

// ==========================================
// 6. FACULTY LEAVE MANAGEMENT
// ==========================================
export const FacultyLeaveRequestSchema = z.object({
  leaveType: z.enum(["Sick", "Annual", "AcademicConference", "Maternity", "Unpaid"]),
  startDate: z.string().regex(/^\d{4}-\d{2}-\d{2}$/, "Format: YYYY-MM-DD"),
  endDate: z.string().regex(/^\d{4}-\d{2}-\d{2}$/, "Format: YYYY-MM-DD"),
  reason: z.string().trim().min(10, "Reason must be at least 10 characters.").max(500),
  substituteFacultyUserId: z.string().uuid().optional(),
});
export type FacultyLeaveRequestInput = z.infer<typeof FacultyLeaveRequestSchema>;

export const ReviewLeaveRequestSchema = z.object({
  requestId: z.string().uuid("Invalid request ID."),
  role: z.enum(["DepartmentHead", "Dean"]),
  decision: z.enum(["Approved", "Rejected"]),
  decisionNotes: z.string().max(500).optional(),
});
export type ReviewLeaveRequestInput = z.infer<typeof ReviewLeaveRequestSchema>;

// ==========================================
// 7. CASHIER & PAYMENT PROCESSING
// ==========================================
export const RecordPaymentSchema = z.object({
  studentId: z.string().uuid("Invalid student ID."),
  amount: z.number().positive("Payment amount must be greater than zero.").max(100000),
  paymentMethod: z.enum(["Cash", "PosTerminal", "CreditCard", "BankTransfer", "Check"]),
  depositSlipUrl: z.string().url("Valid receipt URL required.").optional(),
  uploadedReferenceNumber: z.string().max(100).optional(),
  checkNumber: z.string().max(50).optional(),
  posTerminalApprovalCode: z.string().max(50).optional(),
});
export type RecordPaymentInput = z.infer<typeof RecordPaymentSchema>;

export const VerifyPaymentSchema = z.object({
  paymentId: z.string().uuid("Invalid payment ID."),
  action: z.enum(["Verify", "Reject"]),
  rejectionReason: z.string().max(256).optional(),
});
export type VerifyPaymentInput = z.infer<typeof VerifyPaymentSchema>;

export const ReconcileDepositSlipSchema = z.object({
  paymentId: z.string().uuid("Invalid payment ID."),
  bankStatementReference: z.string().min(4, "Bank reference is required.").max(100),
  actualAmountReceived: z.number().positive(),
  verifiedNotes: z.string().max(256).optional(),
});
export type ReconcileDepositSlipInput = z.infer<typeof ReconcileDepositSlipSchema>;

export const RefundPaymentSchema = z.object({
  paymentId: z.string().uuid("Invalid payment ID."),
  reason: z.string().trim().min(10, "Refund reason required (min 10 characters).").max(500),
  refundAmount: z.number().positive("Refund amount must be positive."),
  approverComments: z.string().max(500).optional(),
});
export type RefundPaymentInput = z.infer<typeof RefundPaymentSchema>;

// ==========================================
// 8. TARIFF, INSTALLMENT & WAIVER ENGINE
// ==========================================
export const ConfigureFeeStructureSchema = z.object({
  programId: z.string().uuid("Invalid program ID."),
  semesterId: z.string().uuid("Invalid semester ID."),
  tuitionPerCredit: z.number().positive("Tuition per credit must be positive."),
  flatRegistrationFee: z.number().nonnegative(),
  flatLibraryFee: z.number().nonnegative(),
  flatLabFee: z.number().nonnegative(),
  technologyFee: z.number().nonnegative(),
  lateRegistrationFeePerDay: z.number().nonnegative().default(15.0),
  currency: z.string().length(3).default("USD"),
});
export type ConfigureFeeStructureInput = z.infer<typeof ConfigureFeeStructureSchema>;

export const InstallmentPlanSchema = z.object({
  studentId: z.string().uuid("Invalid student ID."),
  invoiceId: z.string().uuid("Invalid invoice ID."),
  numberOfInstallments: z.number().int().min(2, "Min 2 installments.").max(6, "Max 6 installments."),
  downPaymentPercentage: z.number().min(20, "Minimum 20% down payment required.").max(50),
  paymentFrequency: z.enum(["Monthly", "BiWeekly"]),
});
export type InstallmentPlanInput = z.infer<typeof InstallmentPlanSchema>;

export const SponsorBillingSchema = z.object({
  studentId: z.string().uuid("Invalid student ID."),
  invoiceId: z.string().uuid("Invalid invoice ID."),
  sponsorName: z.string().trim().min(3).max(100),
  sponsorType: z.enum(["Government", "Corporate", "Embassy", "NGO", "PrivateBursary"]),
  billingContactEmail: z.string().email("Valid sponsor contact email required."),
  coveragePercentage: z.number().positive().max(100, "Coverage percentage cannot exceed 100%."),
  voucherReference: z.string().min(3).max(64),
});
export type SponsorBillingInput = z.infer<typeof SponsorBillingSchema>;

export const FeeWaiverRequestSchema = z.object({
  semesterId: z.string().uuid("Invalid semester ID."),
  requestedAmount: z.number().positive("Waiver amount must be greater than zero."),
  reason: z.string().trim().min(15, "Please explain the financial hardship in detail (min 15 chars).").max(500),
  supportingDocUrl: z.string().url("Valid documentation URL required.").optional(),
});
export type FeeWaiverRequestInput = z.infer<typeof FeeWaiverRequestSchema>;

export const ReviewFeeWaiverSchema = z.object({
  waiverRequestId: z.string().uuid("Invalid waiver request ID."),
  decision: z.enum(["Approved", "Rejected"]),
  approvedAmount: z.number().positive().optional(),
  reviewerNotes: z.string().max(500).optional(),
});
export type ReviewFeeWaiverInput = z.infer<typeof ReviewFeeWaiverSchema>;

// ==========================================
// 9. REGISTRAR & ACADEMIC CATALOG
// ==========================================
export const AdmitStudentSchema = z.object({
  firstName: z.string().trim().min(2).max(50),
  lastName: z.string().trim().min(2).max(50),
  email: z.string().trim().email("Valid university applicant email required."),
  dateOfBirth: z.string().regex(/^\d{4}-\d{2}-\d{2}$/, "Format: YYYY-MM-DD"),
  gender: z.enum(["Male", "Female", "Other", "PreferNotToSay"]),
  programId: z.string().uuid("Invalid academic program ID."),
  admissionSemesterId: z.string().uuid("Invalid admission semester ID."),
});
export type AdmitStudentInput = z.infer<typeof AdmitStudentSchema>;

export const CreateCourseSchema = z.object({
  code: z.string().trim().min(4).max(12).toUpperCase(),
  title: z.string().trim().min(5).max(128),
  credits: z.number().int().min(1).max(6),
  departmentId: z.string().uuid("Invalid department ID."),
  hasLabFee: z.boolean().default(false),
  prerequisiteCourseIds: z.array(z.string().uuid()).default([]),
});
export type CreateCourseInput = z.infer<typeof CreateCourseSchema>;

export const CreateCourseSectionSchema = z.object({
  courseId: z.string().uuid("Invalid course ID."),
  semesterId: z.string().uuid("Invalid semester ID."),
  sectionNumber: z.string().trim().min(1).max(5),
  roomNumber: z.string().trim().min(2).max(30),
  scheduleDays: z.string().trim().min(2).max(20), // e.g. "Mon, Wed, Fri"
  startTime: z.string().regex(/^\d{2}:\d{2}$/, "Format: HH:mm"),
  endTime: z.string().regex(/^\d{2}:\d{2}$/, "Format: HH:mm"),
  instructorUserId: z.string().uuid("Invalid instructor user ID."),
  maxCapacity: z.number().int().min(5).max(300),
});
export type CreateCourseSectionInput = z.infer<typeof CreateCourseSectionSchema>;

export const AcademicCalendarWindowSchema = z.object({
  semesterId: z.string().uuid("Invalid semester ID."),
  registrationStartUtc: z.string().datetime(),
  registrationEndUtc: z.string().datetime(),
  addDropDeadlineUtc: z.string().datetime(),
  examStartUtc: z.string().datetime(),
  examEndUtc: z.string().datetime(),
  gradesDueUtc: z.string().datetime(),
});
export type AcademicCalendarWindowInput = z.infer<typeof AcademicCalendarWindowSchema>;
