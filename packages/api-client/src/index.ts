import axios, { AxiosError, InternalAxiosRequestConfig } from "axios";
import { useQuery, useMutation, useQueryClient } from "@tanstack/react-query";

// ==========================================
// 1. DATA TRANSFER OBJECTS: generated from the backend OpenAPI document (pnpm generate:api).
//    Never hand-write DTOs here: a drifting hand-written type is how the UI once "worked" against fiction.
// ==========================================
export * from "./generated/types";
import type {
  SchoolYearDto,
  SetUpSchoolYearCommand,
  GradeLevelDto,
  GradeSubjectDto,
  ClassGroupSummaryDto,
  ClassGroupDetailDto,
  CreateClassGroupCommand,
  UnplacedPupilDto,
  PlacementResultDto,
  TeacherLookupDto,
  HomeroomClassDto,
  DailyRegisterDto,
  DailyMarkDto,
  PupilClassStatusDto,
  ScheduleDays,
  MarksheetDto,
  AssessmentComponentDto,
  AssessmentInput,
  MarkChangeInput,
  DescriptiveResult,
  ClassResultsDto,
  ConductGrade,
  PendingResultSheetDto,
  ReportCardListDto,
  ReportCardDto,
  PromotionListDto,
  PromotionDecisionInput,
  PromotionDecision,
  PromotionOutcomeDto,
  ResultSemesterDto,
} from "./generated/types";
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
  InstitutionProfileDto,
  InstitutionSettingsDto,
  InstitutionFeature,
  InstitutionMode,
  UpdateInstitutionSettingsCommand,
  MonthlyFeesDto,
  MonthBillDto,
  MonthlyBillingResultDto,
  LateFeesResultDto,
  SetMonthlyFeeCommand,
  ClassAccountsDto,
  AddGuardianResultDto,
  SignInSlipDto,
} from "./generated/types";

export type ApiUserDto = UserProfileDto;
/**
 * Login/refresh response body. `accessToken` is absent while a TOTP code is still required (`requiresMfa`), and when the
 * password was the one-time password from a school sign-in slip (`requiresPasswordChange`): then the person chooses their
 * own password first (useFirstSignInMutation) and signs in with it.
 */
export interface AuthResponseDto {
  accessToken: string;
  expiresInMinutes: number;
  user: UserProfileDto;
  requiresMfa?: boolean;
  requiresPasswordChange?: boolean;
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

/**
 * One refresh per browser at a time. Shares the in-flight promise with @sms/auth through the same window key, and
 * takes a cross-tab Web Lock, because the API treats a refresh token presented twice as stolen.
 */
const refreshOnce = (): Promise<AuthResponseDto> => {
  const w = window as unknown as { __SMS_REFRESH__?: Promise<AuthResponseDto> };
  if (w.__SMS_REFRESH__) return w.__SMS_REFRESH__;
  const run = async (): Promise<AuthResponseDto> => {
    const res = await fetch(`${API_BASE_URL}/auth/refresh-token`, {
      method: "POST",
      credentials: "include",
      headers: { "Content-Type": "application/json" },
      signal: AbortSignal.timeout(10000),
    });
    if (!res.ok) throw new Error(`Session refresh failed (${res.status}).`);
    return (await res.json()) as AuthResponseDto;
  };
  // `await` flattens the lock's result (the DOM typings declare it as a nested promise).
  const exclusive = async (): Promise<AuthResponseDto> =>
    navigator.locks ? await navigator.locks.request("sms-refresh-token", run) : run();
  const promise = exclusive().finally(() => {
    w.__SMS_REFRESH__ = undefined;
  });
  w.__SMS_REFRESH__ = promise;
  return promise;
};

const generateIdempotencyKey = (): string =>
  typeof crypto !== "undefined" && "randomUUID" in crypto
    ? `IDEM-${crypto.randomUUID()}`
    : `IDEM-${Date.now()}-${Math.random().toString(36).substring(2, 10)}`;

/**
 * The same action submitted again within a moment (double click, impatient re-submit) reuses its key, so the API
 * runs it once and replays the first result. The window is short on purpose: register -> drop -> register is three
 * real actions. Exam answers always get a fresh key, since saving A, then B, then A again must store A.
 */
const IDEMPOTENCY_WINDOW_MS = 3_000;
const recentActionKeys = new Map<string, { key: string; expiresAt: number }>();
const keyForAction = (method: string, url: string, data: unknown): string => {
  const now = Date.now();
  for (const [k, v] of recentActionKeys) if (v.expiresAt <= now) recentActionKeys.delete(k);
  const body = typeof data === "string" ? data : data instanceof FormData ? `form:${now}` : JSON.stringify(data ?? null);
  const fingerprint = `${method} ${url} ${body}`;
  const hit = recentActionKeys.get(fingerprint);
  if (hit) return hit.key;
  const key = generateIdempotencyKey();
  recentActionKeys.set(fingerprint, { key, expiresAt: now + IDEMPOTENCY_WINDOW_MS });
  return key;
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
        config.headers["X-Idempotency-Key"] = url.includes("/exams/answer")
          ? generateIdempotencyKey()
          : keyForAction(method, url, config.data);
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
        const data = await refreshOnce();
        if (!data.accessToken) throw new Error("Session refresh returned no access token.");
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
    // `email` is whatever the person typed: an email, a pupil's student ID or a guardian's phone number.
    mutationFn: async (payload: { email: string; password: string; mfaCode?: string }) => {
      const data = await post<AuthResponseDto>("/auth/login", { login: payload.email, password: payload.password, mfaCode: payload.mfaCode });
      if (data.accessToken) setAccessToken(data.accessToken);
      return data;
    },
  });

/** First sign-in with a school sign-in slip: replaces the one-time password with the person's own. Signs nobody in. */
export const useFirstSignInMutation = () =>
  useMutation({
    mutationFn: (p: { login: string; oneTimePassword: string; newPassword: string }) => post<{ message: string }>("/auth/first-sign-in", p),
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

/** `enabled: false` where the school has no course registration (K-12), so the portal does not call a refused endpoint. */
export const useAvailableSections = (studentId: string = ME, semesterId?: string, enabled = true) =>
  useQuery({
    queryKey: studentKey("available-sections", studentId, semesterId),
    queryFn: () => get<CourseRegistrationPreviewDto[]>(`/student/${studentId}/available-sections`, { semesterId }),
    enabled,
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
  useMutation({ mutationFn: (p: { thresholdAmount: number; currency?: string }) => post<number>("/finance/holds/evaluate", { currency: "ETB", ...p }) });

// --- K-12 monthly fees (the server refuses these in a university) ---
/** A school year's fee per grade and its months; with no year given, the current one. */
export const useMonthlyFees = (academicCalendarYearId?: string, enabled = true) =>
  useQuery({
    queryKey: ["finance", "monthly-fees", academicCalendarYearId],
    queryFn: () => get<MonthlyFeesDto>("/finance/monthly-fees", { academicCalendarYearId }),
    enabled,
  });

/** The bills of one month (month as "YYYY-MM-01"). */
export const useMonthBills = (academicCalendarYearId: string | undefined, month: string | undefined) =>
  useQuery({
    queryKey: ["finance", "monthly-bills", academicCalendarYearId, month],
    queryFn: () => get<MonthBillDto[]>("/finance/monthly-bills", { academicCalendarYearId, month }),
    enabled: !!academicCalendarYearId && !!month,
  });

export const useMonthlyFeeActions = () => {
  const qc = useQueryClient();
  const onSuccess = () => qc.invalidateQueries({ queryKey: ["finance"] });
  return {
    setFee: useMutation({ mutationFn: (v: SetMonthlyFeeCommand) => post<string>("/finance/monthly-fees", v), onSuccess }),
    generate: useMutation({
      mutationFn: (v: { academicCalendarYearId: string; month: string; dueDate?: string | null }) =>
        post<MonthlyBillingResultDto>("/finance/monthly-bills/generate", v),
      onSuccess,
    }),
    lateFees: useMutation({ mutationFn: () => post<LateFeesResultDto>("/finance/monthly-bills/late-fees", {}), onSuccess }),
    /** A discount or waiver on one bill, for example a sibling discount. */
    waive: useMutation({
      mutationFn: (v: { studentId: string; semesterId: string; invoiceId: string; amount: number; reason: string }) =>
        post<string>("/finance/waivers/apply", { ...v, currency: "ETB", directorUserId: "00000000-0000-0000-0000-000000000000" }),
      onSuccess,
    }),
  };
};

// --- School office sign-in tools (K-12): guardians and sign-in slips ---
export const useClassAccounts = (classGroupId?: string) =>
  useQuery({
    queryKey: ["school-accounts", classGroupId],
    queryFn: () => get<ClassAccountsDto>(`/school-accounts/classes/${classGroupId}`),
    enabled: !!classGroupId,
  });

export const useSchoolAccountActions = () => {
  const qc = useQueryClient();
  const onSuccess = () => qc.invalidateQueries({ queryKey: ["school-accounts"] });
  return {
    addGuardian: useMutation({
      mutationFn: ({ studentId, ...body }: { studentId: string; firstName: string; lastName: string; relationship: string; phone?: string | null; email?: string | null }) =>
        post<AddGuardianResultDto>(`/school-accounts/pupils/${studentId}/guardians`, body),
      onSuccess,
    }),
    removeGuardian: useMutation({
      mutationFn: async (p: { studentId: string; linkId: string }) => {
        await apiClient.delete(`/school-accounts/pupils/${p.studentId}/guardians/${p.linkId}`);
      },
      onSuccess,
    }),
    /** New one-time passwords: a first slip or a forgotten-password reset. The reply is the only place the password appears. */
    issueSlips: useMutation({ mutationFn: (userIds: string[]) => post<SignInSlipDto[]>("/school-accounts/slips", { userIds }), onSuccess }),
  };
};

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
/** `enabled: false` in a K-12 school, which has no degree audit. */
export const useChildDegreeAudit = (id: string | undefined, enabled = true) =>
  useQuery({ queryKey: childKey("degree-audit", id), queryFn: () => get<DegreeAuditDto>(`/guardian/children/${id}/degree-audit`), enabled: !!id && enabled });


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

// --- School type: university or K-12 (one per install) ---

/** Public: read before sign-in, so the portals can pick labels and hide what this school does not use. */
export const useInstitutionProfile = () =>
  useQuery({
    queryKey: ["institution", "profile"],
    queryFn: () => get<InstitutionProfileDto>("/institution"),
    staleTime: 5 * 60_000,
  });

export const useInstitutionSettings = () =>
  useQuery({ queryKey: ["institution", "settings"], queryFn: () => get<InstitutionSettingsDto>("/institution/settings") });

export const useUpdateInstitutionSettingsMutation = () => {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (p: UpdateInstitutionSettingsCommand) => put<InstitutionSettingsDto>("/institution/settings", p),
    onSuccess: () => qc.invalidateQueries({ queryKey: ["institution"] }),
  });
};

const K12_ROLE_LABELS: Record<string, string> = {
  Dean: "Principal",
  AcademicVP: "Director",
  DepartmentHead: "Vice principal",
  Student: "Pupil",
  Guardian: "Parent / guardian",
};

/** "FinanceOfficer" -> "Finance Officer", "AcademicVP" -> "Academic VP". */
const splitWords = (name: string) => name.replace(/([a-z])([A-Z])/g, "$1 $2");

/** How a role is shown on screen. Role names in the code and API never change; only the label does. */
export const roleLabel = (role: string, mode: InstitutionMode = "University") =>
  (mode === "K12" && K12_ROLE_LABELS[role]) || splitWords(role);

/** Grade order as the school says it: -2 = "KG 1", 0 = "KG 3", 7 = "Grade 7". */
export const gradeName = (order: number) => (order <= 0 ? `KG ${order + 3}` : `Grade ${order}`);

/** What a university does not have; used until the school's own profile has loaded. */
const UNIVERSITY_DISABLED: InstitutionFeature[] = ["Classes", "ReportCards", "MonthlyBilling", "SchoolSignIn"];

export interface Institution {
  mode: InstitutionMode;
  isK12: boolean;
  /** True until the profile has loaded; features stay hidden meanwhile, so a page the school lacks never flashes up. */
  isLoading: boolean;
  schoolName: string;
  profile?: InstitutionProfileDto;
  has: (feature: InstitutionFeature) => boolean;
  roleLabel: (role: string) => string;
  /** Words that differ between a university and a school. */
  words: { student: string; students: string; program: string; brand: string };
}

/**
 * The school type and helpers the portals use to adapt. If the profile cannot be loaded (API down), the portal behaves
 * as it always has (university); the server still refuses anything the school does not have.
 */
export const useInstitution = (): Institution => {
  const q = useInstitutionProfile();
  const profile = q.data;
  const mode: InstitutionMode = profile?.mode ?? "University";
  const isK12 = mode === "K12";
  // Without a profile (API down), behave as a university: K-12-only pages stay hidden.
  const disabled = new Set<InstitutionFeature>(profile?.disabledFeatures ?? UNIVERSITY_DISABLED);
  return {
    mode,
    isK12,
    isLoading: q.isLoading,
    schoolName: profile?.schoolName ?? "",
    profile,
    has: (feature) => !q.isLoading && !disabled.has(feature),
    roleLabel: (role) => roleLabel(role, mode),
    words: isK12
      ? { student: "Pupil", students: "Pupils", program: "Grade", brand: "School SMS" }
      : { student: "Student", students: "Students", program: "Program", brand: "University SMS" },
  };
};

// --- K-12 classes: school years, grade subjects, classes, placement and the daily register ---

const del = async <T,>(url: string): Promise<T> => (await apiClient.delete<T>(url)).data;

/** School days as the API sends them: "Monday, Wednesday" (or "None"). */
export const SCHOOL_DAYS = ["Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday"] as const;
export type SchoolDay = (typeof SCHOOL_DAYS)[number];
export const parseScheduleDays = (value: ScheduleDays | string | undefined): SchoolDay[] =>
  String(value ?? "None").split(",").map((d) => d.trim()).filter((d): d is SchoolDay => (SCHOOL_DAYS as readonly string[]).includes(d));
export const toScheduleDays = (days: SchoolDay[]): ScheduleDays =>
  (days.length === 0 ? "None" : SCHOOL_DAYS.filter((d) => days.includes(d)).join(", ")) as ScheduleDays;
/** "Mon, Wed 08:00–08:40", or "Not timetabled". */
export const scheduleText = (days: ScheduleDays | string | undefined, start?: string, end?: string) => {
  const list = parseScheduleDays(days);
  return list.length === 0 ? "Not timetabled" : `${list.map((d) => d.slice(0, 3)).join(", ")} ${start?.slice(0, 5) ?? ""}–${end?.slice(0, 5) ?? ""}`;
};

export const useSchoolYears = (enabled = true) =>
  useQuery({ queryKey: ["classes", "years"], queryFn: () => get<SchoolYearDto[]>("/classes/years"), enabled });
export const useGradeLevels = (enabled = true) =>
  useQuery({ queryKey: ["classes", "grades"], queryFn: () => get<GradeLevelDto[]>("/classes/grades"), enabled });
export const useClassGroups = (yearId?: string, enabled = true) =>
  useQuery({ queryKey: ["classes", "list", yearId ?? "current"], queryFn: () => get<ClassGroupSummaryDto[]>("/classes", yearId ? { yearId } : undefined), enabled });
export const useClassGroup = (id: string | undefined) =>
  useQuery({ queryKey: ["classes", "detail", id], queryFn: () => get<ClassGroupDetailDto>(`/classes/${id}`), enabled: !!id });
export const useUnplacedPupils = (classId: string | undefined) =>
  useQuery({ queryKey: ["classes", "unplaced", classId], queryFn: () => get<UnplacedPupilDto[]>(`/classes/${classId}/unplaced-pupils`), enabled: !!classId });
export const useClassTeachers = (enabled = true) =>
  useQuery({ queryKey: ["classes", "teachers"], queryFn: () => get<TeacherLookupDto[]>("/classes/teachers"), enabled });

/** Every change to classes refreshes all class views (lists, details, grades and teacher lookups are small). */
export const useClassActions = () => {
  const qc = useQueryClient();
  const onSuccess = () => qc.invalidateQueries({ queryKey: ["classes"] });
  return {
    setUpYear: useMutation({ mutationFn: (v: SetUpSchoolYearCommand) => post<string>("/classes/years", v), onSuccess }),
    makeCurrent: useMutation({ mutationFn: (semesterId: string) => post<void>(`/classes/semesters/${semesterId}/make-current`), onSuccess }),
    setUpGrades: useMutation({ mutationFn: (v: { lowestGrade: number; highestGrade: number }) => post<number>("/classes/grades", v), onSuccess }),
    addSubject: useMutation({
      mutationFn: (v: { programId: string; code: string; title: string; periodsPerWeek: number }) => {
        const { programId, ...b } = v;
        return post<GradeSubjectDto>(`/classes/grades/${programId}/subjects`, b);
      },
      onSuccess,
    }),
    updateSubject: useMutation({
      mutationFn: (v: { id: string; title: string; periodsPerWeek: number }) => put<void>(`/classes/subjects/${v.id}`, { title: v.title, periodsPerWeek: v.periodsPerWeek }),
      onSuccess,
    }),
    removeSubject: useMutation({ mutationFn: (id: string) => del<void>(`/classes/subjects/${id}`), onSuccess }),
    createClass: useMutation({ mutationFn: (v: CreateClassGroupCommand) => post<string>("/classes", v), onSuccess }),
    updateClass: useMutation({
      mutationFn: (v: { id: string; roomNumber: string; capacity: number; homeroomTeacherUserId?: string | null }) => {
        const { id, ...b } = v;
        return put<void>(`/classes/${id}`, b);
      },
      onSuccess,
    }),
    deleteClass: useMutation({ mutationFn: (id: string) => del<void>(`/classes/${id}`), onSuccess }),
    updateSubjectClass: useMutation({
      mutationFn: (v: { classId: string; courseId: string; teacherUserId?: string | null; scheduleDays: ScheduleDays; startTime: string; endTime: string }) => {
        const { classId, courseId, ...b } = v;
        return put<void>(`/classes/${classId}/subjects/${courseId}`, b);
      },
      onSuccess,
    }),
    placePupils: useMutation({
      mutationFn: (v: { classId: string; studentIds: string[] }) => post<PlacementResultDto>(`/classes/${v.classId}/pupils`, { studentIds: v.studentIds }),
      onSuccess,
    }),
    removePupil: useMutation({
      mutationFn: (v: { classId: string; studentId: string; reason: string }) =>
        post<void>(`/classes/${v.classId}/pupils/${v.studentId}/remove`, { reason: v.reason }),
      onSuccess,
    }),
  };
};

export const useHomeroomClasses = (enabled = true) =>
  useQuery({ queryKey: ["classes", "homeroom"], queryFn: () => get<HomeroomClassDto[]>("/classes/homeroom"), enabled });
export const useDailyRegister = (classId: string | undefined, date: string) =>
  useQuery({ queryKey: ["classes", "register", classId, date], queryFn: () => get<DailyRegisterDto>(`/classes/${classId}/register`, { date }), enabled: !!classId && !!date });
export const useSaveDailyRegisterMutation = () => {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (v: { classId: string; date: string; marks: DailyMarkDto[] }) =>
      (async () => (await apiClient.put<number>(`/classes/${v.classId}/register`, { marks: v.marks }, { params: { date: v.date } })).data)(),
    onSuccess: () => qc.invalidateQueries({ queryKey: ["classes"] }),
  });
};

/** K-12: the pupil's class and daily-register totals (`enabled: false` in a university). */
export const usePupilClass = (studentId: string = ME, enabled = true) =>
  useQuery({ queryKey: ["student", studentId, "class"], queryFn: () => get<PupilClassStatusDto>(`/student/${studentId}/class`), enabled });
export const useChildClass = (id: string | undefined, enabled = true) =>
  useQuery({ queryKey: childKey("class", id), queryFn: () => get<PupilClassStatusDto>(`/guardian/children/${id}/class`), enabled: !!id && enabled });

// --- K-12 marks, semester results, report cards and promotion ---

export const DESCRIPTIVE_RESULTS: { value: DescriptiveResult; label: string }[] = [
  { value: "Excellent", label: "Excellent" },
  { value: "VeryGood", label: "Very good" },
  { value: "Good", label: "Good" },
  { value: "NeedsImprovement", label: "Needs improvement" },
];
export const descriptorLabel = (d?: DescriptiveResult | null) => DESCRIPTIVE_RESULTS.find((x) => x.value === d)?.label ?? "—";
export const CONDUCT_GRADES: { value: ConductGrade; label: string }[] = [
  { value: "A", label: "A — Excellent" },
  { value: "B", label: "B — Very good" },
  { value: "C", label: "C — Good" },
  { value: "D", label: "D — Needs improvement" },
];
export const PROMOTION_DECISIONS: { value: PromotionDecision; label: string }[] = [
  { value: "Promoted", label: "Promoted" },
  { value: "PromotedOnCondition", label: "Promoted on condition" },
  { value: "Repeats", label: "Repeats the grade" },
  { value: "Completed", label: "Completed school" },
];
export const promotionLabel = (d?: PromotionDecision | null) => PROMOTION_DECISIONS.find((x) => x.value === d)?.label ?? "—";

// The generated types drop the null from optional enum values (a description or conduct can be cleared), so these inputs are spelled out.
export type DescriptorEntry = { gradeRecordId: string; descriptor: DescriptiveResult | null };
export type ConductEntry = { studentId: string; conduct: ConductGrade | null; comment?: string | null };
export type MarkEntry = { gradeRecordId: string; componentId: string; score: number | null };

export const useMarksheet = (sectionId: string | undefined) =>
  useQuery({ queryKey: ["results", "marks", sectionId], queryFn: () => get<MarksheetDto>(`/results/sections/${sectionId}/marks`), enabled: !!sectionId });

/** Mark entry, submission and mark changes refresh every results view. */
export const useMarkActions = () => {
  const qc = useQueryClient();
  const onSuccess = () => qc.invalidateQueries({ queryKey: ["results"] });
  return {
    setAssessments: useMutation({
      mutationFn: (v: { sectionId: string; components: AssessmentInput[] }) =>
        put<AssessmentComponentDto[]>(`/results/sections/${v.sectionId}/assessments`, { components: v.components }),
      onSuccess,
    }),
    saveMarks: useMutation({
      mutationFn: (v: { sectionId: string; marks?: MarkEntry[]; descriptors?: DescriptorEntry[] }) =>
        put<number>(`/results/sections/${v.sectionId}/marks`, { marks: v.marks ?? null, descriptors: v.descriptors ?? null }),
      onSuccess,
    }),
    submit: useMutation({ mutationFn: (sectionId: string) => post<number>(`/results/sections/${sectionId}/submit`), onSuccess }),
    requestChange: useMutation({
      mutationFn: (v: { gradeRecordId: string; marks?: MarkChangeInput[]; descriptor?: DescriptiveResult; justification: string }) =>
        post<string>(`/results/marks/${v.gradeRecordId}/request-change`, { marks: v.marks ?? null, descriptor: v.descriptor ?? null, justification: v.justification }),
      onSuccess,
    }),
  };
};

export const useResultSemesters = (classId: string | undefined) =>
  useQuery({ queryKey: ["results", "semesters", classId], queryFn: () => get<ResultSemesterDto[]>(`/results/classes/${classId}/semesters`), enabled: !!classId });
export const useClassResults = (classId: string | undefined, semesterId: string | undefined) =>
  useQuery({
    queryKey: ["results", "class", classId, semesterId],
    queryFn: () => get<ClassResultsDto>(`/results/classes/${classId}/semesters/${semesterId}`),
    enabled: !!classId && !!semesterId,
  });
export const usePendingResultSheets = (enabled = true) =>
  useQuery({ queryKey: ["results", "pending"], queryFn: () => get<PendingResultSheetDto[]>("/results/pending"), enabled });
export const usePromotionList = (classId: string | undefined) =>
  useQuery({ queryKey: ["results", "promotion", classId], queryFn: () => get<PromotionListDto>(`/results/classes/${classId}/promotion`), enabled: !!classId });

/** The homeroom teacher's and the principal's steps; promotion also changes pupils' grades, so class views refresh too. */
export const useResultActions = () => {
  const qc = useQueryClient();
  const onSuccess = () => {
    qc.invalidateQueries({ queryKey: ["results"] });
    qc.invalidateQueries({ queryKey: ["classes"] });
  };
  const base = (v: { classId: string; semesterId: string }) => `/results/classes/${v.classId}/semesters/${v.semesterId}`;
  return {
    saveConduct: useMutation({
      mutationFn: (v: { classId: string; semesterId: string; pupils: ConductEntry[] }) => put<number>(`${base(v)}/conduct`, { pupils: v.pupils }),
      onSuccess,
    }),
    submit: useMutation({ mutationFn: (v: { classId: string; semesterId: string }) => post<boolean>(`${base(v)}/submit`), onSuccess }),
    sendBack: useMutation({ mutationFn: (v: { classId: string; semesterId: string; note: string }) => post<boolean>(`${base(v)}/return`, { note: v.note }), onSuccess }),
    approve: useMutation({ mutationFn: (v: { classId: string; semesterId: string }) => post<number>(`${base(v)}/approve`), onSuccess }),
    savePromotion: useMutation({
      mutationFn: (v: { classId: string; pupils: PromotionDecisionInput[] }) => put<number>(`/results/classes/${v.classId}/promotion`, { pupils: v.pupils }),
      onSuccess,
    }),
    submitPromotion: useMutation({ mutationFn: (classId: string) => post<boolean>(`/results/classes/${classId}/promotion/submit`), onSuccess }),
    sendBackPromotion: useMutation({
      mutationFn: (v: { classId: string; note: string }) => post<boolean>(`/results/classes/${v.classId}/promotion/return`, { note: v.note }),
      onSuccess,
    }),
    approvePromotion: useMutation({ mutationFn: (classId: string) => post<PromotionOutcomeDto>(`/results/classes/${classId}/promotion/approve`), onSuccess }),
  };
};

/** Report cards: the pupil's own (`studentId` "me"), a guardian's child, or any pupil for staff. */
export const useReportCards = (who: { studentId?: string; childId?: string; staffStudentId?: string }, enabled = true) => {
  const url = who.childId ? `/guardian/children/${who.childId}/report-cards`
    : who.staffStudentId ? `/results/students/${who.staffStudentId}/report-cards`
    : `/student/${who.studentId ?? ME}/report-cards`;
  return useQuery({ queryKey: ["results", "report-cards", url], queryFn: () => get<ReportCardListDto>(url), enabled });
};
export const useReportCard = (who: { studentId?: string; childId?: string; staffStudentId?: string }, semesterId: string | undefined) => {
  const base = who.childId ? `/guardian/children/${who.childId}/report-cards`
    : who.staffStudentId ? `/results/students/${who.staffStudentId}/report-cards`
    : `/student/${who.studentId ?? ME}/report-cards`;
  return useQuery({ queryKey: ["results", "report-card", base, semesterId], queryFn: () => get<ReportCardDto>(`${base}/${semesterId}`), enabled: !!semesterId, retry: false });
};
