import axios, { AxiosError, InternalAxiosRequestConfig } from "axios";
import { useQuery, useMutation, useQueryClient } from "@tanstack/react-query";

// ==========================================
// 1. DATA TRANSFER OBJECTS: generated from the backend OpenAPI document (pnpm generate:api).
//    Never hand-write DTOs here: a drifting hand-written type is how the UI once "worked" against fiction.
// ==========================================
export * from "./generated/types";
import type {
  SectionExamDto,
  ExamResultsDto,
  SectionAssignmentDto,
  AcademicHoldDto,
  ReportInfoDto,
  DocumentVerificationDto,
  EnrollmentLetterDto,
  IssuedDocumentDto,
  PendingEvaluationDto,
  ThreadSummaryDto,
  OnlinePaymentDto,
  PaymentOptionsDto,
  InitiatedPaymentDto,
  CheckoutDto,
  IncidentDto,
  MyIncidentDto,
  DisciplineStudentDto,
  ThreadDto,
  ContactDto,
  SectionEvaluationSummaryDto,
  GuardianDto,
  ChildDto,
  TransferCreditDto,
  AdviseeDto,
  AdviseeDetailDto,
  AdvisorLookupDto,
  StudentAdvisingDto,
  WaitlistEntryDto,
  AdmissionApplicationDto,
  ApplicationReceiptDto,
  ApplicationStatusDto,
  OpenProgramDto,
  DegreeAuditDto,
  GraduationApplicationDto,
  ProgramRequirementsDto,
  ProgramLookupDto,
  AdmitStudentRequest,
  AttendanceSheetDto,
  AttendanceStatus,
  StudentAttendanceSummaryDto,
  AdminUserDto,
  DepartmentOptionDto,
  NotificationListDto,
  StudentLookupDto,
  AuthResultDto,
  UserProfileDto,
  MfaSetupDto,
  StudentDashboardDto,
  CourseRegistrationPreviewDto,
  EnrolledSectionSummaryDto,
  RegistrationResultDto,
  StudentGradeReportDto,
  VerifiableTranscriptDto,
  StudentInvoiceDto,
  StudentPaymentDto,
  StudentExamListItemDto,
  StudentAssignmentDto,
  CourseModuleDto,
  ExamSittingDto,
  AssignmentSubmissionDto,
  FacultyDashboardDto,
  AssignedSectionDto,
  SectionGradebookDto,
  SectionMaterialDto,
  AssignmentSubmissionDetailDto,
  FacultyLeaveRequestDto,
  StudentSummaryDto,
  SemesterDetailDto,
  CourseDetailDto,
  PendingGradeChangeDto,
  CashierDailySummaryDto,
  CashierPaymentReceiptDto,
  DigitalPaymentReceiptDetailDto,
  PendingDepositSlipDto,
  FeeStructureDto,
  InstallmentPlanDto,
  SponsorBillingDto,
  AccountsReceivableAgingDto,
  RevenueVsWaiversDto,
  LedgerStatementDto,
  ExecutiveDashboardDto,
  FacultyWorkloadDto,
  PendingApprovalSummaryDto,
  EnrollmentVerificationLetterDto,
  AcademicStanding,
  PaymentMethod,
  LeaveType,
  PrerequisiteType,
} from "./generated/types";

export type ApiUserDto = UserProfileDto;
/** Login/refresh response body: `accessToken` is absent while a TOTP code is still required. */
export interface AuthResponseDto {
  accessToken: string;
  expiresInMinutes: number;
  user: UserProfileDto;
  requiresMfa?: boolean;
}
export type MfaSetupResponseDto = MfaSetupDto;
export type { AuthResultDto };

// ==========================================
// 2. HTTP CLIENT WITH IDEMPOTENCY & JWT INTERCEPTORS
// ==========================================
const API_BASE_URL =
  typeof window !== "undefined"
    ? (window as unknown as { __API_URL__?: string }).__API_URL__ || "/api"
    : "http://localhost:5050/api";

export const apiClient = axios.create({
  baseURL: API_BASE_URL,
  withCredentials: true,
  timeout: 20000,
  headers: {
    "Content-Type": "application/json",
  },
});

/**
 * Turns any thrown error into a message safe to show to a user.
 * Understands RFC 7807 ProblemDetails (`detail` / `title` / validation `errors`) as returned by the API.
 */
export const getApiErrorMessage = (err: unknown, fallback = "Something went wrong. Please try again."): string => {
  const axiosErr = err as AxiosError<{
    detail?: string;
    title?: string;
    message?: string;
    errors?: Record<string, string[] | string> | string[];
  }>;

  if (axiosErr?.code === "ECONNABORTED") return "The server took too long to respond. Please try again.";
  if (axiosErr?.isAxiosError && !axiosErr.response) return "Cannot reach the server. Check your connection and try again.";

  const data = axiosErr?.response?.data;
  if (data) {
    if (data.errors) {
      const flat = Array.isArray(data.errors) ? data.errors : Object.values(data.errors).flat();
      if (flat.length > 0) return flat.join(" ");
    }
    if (data.detail) return data.detail;
    if (data.message) return data.message;
    if (data.title) return data.title;
  }

  if (axiosErr?.response?.status === 429) return "Too many requests. Please wait a moment and try again.";
  return err instanceof Error && err.message ? err.message : fallback;
};

let inMemoryToken: string | null = null;
let isRefreshing = false;
let failedQueue: Array<{
  resolve: (token: string) => void;
  reject: (err: unknown) => void;
}> = [];

const processQueue = (error: unknown, token: string | null = null) => {
  failedQueue.forEach((prom) => {
    if (error) {
      prom.reject(error);
    } else {
      prom.resolve(token!);
    }
  });
  failedQueue = [];
};

export const setAccessToken = (token: string | null): void => {
  inMemoryToken = token;
  if (typeof window !== "undefined") {
    (window as unknown as { __SMS_ACCESS_TOKEN__?: string | null }).__SMS_ACCESS_TOKEN__ = token;
  }
};

export const getAccessToken = (): string | null => {
  if (inMemoryToken) return inMemoryToken;
  if (typeof window !== "undefined") {
    const winToken = (window as unknown as { __SMS_ACCESS_TOKEN__?: string | null }).__SMS_ACCESS_TOKEN__;
    if (winToken) return winToken;
  }
  return null;
};

const generateIdempotencyKey = (): string => {
  const ts = Date.now();
  const rand = Math.random().toString(36).substring(2, 10);
  return `IDEM-${ts}-${rand}`;
};

// Request interceptor: attaches Bearer token & automatic Idempotency Key
apiClient.interceptors.request.use(
  (config: InternalAxiosRequestConfig) => {
    const token = getAccessToken();
    if (token && !config.headers.Authorization) {
      config.headers.Authorization = `Bearer ${token}`;
    }

    // Multipart bodies need the browser to set Content-Type (with its boundary); the instance default of application/json breaks them.
    if (typeof FormData !== "undefined" && config.data instanceof FormData) {
      config.headers.delete("Content-Type");
    }

    // Automatically attach X-Idempotency-Key for sensitive mutating operations
    const method = config.method?.toUpperCase();
    if (method === "POST" || method === "PUT" || method === "DELETE") {
      const url = config.url || "";
      const isSensitiveMutation =
        url.includes("/cashier/") ||
        url.includes("/finance/") ||
        url.includes("/register") ||
        url.includes("/drop") ||
        url.includes("/exams/answer");

      if (isSensitiveMutation && !config.headers["X-Idempotency-Key"]) {
        config.headers["X-Idempotency-Key"] = generateIdempotencyKey();
      }
    }

    return config;
  },
  (error) => Promise.reject(error)
);

// Response interceptor: automatically refreshes access token upon 401
apiClient.interceptors.response.use(
  (response) => response,
  async (error: AxiosError) => {
    const originalRequest = error.config as InternalAxiosRequestConfig & { _retry?: boolean };

    if (
      error.response?.status === 401 &&
      originalRequest &&
      !originalRequest._retry &&
      !originalRequest.url?.includes("/auth/login") &&
      !originalRequest.url?.includes("/auth/refresh-token")
    ) {
      if (isRefreshing) {
        return new Promise<string>((resolve, reject) => {
          failedQueue.push({ resolve, reject });
        })
          .then((token) => {
            originalRequest.headers.Authorization = `Bearer ${token}`;
            return apiClient(originalRequest);
          })
          .catch((err) => Promise.reject(err));
      }

      originalRequest._retry = true;
      isRefreshing = true;

      try {
        const { data } = await apiClient.post<AuthResponseDto>("/auth/refresh-token");
        setAccessToken(data.accessToken);
        processQueue(null, data.accessToken);
        originalRequest.headers.Authorization = `Bearer ${data.accessToken}`;
        return apiClient(originalRequest);
      } catch (refreshErr) {
        processQueue(refreshErr, null);
        setAccessToken(null);
        if (typeof window !== "undefined") {
          window.dispatchEvent(new CustomEvent("sms:auth-unauthorized"));
        }
        return Promise.reject(refreshErr);
      } finally {
        isRefreshing = false;
      }
    }

    return Promise.reject(error);
  }
);

// ==========================================
// 3. TANSTACK QUERY HOOKS (one per real endpoint; types come from the OpenAPI document)
// ==========================================
const get = async <T,>(url: string, params?: Record<string, unknown>): Promise<T> =>
  (await apiClient.get<T>(url, { params })).data;
const post = async <T,>(url: string, body?: unknown): Promise<T> => (await apiClient.post<T>(url, body)).data;
const put = async <T,>(url: string, body?: unknown): Promise<T> => (await apiClient.put<T>(url, body)).data;

/** Student routes accept "me" (the signed-in student). Other ids are only honoured for administrators. */
export const ME = "me";

// --- Auth ---
export const useLoginMutation = () =>
  useMutation({
    mutationFn: async (payload: { email: string; password: string; mfaCode?: string }) => {
      const data = await post<AuthResponseDto>("/auth/login", payload);
      if (data.accessToken) setAccessToken(data.accessToken);
      return data;
    },
  });

export const useForgotPasswordMutation = () =>
  useMutation({ mutationFn: (email: string) => post<{ message: string }>("/auth/forgot-password", { email }) });

export const useResetPasswordMutation = () =>
  useMutation({ mutationFn: (p: { token: string; newPassword: string }) => post<{ message: string }>("/auth/reset-password", p) });

export const useChangePasswordMutation = () =>
  useMutation({ mutationFn: (p: { currentPassword: string; newPassword: string }) => post<{ message: string }>("/auth/change-password", p) });

export const useLogoutMutation = () => {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: async () => {
      try {
        await post("/auth/logout");
      } finally {
        setAccessToken(null);
      }
    },
    onSuccess: () => queryClient.clear(),
  });
};

/** Step 1 of authenticator enrolment: asks the server for a fresh secret + QR URI. */
export const useStartMfaEnrollmentMutation = () =>
  useMutation({ mutationFn: () => post<MfaSetupDto>("/auth/mfa/setup") });

/** Step 2: proves the user can generate codes from the secret; MFA is switched on only after this succeeds. */
export const useConfirmMfaEnrollmentMutation = () =>
  useMutation({
    mutationFn: (payload: { secret: string; code: string }) =>
      post<{ success: boolean; message: string }>("/auth/mfa/verify", payload),
  });

// --- Student portal ---
const studentKey = (part: string, id: string, ...rest: unknown[]) => ["student", part, id, ...rest] as const;
const invalidateStudent = (qc: ReturnType<typeof useQueryClient>, id: string) =>
  qc.invalidateQueries({ queryKey: ["student"], predicate: (q) => q.queryKey[2] === id });

export const useStudentDashboard = (studentId: string = ME) =>
  useQuery({ queryKey: studentKey("dashboard", studentId), queryFn: () => get<StudentDashboardDto>(`/student/${studentId}/dashboard`) });

export const useAvailableSections = (studentId: string = ME, semesterId?: string) =>
  useQuery({
    queryKey: studentKey("available-sections", studentId, semesterId),
    queryFn: () => get<CourseRegistrationPreviewDto[]>(`/student/${studentId}/available-sections`, { semesterId }),
  });

export const useStudentEnrollments = (studentId: string = ME, semesterId?: string) =>
  useQuery({
    queryKey: studentKey("enrollments", studentId, semesterId),
    queryFn: () => get<EnrolledSectionSummaryDto[]>(`/student/${studentId}/enrollments`, { semesterId }),
  });

export const useRegisterCourseMutation = (studentId: string = ME) => {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (courseSectionIds: string[]) => post<RegistrationResultDto>(`/student/${studentId}/register`, courseSectionIds),
    onSuccess: () => invalidateStudent(qc, studentId),
  });
};

/** `enrollmentId` may be an enrollment id or the id of a section the student is currently enrolled in. */
export const useDropCourseMutation = (studentId: string = ME) => {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (payload: { enrollmentId: string; reason?: string }) =>
      post<RegistrationResultDto>(`/student/${studentId}/drop`, {
        enrollmentId: payload.enrollmentId,
        reason: payload.reason ?? "Student requested course drop",
      }),
    onSuccess: () => invalidateStudent(qc, studentId),
  });
};

export const useStudentGrades = (studentId: string = ME) =>
  useQuery({ queryKey: studentKey("grades", studentId), queryFn: () => get<StudentGradeReportDto>(`/student/${studentId}/grades`) });

export const useOfficialTranscript = (studentId: string = ME, enabled = true) =>
  useQuery({
    queryKey: studentKey("transcript", studentId),
    queryFn: () => get<VerifiableTranscriptDto>(`/student/${studentId}/transcript`),
    enabled,
    retry: false,
  });

export const useStudentInvoices = (studentId: string = ME) =>
  useQuery({ queryKey: studentKey("invoices", studentId), queryFn: () => get<StudentInvoiceDto[]>(`/student/${studentId}/invoices`) });

export const useStudentPayments = (studentId: string = ME) =>
  useQuery({ queryKey: studentKey("payments", studentId), queryFn: () => get<StudentPaymentDto[]>(`/student/${studentId}/payments`) });

export const useUploadDepositSlipMutation = (studentId: string = ME) => {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (payload: { file: File; semesterId?: string; amount: number; bankReferenceNumber: string; currency?: string }) => {
      const form = new FormData();
      form.append("File", payload.file);
      if (payload.semesterId) form.append("SemesterId", payload.semesterId);
      form.append("Amount", String(payload.amount));
      form.append("BankReferenceNumber", payload.bankReferenceNumber);
      if (payload.currency) form.append("Currency", payload.currency);
      return post<string>(`/student/${studentId}/deposit-slips`, form);
    },
    onSuccess: () => invalidateStudent(qc, studentId),
  });
};

export const useStudentAssignments = (studentId: string = ME) =>
  useQuery({ queryKey: studentKey("assignments", studentId), queryFn: () => get<StudentAssignmentDto[]>(`/student/${studentId}/assignments`) });

export const useCourseModules = (courseSectionId: string | undefined, studentId: string = ME) =>
  useQuery({
    queryKey: studentKey("modules", studentId, courseSectionId),
    queryFn: () => get<CourseModuleDto[]>(`/student/${studentId}/modules/${courseSectionId}`),
    enabled: Boolean(courseSectionId),
  });

export const useSubmitAssignmentFileMutation = (studentId: string = ME) => {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (payload: { assignmentId: string; file: File }) => {
      const form = new FormData();
      form.append("File", payload.file);
      return post<AssignmentSubmissionDto>(`/student/${studentId}/assignments/${payload.assignmentId}/upload`, form);
    },
    onSuccess: () => invalidateStudent(qc, studentId),
  });
};

export const useStudentAttendance = (studentId: string = ME) =>
  useQuery({ queryKey: studentKey("attendance", studentId), queryFn: () => get<StudentAttendanceSummaryDto[]>(`/student/${studentId}/attendance`) });

export const useStudentExams = (studentId: string = ME) =>
  useQuery({ queryKey: studentKey("exams", studentId), queryFn: () => get<StudentExamListItemDto[]>(`/student/${studentId}/exams`) });

// Exam routes take the student's Guid, not "me": pass the studentId from the session.
export const useStartExamMutation = (studentId: string) => {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (examId: string) => post<ExamSittingDto>(`/student/${studentId}/exams/${examId}/start`),
    onSuccess: () => invalidateStudent(qc, studentId),
  });
};

export const useSubmitExamAnswerMutation = (studentId: string) =>
  useMutation({
    mutationFn: (payload: { examSittingId: string; questionId: string; answerText?: string; selectedOptionId?: string }) =>
      post<boolean>(`/student/${studentId}/exams/answer`, { studentId, ...payload }),
  });

export const useFinishExamMutation = (studentId: string) => {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (examSittingId: string) => post<number>(`/student/${studentId}/exams/${examSittingId}/finish`),
    onSuccess: () => invalidateStudent(qc, studentId),
  });
};

// --- Faculty workspace (facultyUserId = the signed-in teacher's user id) ---
export const useFacultyDashboard = (facultyUserId: string) =>
  useQuery({ queryKey: ["faculty", "dashboard", facultyUserId], queryFn: () => get<FacultyDashboardDto>(`/faculty/${facultyUserId}/dashboard`), enabled: !!facultyUserId });

export const useFacultySections = (facultyUserId: string) =>
  useQuery({ queryKey: ["faculty", "sections", facultyUserId], queryFn: () => get<AssignedSectionDto[]>(`/faculty/${facultyUserId}/sections`), enabled: !!facultyUserId });

export const useAttendanceSheet = (facultyUserId: string, courseSectionId: string | undefined, date: string) =>
  useQuery({
    queryKey: ["faculty", "attendance", courseSectionId, date],
    queryFn: () => get<AttendanceSheetDto>(`/faculty/${facultyUserId}/sections/${courseSectionId}/attendance`, { date }),
    enabled: !!facultyUserId && !!courseSectionId,
  });

export const useSaveAttendanceMutation = (facultyUserId: string) => {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (p: { courseSectionId: string; date: string; marks: { studentId: string; status: AttendanceStatus; note?: string }[] }) =>
      put<number>(`/faculty/${facultyUserId}/sections/${p.courseSectionId}/attendance?date=${p.date}`, { marks: p.marks }),
    onSuccess: () => qc.invalidateQueries({ queryKey: ["faculty", "attendance"] }),
  });
};

export const useSectionGradebook = (facultyUserId: string, courseSectionId: string | undefined) =>
  useQuery({
    queryKey: ["faculty", "gradebook", courseSectionId],
    queryFn: () => get<SectionGradebookDto>(`/faculty/${facultyUserId}/sections/${courseSectionId}/gradebook`),
    enabled: !!facultyUserId && !!courseSectionId,
  });

export const useUpdateGradeMutation = (facultyUserId: string) => {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (p: { gradeRecordId: string; continuousScore: number; examScore: number }) =>
      put<boolean>(`/faculty/${facultyUserId}/grades/${p.gradeRecordId}`, { continuousScore: p.continuousScore, examScore: p.examScore }),
    onSuccess: () => qc.invalidateQueries({ queryKey: ["faculty", "gradebook"] }),
  });
};

export const useSubmitSectionGradesMutation = (facultyUserId: string) => {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (courseSectionId: string) => post<boolean>(`/faculty/${facultyUserId}/sections/${courseSectionId}/submit-grades`),
    onSuccess: () => qc.invalidateQueries({ queryKey: ["faculty", "gradebook"] }),
  });
};

export const useRequestGradeChangeMutation = (facultyUserId: string) =>
  useMutation({
    mutationFn: (p: { gradeRecordId: string; proposedContinuousScore: number; proposedExamScore: number; justification: string }) =>
      post<string>(`/faculty/${facultyUserId}/grades/request-change`, { facultyUserId, ...p }),
  });

export const useSectionMaterials = (facultyUserId: string, courseSectionId: string | undefined) =>
  useQuery({
    queryKey: ["faculty", "materials", courseSectionId],
    queryFn: () => get<SectionMaterialDto[]>(`/faculty/${facultyUserId}/sections/${courseSectionId}/materials`),
    enabled: !!facultyUserId && !!courseSectionId,
  });

export const useUploadMaterialFileMutation = (facultyUserId: string) => {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (p: { courseSectionId: string; file: File; title: string; description?: string; displayOrder?: number }) => {
      const form = new FormData();
      form.append("File", p.file);
      form.append("Title", p.title);
      if (p.description) form.append("Description", p.description);
      form.append("DisplayOrder", String(p.displayOrder ?? 1));
      return post<string>(`/faculty/${facultyUserId}/sections/${p.courseSectionId}/materials/upload`, form);
    },
    onSuccess: () => qc.invalidateQueries({ queryKey: ["faculty", "materials"] }),
  });
};

export const useCreateAnnouncementMutation = (facultyUserId: string) =>
  useMutation({
    mutationFn: (p: { courseSectionId: string; title: string; contentHtml: string; isPinned: boolean }) =>
      post<string>(`/faculty/${facultyUserId}/sections/${p.courseSectionId}/announcements`, p),
  });

export const useCreateAssignmentMutation = (facultyUserId: string) =>
  useMutation({
    mutationFn: (p: { courseSectionId: string; title: string; descriptionHtml: string; maxScore: number; deadlineUtc: string }) =>
      post<string>(`/faculty/${facultyUserId}/sections/${p.courseSectionId}/assignments`, { ...p, allowedExtensions: [] }),
  });

export const useAssignmentSubmissions = (facultyUserId: string, assignmentId: string | undefined) =>
  useQuery({
    queryKey: ["faculty", "submissions", assignmentId],
    queryFn: () => get<AssignmentSubmissionDetailDto[]>(`/faculty/${facultyUserId}/assignments/${assignmentId}/submissions`),
    enabled: !!facultyUserId && !!assignmentId,
  });

export const useGradeSubmissionMutation = (facultyUserId: string) => {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (p: { submissionId: string; score: number; feedback?: string }) =>
      post<boolean>(`/faculty/${facultyUserId}/submissions/${p.submissionId}/grade`, { score: p.score, feedback: p.feedback }),
    onSuccess: () => qc.invalidateQueries({ queryKey: ["faculty", "submissions"] }),
  });
};

export const useSectionAssignments = (facultyUserId: string, courseSectionId: string | undefined) =>
  useQuery({
    queryKey: ["faculty", "assignments", courseSectionId],
    queryFn: () => get<SectionAssignmentDto[]>(`/faculty/${facultyUserId}/sections/${courseSectionId}/assignments`),
    enabled: !!facultyUserId && !!courseSectionId,
  });

export const useSectionExams = (facultyUserId: string, courseSectionId: string | undefined) =>
  useQuery({
    queryKey: ["faculty", "exams", courseSectionId],
    queryFn: () => get<SectionExamDto[]>(`/faculty/${facultyUserId}/sections/${courseSectionId}/exams`),
    enabled: !!facultyUserId && !!courseSectionId,
  });

export const useExamResults = (facultyUserId: string, examId: string | undefined) =>
  useQuery({
    queryKey: ["faculty", "exam-results", examId],
    queryFn: () => get<ExamResultsDto>(`/faculty/${facultyUserId}/exams/${examId}/results`),
    enabled: !!facultyUserId && !!examId,
  });

export type NewExamQuestion = {
  questionNumber: number;
  questionTextHtml: string;
  questionType: "MultipleChoice" | "TrueFalse" | "ShortAnswer" | "SubjectiveEssay";
  points: number;
  options: { optionTextHtml: string; isCorrect: boolean; displayOrder: number }[];
};

export const useCreateExamMutation = (facultyUserId: string) => {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (p: {
      courseSectionId: string; title: string; descriptionHtml: string; durationMinutes: number;
      startWindowUtc: string; endWindowUtc: string; totalMarks: number; passMarks: number; randomizeQuestions: boolean;
      questions: NewExamQuestion[];
    }) => post<string>(`/faculty/${facultyUserId}/sections/${p.courseSectionId}/exams`, { facultyUserId, ...p }),
    onSuccess: () => qc.invalidateQueries({ queryKey: ["faculty", "exams"] }),
  });
};

export const usePublishExamMutation = (facultyUserId: string) => {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (p: { examId: string; publish: boolean }) =>
      post<boolean>(`/faculty/${facultyUserId}/exams/${p.examId}/${p.publish ? "publish" : "unpublish"}`),
    onSuccess: () => qc.invalidateQueries({ queryKey: ["faculty", "exams"] }),
  });
};

export const useGradeExamAnswerMutation = (facultyUserId: string) => {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (p: { answerId: string; points: number; comments?: string }) =>
      post<number>(`/faculty/${facultyUserId}/exams/answers/${p.answerId}/grade`, { points: p.points, comments: p.comments }),
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ["faculty", "exam-results"] });
      qc.invalidateQueries({ queryKey: ["faculty", "exams"] });
    },
  });
};

export const useFacultyLeaveRequests = (facultyUserId: string) =>
  useQuery({ queryKey: ["faculty", "leave", facultyUserId], queryFn: () => get<FacultyLeaveRequestDto[]>(`/faculty/${facultyUserId}/leave`), enabled: !!facultyUserId });

export const useApplyForLeaveMutation = (facultyUserId: string) => {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (p: { leaveType: LeaveType; startDate: string; endDate: string; reason: string; substituteFacultyUserId?: string }) =>
      post<string>(`/faculty/${facultyUserId}/leave`, p),
    onSuccess: () => qc.invalidateQueries({ queryKey: ["faculty", "leave", facultyUserId] }),
  });
};

// --- Registrar desk ---
export const useRegistrarStudents = (filters: { search?: string; programId?: string; standing?: AcademicStanding } = {}) =>
  useQuery({ queryKey: ["registrar", "students", filters], queryFn: () => get<StudentSummaryDto[]>("/registrar/students", filters) });

export interface PageResult<T> {
  items: T[];
  total: number;
}

/** Default page size of the paged list endpoints. */
export const PAGE_SIZE = 50;

/** GET a paged list: 1-based page; the API sends the full match count in X-Total-Count. */
const getPage = async <T,>(url: string, page: number, params: Record<string, unknown> = {}): Promise<PageResult<T>> => {
  const res = await apiClient.get<T[]>(url, { params: { ...params, page, pageSize: PAGE_SIZE } });
  return { items: res.data, total: Number(res.headers["x-total-count"] ?? res.data.length) };
};

/** Server-paged student list (page is 1-based); the API reports the full match count in X-Total-Count. */
export const useRegistrarStudentsPage = (filters: { search?: string; programId?: string; standing?: AcademicStanding }, page: number, pageSize = 25) =>
  useQuery({
    queryKey: ["registrar", "students", "page", filters, page, pageSize],
    queryFn: async (): Promise<PageResult<StudentSummaryDto>> => {
      const res = await apiClient.get<StudentSummaryDto[]>("/registrar/students", { params: { ...filters, page, pageSize } });
      return { items: res.data, total: Number(res.headers["x-total-count"] ?? res.data.length) };
    },
    placeholderData: (prev) => prev,
  });

export const useRegistrarStudentTranscript = (studentId: string | undefined) =>
  useQuery({
    queryKey: ["registrar", "transcript", studentId],
    queryFn: () => get<VerifiableTranscriptDto>(`/registrar/students/${studentId}/transcript`),
    enabled: !!studentId,
  });

export const useSemesters = () => useQuery({ queryKey: ["registrar", "semesters"], queryFn: () => get<SemesterDetailDto[]>("/registrar/semesters") });
export const useCourses = (departmentId?: string) =>
  useQuery({ queryKey: ["registrar", "courses", departmentId], queryFn: () => get<CourseDetailDto[]>("/registrar/courses", { departmentId }) });

export const useAcademicHolds = (studentId: string | undefined) =>
  useQuery({
    queryKey: ["registrar", "holds", studentId],
    queryFn: () => get<AcademicHoldDto[]>(`/registrar/students/${studentId}/holds/academic`),
    enabled: !!studentId,
  });

export const useProgramLookup = () =>
  useQuery({ queryKey: ["lookup", "programs"], queryFn: () => get<ProgramLookupDto[]>("/lookup/programs") });

/** The student is emailed a link to choose their own password; the registrar never handles one. */
export const useAdmitStudentMutation = () => {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (p: AdmitStudentRequest) => post<StudentSummaryDto>("/registrar/students/admit", p),
    onSuccess: () => qc.invalidateQueries({ queryKey: ["registrar"] }),
  });
};

export const useSetAcademicStandingMutation = () => {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (p: { studentId: string; standing: AcademicStanding; reason: string }) =>
      put<boolean>(`/registrar/students/${p.studentId}/academic-standing`, { standing: p.standing, reason: p.reason }),
    onSuccess: () => qc.invalidateQueries({ queryKey: ["registrar"] }),
  });
};

export const useApplyAcademicHoldMutation = () => {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (p: { studentId: string; reason: string }) => post<string>(`/registrar/students/${p.studentId}/holds/academic`, { reason: p.reason }),
    onSuccess: () => qc.invalidateQueries({ queryKey: ["registrar"] }),
  });
};

export const useReleaseAcademicHoldMutation = () => {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (holdId: string) => post<boolean>(`/registrar/holds/academic/${holdId}/release`, {}),
    onSuccess: () => qc.invalidateQueries({ queryKey: ["registrar"] }),
  });
};

export const useGradeChangeRequests = (page = 1) =>
  useQuery({ queryKey: ["registrar", "grade-changes", page], queryFn: () => getPage<PendingGradeChangeDto>("/registrar/grades/change-requests", page), placeholderData: (prev) => prev });

export const useReviewGradeChangeMutation = () => {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (p: { requestId: string; approved: boolean; notes?: string }) =>
      post<boolean>(`/registrar/grades/change-requests/${p.requestId}/review`, { approved: p.approved, notes: p.notes }),
    onSuccess: () => qc.invalidateQueries({ queryKey: ["registrar", "grade-changes"] }),
  });
};

export const usePublishGradesMutation = () =>
  useMutation({ mutationFn: (semesterId: string) => post<number>("/registrar/grades/publish", { semesterId }) });

export const useConfigurePrerequisiteMutation = () =>
  useMutation({
    mutationFn: (p: { courseId: string; prerequisiteCourseId: string; type: PrerequisiteType; minimumGrade: string }) =>
      post<boolean>(`/registrar/courses/${p.courseId}/prerequisites`, p),
  });

/** Downloads an uploaded file through the authenticated API (stored URLs look like /storage/uploads/...) and opens it. */
export async function openProtectedFile(storageUrl: string): Promise<void> {
  const rel = storageUrl.replace(/^\/?storage\/uploads\//, "");
  const res = await apiClient.get<Blob>(`/files/${rel.split("/").map(encodeURIComponent).join("/")}`, { responseType: "blob" });
  const url = URL.createObjectURL(res.data);
  window.open(url, "_blank", "noopener");
  setTimeout(() => URL.revokeObjectURL(url), 60_000);
}

// --- Administration (SuperAdmin) ---
export type StaffRoleName =
  | "Teacher" | "Registrar" | "Secretary" | "Cashier" | "FinanceOfficer" | "FinanceDirector"
  | "DepartmentHead" | "Dean" | "AcademicVP" | "SuperAdmin";

export const useAdminUsers = (search: string, page = 1) =>
  useQuery({ queryKey: ["admin", "users", search, page], queryFn: () => getPage<AdminUserDto>("/admin/users", page, { search: search || undefined }), placeholderData: (prev) => prev });

export const useAdminDepartments = () =>
  useQuery({ queryKey: ["admin", "departments"], queryFn: () => get<DepartmentOptionDto[]>("/admin/departments") });

export const useCreateStaffUserMutation = () => {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (p: { email: string; firstName: string; lastName: string; roles: StaffRoleName[]; departmentId?: string; title?: string }) =>
      post<AdminUserDto>("/admin/users", p),
    onSuccess: () => qc.invalidateQueries({ queryKey: ["admin", "users"] }),
  });
};

export const useSetUserRolesMutation = () => {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (p: { userId: string; roles: StaffRoleName[] }) => put<AdminUserDto>(`/admin/users/${p.userId}/roles`, { roles: p.roles }),
    onSuccess: () => qc.invalidateQueries({ queryKey: ["admin", "users"] }),
  });
};

export const useUserAdminActionMutation = () => {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (p: { userId: string; action: "activate" | "deactivate" | "unlock" | "reset-mfa" }) =>
      post<AdminUserDto>(`/admin/users/${p.userId}/${p.action}`),
    onSuccess: () => qc.invalidateQueries({ queryKey: ["admin", "users"] }),
  });
};

// --- Notifications (any signed-in user) ---
export const useNotifications = () =>
  useQuery({ queryKey: ["notifications"], queryFn: () => get<NotificationListDto>("/notifications"), refetchInterval: 60_000 });

export const useMarkNotificationsReadMutation = () => {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (id?: string) => post<number>(id ? `/notifications/${id}/read` : "/notifications/read-all"),
    onSuccess: () => qc.invalidateQueries({ queryKey: ["notifications"] }),
  });
};

// --- Lookups for desks without registrar access (identity fields only) ---
export const useStudentLookup = (search: string) =>
  useQuery({
    queryKey: ["lookup", "students", search],
    queryFn: () => get<StudentLookupDto[]>("/lookup/students", { search }),
    enabled: search.trim().length >= 2,
  });

export const useSemesterLookup = () =>
  useQuery({ queryKey: ["lookup", "semesters"], queryFn: () => get<SemesterDetailDto[]>("/lookup/semesters") });

// --- Cashier desk ---
export const useCashierDailyCollection = (date?: string) =>
  useQuery({ queryKey: ["cashier", "daily", date], queryFn: () => get<CashierDailySummaryDto>("/cashier/daily-collection", { date }) });

export const useRecordPaymentMutation = () => {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (p: { studentId: string; amount: number; currency: string; paymentMethod: PaymentMethod; transactionReference?: string; idempotencyKey?: string }) =>
      apiClient
        .post<CashierPaymentReceiptDto>("/cashier/payments/record", p, { headers: p.idempotencyKey ? { "X-Idempotency-Key": p.idempotencyKey } : undefined })
        .then((r) => r.data),
    onSuccess: () => qc.invalidateQueries({ queryKey: ["cashier"] }),
  });
};

export const usePaymentReceipt = (paymentId: string | undefined) =>
  useQuery({ queryKey: ["cashier", "receipt", paymentId], queryFn: () => get<DigitalPaymentReceiptDetailDto>(`/cashier/receipts/${paymentId}`), enabled: !!paymentId });

export const usePendingDepositSlips = (page = 1) =>
  useQuery({ queryKey: ["cashier", "pending-slips", page], queryFn: () => getPage<PendingDepositSlipDto>("/cashier/deposit-slips/pending", page), placeholderData: (prev) => prev });

export const useVerifyDepositSlipMutation = () => {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (p: { paymentId: string; approved: boolean; rejectionReason?: string }) =>
      post<boolean>(`/cashier/deposit-slips/${p.paymentId}/verify`, { approved: p.approved, rejectionReason: p.rejectionReason }),
    onSuccess: () => qc.invalidateQueries({ queryKey: ["cashier"] }),
  });
};

// --- Finance office ---
export const useFeeStructures = (programId?: string) =>
  useQuery({ queryKey: ["finance", "fee-structures", programId], queryFn: () => get<FeeStructureDto[]>("/finance/fee-structures", { programId }) });

export const useInstallmentPlans = (academicCalendarYearId?: string) =>
  useQuery({ queryKey: ["finance", "installment-plans", academicCalendarYearId], queryFn: () => get<InstallmentPlanDto[]>("/finance/installment-plans", { academicCalendarYearId }) });

export const useSponsorBillings = (studentId?: string, semesterId?: string) =>
  useQuery({ queryKey: ["finance", "sponsor-billings", studentId, semesterId], queryFn: () => get<SponsorBillingDto[]>("/finance/sponsor-billings", { studentId, semesterId }) });

export const useAccountsReceivableAging = () =>
  useQuery({ queryKey: ["finance", "aging"], queryFn: () => get<AccountsReceivableAgingDto>("/finance/aging-report") });

export const useRevenueReport = (semesterId?: string) =>
  useQuery({ queryKey: ["finance", "revenue", semesterId], queryFn: () => get<RevenueVsWaiversDto>("/finance/revenue-report", { semesterId }) });

export const useStudentLedger = (studentId: string | undefined) =>
  useQuery({ queryKey: ["finance", "ledger", studentId], queryFn: () => get<LedgerStatementDto>(`/finance/students/${studentId}/ledger`), enabled: !!studentId });

export const useGenerateSemesterInvoicesMutation = () => {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (semesterId: string) => post<number>("/finance/invoices/generate-semester", { semesterId }),
    onSuccess: () => qc.invalidateQueries({ queryKey: ["finance"] }),
  });
};

export const useEvaluateFinancialHoldsMutation = () =>
  useMutation({ mutationFn: (p: { thresholdAmount: number; currency?: string }) => post<number>("/finance/holds/evaluate", { currency: "USD", ...p }) });

// --- Management (department heads, deans, VPs) ---
export const useExecutiveDashboard = () => useQuery({ queryKey: ["management", "dashboard"], queryFn: () => get<ExecutiveDashboardDto>("/management/dashboard") });
export const useFacultyWorkload = (departmentId?: string) =>
  useQuery({ queryKey: ["management", "workload", departmentId], queryFn: () => get<FacultyWorkloadDto[]>("/management/faculty-workload", { departmentId }) });
export const usePendingLeaveApprovals = (isDean: boolean, page = 1) =>
  useQuery({ queryKey: ["management", "leave", isDean, page], queryFn: () => getPage<PendingApprovalSummaryDto>("/management/leave/pending", page, { isDean }), placeholderData: (prev) => prev });

export const useReviewLeaveMutation = () => {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (p: { leaveRequestId: string; tier: "chair" | "dean"; approved: boolean; notes?: string }) =>
      post<boolean>(`/management/leave/${p.leaveRequestId}/${p.tier}-review`, { approved: p.approved, notes: p.notes }),
    onSuccess: () => qc.invalidateQueries({ queryKey: ["management"] }),
  });
};

export const useAssignInstructorMutation = () =>
  useMutation({ mutationFn: (p: { courseSectionId: string; instructorUserId: string }) => post<boolean>(`/management/sections/${p.courseSectionId}/assign-instructor`, { instructorUserId: p.instructorUserId }) });

export const useApproveOverloadMutation = () =>
  useMutation({
    mutationFn: (p: { studentId: string; semesterId: string; maxCredits: number; justification?: string }) =>
      post<boolean>(`/management/students/${p.studentId}/approve-overload`, p),
  });

// --- Secretary ---
export const useVerificationLetter = (studentId: string | undefined) =>
  useQuery({ queryKey: ["secretary", "letter", studentId], queryFn: () => get<EnrollmentVerificationLetterDto>(`/secretary/students/${studentId}/verification-letter`), enabled: !!studentId });


// ==========================================
// DEGREE AUDIT & GRADUATION
// ==========================================
export const useDegreeAudit = (studentId: string = ME) =>
  useQuery({ queryKey: studentKey("degree-audit", studentId), queryFn: () => get<DegreeAuditDto>(`/student/${studentId}/degree-audit`) });

export const useApplyForGraduationMutation = (studentId: string = ME) => {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (note?: string) => post<{ id: string }>(`/student/${studentId}/graduation-application`, { note }),
    onSuccess: () => invalidateStudent(qc, studentId),
  });
};

export const useWithdrawGraduationMutation = (studentId: string = ME) => {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: async () => { await apiClient.delete(`/student/${studentId}/graduation-application`); },
    onSuccess: () => invalidateStudent(qc, studentId),
  });
};

export const useRegistrarDegreeAudit = (studentId: string | undefined) =>
  useQuery({
    queryKey: ["registrar", "degree-audit", studentId],
    queryFn: () => get<DegreeAuditDto>(`/registrar/students/${studentId}/degree-audit`),
    enabled: !!studentId,
  });

export const useGraduationApplications = (status?: string, page = 1) =>
  useQuery({
    queryKey: ["registrar", "graduation-applications", status, page],
    queryFn: () => getPage<GraduationApplicationDto>("/registrar/graduation-applications", page, { status }),
    placeholderData: (prev) => prev,
  });

export const useReviewGraduationMutation = () => {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (v: { id: string; approve: boolean; note?: string }) =>
      post<void>(`/registrar/graduation-applications/${v.id}/review`, { approve: v.approve, note: v.note }),
    onSuccess: () => qc.invalidateQueries({ queryKey: ["registrar"] }),
  });
};

export const useProgramRequirements = (programId: string | undefined) =>
  useQuery({
    queryKey: ["registrar", "requirements", programId],
    queryFn: () => get<ProgramRequirementsDto>(`/registrar/programs/${programId}/requirements`),
    enabled: !!programId,
  });

export const useSetProgramRequirementsMutation = (programId: string) => {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (courseIds: string[]) => put<ProgramRequirementsDto>(`/registrar/programs/${programId}/requirements`, { courseIds }),
    onSuccess: () => qc.invalidateQueries({ queryKey: ["registrar"] }),
  });
};


// ==========================================
// ADMISSIONS
// ==========================================
export interface ApplyForAdmissionInput {
  firstName: string; lastName: string; email: string; phoneNumber?: string; dateOfBirth: string;
  programId: string; previousSchool: string; previousGpa?: number; statement?: string;
}

export const useOpenPrograms = () =>
  useQuery({ queryKey: ["admissions", "programs"], queryFn: () => get<OpenProgramDto[]>("/admissions/programs") });

export const useApplyForAdmissionMutation = () =>
  useMutation({ mutationFn: (v: ApplyForAdmissionInput) => post<ApplicationReceiptDto>("/admissions/apply", v) });

export const useApplicationStatusMutation = () =>
  useMutation({ mutationFn: (v: { referenceNumber: string; email: string }) => post<ApplicationStatusDto>("/admissions/status", v) });

export const useAdmissionApplications = (status?: string, page = 1) =>
  useQuery({ queryKey: ["registrar", "admissions", status, page], queryFn: () => getPage<AdmissionApplicationDto>("/admissions/applications", page, { status }), placeholderData: (prev) => prev });

export const useDecideApplicationMutation = () => {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (v: { id: string; decision: "UnderReview" | "Accepted" | "Rejected"; note?: string }) =>
      post<void>(`/admissions/applications/${v.id}/decision`, { decision: v.decision, note: v.note }),
    onSuccess: () => qc.invalidateQueries({ queryKey: ["registrar", "admissions"] }),
  });
};

export const useEnrollApplicantMutation = () => {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (v: { id: string; admissionDate: string; currentSemesterId?: string }) =>
      post<{ studentId: string }>(`/admissions/applications/${v.id}/enroll`, { admissionDate: v.admissionDate, currentSemesterId: v.currentSemesterId }),
    onSuccess: () => qc.invalidateQueries({ queryKey: ["registrar"] }),
  });
};


// ==========================================
// WAITLISTS
// ==========================================
export const useWaitlist = (studentId: string = ME) =>
  useQuery({ queryKey: studentKey("waitlist", studentId), queryFn: () => get<WaitlistEntryDto[]>(`/student/${studentId}/waitlist`) });

export const useJoinWaitlistMutation = (studentId: string = ME) => {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (courseSectionId: string) => post<{ id: string }>(`/student/${studentId}/waitlist`, { courseSectionId }),
    onSuccess: () => invalidateStudent(qc, studentId),
  });
};

export const useLeaveWaitlistMutation = (studentId: string = ME) => {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: async (entryId: string) => { await apiClient.delete(`/student/${studentId}/waitlist/${entryId}`); },
    onSuccess: () => invalidateStudent(qc, studentId),
  });
};


// ==========================================
// ADVISING
// ==========================================
export const useStudentAdvising = (studentId: string = ME) =>
  useQuery({ queryKey: studentKey("advising", studentId), queryFn: () => get<StudentAdvisingDto>(`/student/${studentId}/advising`) });

export const useAdvisees = () =>
  useQuery({ queryKey: ["advising", "advisees"], queryFn: () => get<AdviseeDto[]>("/advising/advisees") });

export const useAdviseeDetail = (studentId: string | undefined) =>
  useQuery({
    queryKey: ["advising", "advisee", studentId],
    queryFn: () => get<AdviseeDetailDto>(`/advising/advisees/${studentId}`),
    enabled: !!studentId,
  });

export const useAddAdvisingNoteMutation = (studentId: string) => {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (v: { text: string; visibleToStudent: boolean }) => post<{ id: string }>(`/advising/advisees/${studentId}/notes`, v),
    onSuccess: () => qc.invalidateQueries({ queryKey: ["advising"] }),
  });
};

export const useAdvisors = () =>
  useQuery({ queryKey: ["registrar", "advisors"], queryFn: () => get<AdvisorLookupDto[]>("/registrar/advisors") });

export const useAssignAdvisorMutation = () => {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (v: { studentId: string; advisorUserId: string | null }) =>
      put<void>(`/registrar/students/${v.studentId}/advisor`, { advisorUserId: v.advisorUserId }),
    onSuccess: () => qc.invalidateQueries({ queryKey: ["registrar"] }),
  });
};

export const useAssignProgramAdvisorMutation = () => {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (v: { programId: string; advisorUserId: string }) =>
      post<number>(`/registrar/programs/${v.programId}/assign-advisor`, { advisorUserId: v.advisorUserId }),
    onSuccess: () => qc.invalidateQueries({ queryKey: ["registrar"] }),
  });
};


// ==========================================
// TRANSFER CREDIT
// ==========================================
export interface SubmitTransferCreditInput {
  institution: string; externalCourseCode: string; externalCourseTitle: string;
  externalCredits: number; externalGrade?: string; note?: string;
}

export const useTransferCredits = (studentId: string = ME) =>
  useQuery({ queryKey: studentKey("transfer-credits", studentId), queryFn: () => get<TransferCreditDto[]>(`/student/${studentId}/transfer-credits`) });

export const useSubmitTransferCreditMutation = (studentId: string = ME) => {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (v: SubmitTransferCreditInput) => post<{ id: string }>(`/student/${studentId}/transfer-credits`, v),
    onSuccess: () => invalidateStudent(qc, studentId),
  });
};

export const useRegistrarTransferCredits = (status?: string, page = 1) =>
  useQuery({ queryKey: ["registrar", "transfer-credits", status, page], queryFn: () => getPage<TransferCreditDto>("/registrar/transfer-credits", page, { status }), placeholderData: (prev) => prev });

export const useReviewTransferCreditMutation = () => {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (v: { id: string; approve: boolean; mappedCourseId?: string; creditsAwarded: number; note?: string }) =>
      post<void>(`/registrar/transfer-credits/${v.id}/review`, v),
    onSuccess: () => qc.invalidateQueries({ queryKey: ["registrar"] }),
  });
};


// ==========================================
// GUARDIANS (parent portal)
// ==========================================
export const useMyGuardians = (studentId: string = ME) =>
  useQuery({ queryKey: studentKey("guardians", studentId), queryFn: () => get<GuardianDto[]>(`/student/${studentId}/guardians`) });

export const useInviteGuardianMutation = (studentId: string = ME) => {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (v: { email: string; firstName: string; lastName: string; relationship: string }) =>
      post<{ id: string }>(`/student/${studentId}/guardians`, v),
    onSuccess: () => invalidateStudent(qc, studentId),
  });
};

export const useRevokeGuardianMutation = (studentId: string = ME) => {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: async (linkId: string) => { await apiClient.delete(`/student/${studentId}/guardians/${linkId}`); },
    onSuccess: () => invalidateStudent(qc, studentId),
  });
};

export const useChildren = () =>
  useQuery({ queryKey: ["guardian", "children"], queryFn: () => get<ChildDto[]>("/guardian/children") });

const childKey = (part: string, id: string | undefined) => ["guardian", part, id] as const;

export const useChildGrades = (id: string | undefined) =>
  useQuery({ queryKey: childKey("grades", id), queryFn: () => get<StudentGradeReportDto>(`/guardian/children/${id}/grades`), enabled: !!id });
export const useChildEnrollments = (id: string | undefined) =>
  useQuery({ queryKey: childKey("enrollments", id), queryFn: () => get<EnrolledSectionSummaryDto[]>(`/guardian/children/${id}/enrollments`), enabled: !!id });
export const useChildInvoices = (id: string | undefined) =>
  useQuery({ queryKey: childKey("invoices", id), queryFn: () => get<StudentInvoiceDto[]>(`/guardian/children/${id}/invoices`), enabled: !!id });
export const useChildAttendance = (id: string | undefined) =>
  useQuery({ queryKey: childKey("attendance", id), queryFn: () => get<StudentAttendanceSummaryDto[]>(`/guardian/children/${id}/attendance`), enabled: !!id });
export const useChildDegreeAudit = (id: string | undefined) =>
  useQuery({ queryKey: childKey("degree-audit", id), queryFn: () => get<DegreeAuditDto>(`/guardian/children/${id}/degree-audit`), enabled: !!id });


// ==========================================
// COURSE EVALUATIONS
// ==========================================
export interface EvaluationInput { clarity: number; organization: number; fairAssessment: number; support: number; overall: number; comment?: string }

export const usePendingEvaluations = (studentId: string = ME) =>
  useQuery({ queryKey: studentKey("evaluations", studentId), queryFn: () => get<PendingEvaluationDto[]>(`/student/${studentId}/evaluations`) });

export const useSubmitEvaluationMutation = (studentId: string = ME) => {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (v: { enrollmentId: string } & EvaluationInput) => {
      const { enrollmentId, ...body } = v;
      return post<void>(`/student/${studentId}/evaluations/${enrollmentId}`, body);
    },
    onSuccess: () => invalidateStudent(qc, studentId),
  });
};

/** Teachers see their own sections; department heads, deans, VPs and admins see every section. */
export const useEvaluationResults = (oversight: boolean, semesterId?: string) =>
  useQuery({
    queryKey: ["evaluations", oversight ? "summary" : "mine", semesterId],
    queryFn: () => oversight
      ? get<SectionEvaluationSummaryDto[]>("/evaluations/summary", { semesterId })
      : get<SectionEvaluationSummaryDto[]>("/evaluations/mine"),
  });


// ==========================================
// DOCUMENTS & VERIFICATION
// ==========================================
/** Public: anyone holding a printed document can check its code. */
export const useVerifyDocument = (code: string | null) =>
  useQuery({
    queryKey: ["verify", code],
    queryFn: () => get<DocumentVerificationDto>(`/verify/${encodeURIComponent(code!)}`),
    enabled: !!code,
    retry: false,
  });

export const useEnrollmentLetter = (enabled: boolean, studentId: string = ME) =>
  useQuery({
    queryKey: studentKey("enrollment-letter", studentId),
    queryFn: () => get<EnrollmentLetterDto>(`/student/${studentId}/enrollment-letter`),
    enabled,
    retry: false,
  });

export const useStudentDocuments = (studentId: string = ME) =>
  useQuery({ queryKey: studentKey("documents", studentId), queryFn: () => get<IssuedDocumentDto[]>(`/student/${studentId}/documents`) });

export const useRevokeDocumentMutation = () => {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (v: { code: string; reason: string }) => post<void>(`/registrar/documents/${v.code}/revoke`, { reason: v.reason }),
    onSuccess: () => qc.invalidateQueries({ queryKey: ["registrar"] }),
  });
};


// ==========================================
// REPORTS
// ==========================================
export interface ReportTable { key: string; title: string; description: string; columns: string[]; rows: string[][] }
export interface ReportSemester { id: string; name: string; isCurrent: boolean }

export const useReportCatalog = () =>
  useQuery({ queryKey: ["reports", "catalog"], queryFn: () => get<ReportInfoDto[]>("/reports") });

export const useReportSemesters = () =>
  useQuery({ queryKey: ["reports", "semesters"], queryFn: () => get<ReportSemester[]>("/reports/semesters") });

export const useReport = (key: string | undefined, semesterId?: string) =>
  useQuery({
    queryKey: ["reports", "run", key, semesterId],
    queryFn: () => get<ReportTable>(`/reports/${key}`, { semesterId }),
    enabled: !!key,
    retry: false,
  });

/** Downloads a report as CSV through the authenticated client (a plain link cannot send the bearer token). */
export const downloadReportCsv = async (key: string, semesterId?: string): Promise<void> => {
  const res = await apiClient.get<Blob>(`/reports/${key}`, { params: { format: "csv", semesterId }, responseType: "blob" });
  const url = URL.createObjectURL(res.data);
  const a = document.createElement("a");
  a.href = url;
  a.download = `${key}-${new Date().toISOString().slice(0, 10)}.csv`;
  document.body.appendChild(a);
  a.click();
  a.remove();
  URL.revokeObjectURL(url);
};


// ==========================================
// MESSAGING
// ==========================================
export const useUnreadMessages = (enabled = true) =>
  useQuery({ queryKey: ["messages", "unread"], queryFn: () => get<number>("/messages/unread-count"), enabled, refetchInterval: 60_000 });

export const useMessageThreads = () =>
  useQuery({ queryKey: ["messages", "threads"], queryFn: () => get<ThreadSummaryDto[]>("/messages/threads"), refetchInterval: 60_000 });

export const useThread = (id: string | null) =>
  useQuery({ queryKey: ["messages", "thread", id], queryFn: () => get<ThreadDto>(`/messages/threads/${id}`), enabled: !!id });

export const useContacts = (search: string, enabled = true) =>
  useQuery({ queryKey: ["messages", "contacts", search], queryFn: () => get<ContactDto[]>("/messages/contacts", { search }), enabled });

export const useStartThreadMutation = () => {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (v: { recipientUserId: string; subject: string; body: string }) => post<{ id: string }>("/messages/threads", v),
    onSuccess: () => qc.invalidateQueries({ queryKey: ["messages"] }),
  });
};

export const useReplyMutation = (threadId: string) => {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (body: string) => post<void>(`/messages/threads/${threadId}/reply`, { body }),
    onSuccess: () => qc.invalidateQueries({ queryKey: ["messages"] }),
  });
};


// ==========================================
// ONLINE PAYMENTS (simulated Chapa / Telebirr)
// ==========================================
export type OnlineProvider = "Chapa" | "Telebirr";

export const usePaymentOptions = (studentId: string = ME) =>
  useQuery({ queryKey: studentKey("pay-options", studentId), queryFn: () => get<PaymentOptionsDto>(`/student/${studentId}/online-payments/options`) });

export const useOnlinePayments = (studentId: string = ME) =>
  useQuery({ queryKey: studentKey("online-payments", studentId), queryFn: () => get<OnlinePaymentDto[]>(`/student/${studentId}/online-payments`) });

/** Resolves with the checkout URL to send the payer to. */
export const useStartOnlinePaymentMutation = (studentId: string = ME) => {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (v: { provider: OnlineProvider; amount: number; phone?: string }) => post<InitiatedPaymentDto>(`/student/${studentId}/online-payments`, v),
    onSuccess: () => invalidateStudent(qc, studentId),
  });
};

/** Public: the (simulated) gateway page. */
export const useCheckout = (txRef: string) =>
  useQuery({ queryKey: ["checkout", txRef], queryFn: () => get<CheckoutDto>(`/payments/checkout/${encodeURIComponent(txRef)}`), retry: false });

export const useCompleteCheckoutMutation = (txRef: string) => {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (action: "pay" | "decline" | "cancel") => post<OnlinePaymentDto>(`/payments/checkout/${encodeURIComponent(txRef)}/complete`, { action }),
    onSuccess: () => qc.invalidateQueries({ queryKey: ["checkout", txRef] }),
  });
};

// ==========================================
// DISCIPLINE
// ==========================================
export type IncidentCategoryName = "AcademicIntegrity" | "Conduct" | "Safety" | "Harassment" | "Property" | "Other";
export type SanctionName = "None" | "Warning" | "Probation" | "Suspension" | "Expulsion";

export const useMyDiscipline = (studentId: string = ME) =>
  useQuery({ queryKey: studentKey("discipline", studentId), queryFn: () => get<MyIncidentDto[]>(`/student/${studentId}/discipline`) });

export const useDisciplineStudentActions = (studentId: string = ME) => {
  const qc = useQueryClient();
  const onSuccess = () => invalidateStudent(qc, studentId);
  return {
    respond: useMutation({ mutationFn: (v: { incidentId: string; text: string }) => post<void>(`/student/${studentId}/discipline/${v.incidentId}/statement`, { text: v.text }), onSuccess }),
    appeal: useMutation({ mutationFn: (v: { incidentId: string; text: string }) => post<void>(`/student/${studentId}/discipline/${v.incidentId}/appeal`, { text: v.text }), onSuccess }),
  };
};

export const useIncidents = (status?: string, page = 1) =>
  useQuery({ queryKey: ["discipline", "incidents", status, page], queryFn: () => getPage<IncidentDto>("/discipline/incidents", page, status ? { status } : {}), placeholderData: (prev) => prev });

export const useDisciplineStudentSearch = (search: string) =>
  useQuery({ queryKey: ["discipline", "students", search], queryFn: () => get<DisciplineStudentDto[]>("/discipline/students", { search }), enabled: search.trim().length >= 2 });

export const useDisciplineStaffActions = () => {
  const qc = useQueryClient();
  const onSuccess = () => qc.invalidateQueries({ queryKey: ["discipline"] });
  return {
    report: useMutation({ mutationFn: (v: { studentId: string; occurredOn: string; category: IncidentCategoryName; description: string }) => post<{ id: string }>("/discipline/incidents", v), onSuccess }),
    decide: useMutation({ mutationFn: (v: { id: string; dismiss: boolean; sanction: SanctionName; notes?: string; start?: string; end?: string }) => { const { id, ...b } = v; return post<void>(`/discipline/incidents/${id}/decision`, b); }, onSuccess }),
    decideAppeal: useMutation({ mutationFn: (v: { id: string; uphold: boolean; notes?: string }) => { const { id, ...b } = v; return post<void>(`/discipline/incidents/${id}/appeal-decision`, b); }, onSuccess }),
  };
};
