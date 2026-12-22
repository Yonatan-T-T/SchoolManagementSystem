import { useState, useEffect, useMemo, type ComponentType } from "react";
import { useAuth } from "@sms/auth";
import {
  Button,
  FinancialHoldBanner,
  Modal,
  Input,
  useToast,
  ThemeProvider,
  MobileBottomNav,
  AppShell,
  HelpGuide,
  GlobalSearchDialog,
  NotificationMenu,
  type CommandItem,
  type MobileNavItem,
} from "@sms/ui";
import {
  BookOpen,
  Calendar,
  CreditCard,
  FileCheck,
  Layers,
  Upload,
  Clock,
  Search,
  MessageSquare,
} from "lucide-react";
import {
  useStudentDashboard,
  useAvailableSections,
  useStudentEnrollments,
  useStudentInvoices,
  useStudentPayments,
  useStudentGrades,
  useNotifications,
  useMarkNotificationsReadMutation,
  useRegisterCourseMutation,
  useDropCourseMutation,
  useLogoutMutation,
  useUploadDepositSlipMutation,
  getApiErrorMessage,
  useInstitution,
  usePupilClass,
} from "@sms/api-client";

import {
  toAvailableSection,
  toEnrolledSection,
  toGrades,
  toInvoice,
  toStudentProfile,
} from "./mappers";
import { STUDENT_GUIDE } from "./guides";
import { AuthGate } from "./components/AuthGate";
import { ChangePasswordModal } from "./components/ChangePasswordModal";
import { DashboardPage } from "./pages/DashboardPage";
import { CourseRegistrationPage } from "./pages/CourseRegistrationPage";
import { TuitionBillingPage } from "./pages/TuitionBillingPage";
import { CourseworkPage } from "./pages/CourseworkPage";
import { OnlineExamPage } from "./pages/OnlineExamPage";
import { GradesTranscriptPage } from "./pages/GradesTranscriptPage";
import { DegreeAuditCard } from "./pages/DegreeAuditCard";
import { AdvisorCard } from "./pages/AdvisorCard";
import { TransferCreditCard } from "./pages/TransferCreditCard";
import { FamilyAccessCard } from "./pages/FamilyAccessCard";
import { MessagesPage } from "./pages/MessagesPage";
import { DisciplineCard } from "./pages/DisciplineCard";
import { OnlinePaymentCard } from "./pages/OnlinePaymentCard";
import { CheckoutPage } from "./pages/CheckoutPage";
import { EvaluationsCard } from "./pages/EvaluationsCard";
import { EnrollmentLetterCard } from "./pages/EnrollmentLetterCard";
import { VerifyPage } from "./pages/VerifyPage";
import { GuardianPortal } from "./pages/GuardianPortal";
import { PupilClassCard } from "./components/PupilClassCard";
import { ReportCardsCard } from "./components/ReportCardsCard";

type TabId = "dashboard" | "registration" | "billing" | "lms" | "exams" | "grades" | "messages";

interface TabItem {
  id: TabId;
  label: string;
  icon: ComponentType<{ className?: string }>;
  badge?: string;
}

const TABS: TabItem[] = [
  { id: "dashboard", label: "Dashboard", icon: BookOpen },
  { id: "registration", label: "Registration", icon: Calendar },
  { id: "billing", label: "Tuition & fees", icon: CreditCard },
  { id: "lms", label: "Coursework", icon: Layers },
  { id: "exams", label: "Online exams", icon: Clock },
  { id: "grades", label: "Grades & records", icon: FileCheck },
  { id: "messages", label: "Messages", icon: MessageSquare },
];

const MOBILE_NAV_ITEMS: MobileNavItem[] = [
  { id: "dashboard", label: "Dashboard", icon: BookOpen },
  { id: "registration", label: "Register", icon: Calendar },
  { id: "billing", label: "Billing", icon: CreditCard },
  { id: "lms", label: "Coursework", icon: Layers },
  { id: "exams", label: "Exams", icon: Clock },
];

export function StudentPortalApp() {
  const { user, logout } = useAuth();
  const { toast } = useToast();
  const [activeTab, setActiveTab] = useState<TabId>("dashboard");
  const [isSearchOpen, setIsSearchOpen] = useState(false);
  const [pwOpen, setPwOpen] = useState(false);
  const [helpOpen, setHelpOpen] = useState(false);
  const [selectedForRegistration, setSelectedForRegistration] = useState<string[]>([]);

  const [isDepositModalOpen, setIsDepositModalOpen] = useState(false);
  const [depositAmount, setDepositAmount] = useState("");
  const [bankRef, setBankRef] = useState("");
  const [depositFile, setDepositFile] = useState<File | null>(null);

  // University or K-12: a K-12 school has no self-registration, GPA, degree audit, advising or course evaluations.
  const institution = useInstitution();
  const isK12 = institution.isK12;
  const canRegister = institution.has("CourseRegistration");
  const pupilClass = usePupilClass(undefined, institution.has("Classes"));
  const tabs = useMemo(
    () => TABS.filter((t) => t.id !== "registration" || canRegister).map((t) => (t.id === "billing" && isK12 ? { ...t, label: "School fees" } : t)),
    [canRegister, isK12]
  );
  const mobileNavItems = useMemo(() => MOBILE_NAV_ITEMS.filter((t) => t.id !== "registration" || canRegister), [canRegister]);

  // Everything below comes from the API; nothing is seeded locally.
  const dashboardQ = useStudentDashboard();
  const sectionsQ = useAvailableSections(undefined, undefined, canRegister);
  const enrollmentsQ = useStudentEnrollments();
  const invoicesQ = useStudentInvoices();
  const paymentsQ = useStudentPayments();
  const gradesQ = useStudentGrades();

  const registerMutation = useRegisterCourseMutation();
  const dropMutation = useDropCourseMutation();
  const logoutMutation = useLogoutMutation();
  const uploadSlipMutation = useUploadDepositSlipMutation();

  const student = useMemo(() => toStudentProfile(dashboardQ.data, user), [dashboardQ.data, user]);
  const availableSections = useMemo(() => (sectionsQ.data ?? []).map(toAvailableSection), [sectionsQ.data]);
  const enrolledSections = useMemo(() => (enrollmentsQ.data ?? []).map(toEnrolledSection).filter((s) => s.status === "Enrolled"), [enrollmentsQ.data]);
  const invoices = useMemo(() => (invoicesQ.data ?? []).map(toInvoice), [invoicesQ.data]);
  const payments = paymentsQ.data ?? [];
  // Server-side notifications (payment decisions, holds...) plus course announcements from the dashboard.
  const notificationsQ = useNotifications();
  const markRead = useMarkNotificationsReadMutation();
  const notifications = useMemo(
    () => [
      ...(notificationsQ.data?.items ?? []).map((n) => ({
        id: n.id,
        title: n.title,
        message: n.message,
        timestamp: new Date(n.createdAtUtc).toLocaleString(),
        read: n.isRead,
      })),
      ...(dashboardQ.data?.announcements ?? []).map((a) => ({
        id: a.id,
        title: `${a.courseCode}: ${a.title}`,
        message: a.content,
        timestamp: new Date(a.publishedAtUtc).toLocaleDateString(),
        read: true,
      })),
    ],
    [notificationsQ.data, dashboardQ.data]
  );
  const grades = useMemo(() => toGrades(gradesQ.data), [gradesQ.data]);

  // Global search shortcut listener
  useEffect(() => {
    const handleKeyDown = (e: KeyboardEvent) => {
      if ((e.metaKey || e.ctrlKey) && e.key === "k") {
        e.preventDefault();
        setIsSearchOpen((prev) => !prev);
      }
    };
    window.addEventListener("keydown", handleKeyDown);
    return () => window.removeEventListener("keydown", handleKeyDown);
  }, []);

  const handleToggleSectionSelection = (sectionId: string, selected: boolean) => {
    setSelectedForRegistration((prev) => (selected ? [...prev, sectionId] : prev.filter((id) => id !== sectionId)));
  };

  // The server enforces holds, windows, prerequisites, credit caps and seats; the UI only reports its verdict.
  const handleRegisterCourses = async () => {
    if (selectedForRegistration.length === 0) {
      toast.warning("Select at least one course section to register.");
      return;
    }
    try {
      const res = await registerMutation.mutateAsync(selectedForRegistration);
      setSelectedForRegistration([]);
      toast.success(res.message);
    } catch (err) {
      toast.error(`Registration failed: ${getApiErrorMessage(err)}`);
    }
  };

  const handleDropCourse = async (enrollmentId: string) => {
    try {
      const res = await dropMutation.mutateAsync({ enrollmentId });
      toast.info(res.message);
    } catch (err) {
      toast.error(`Drop failed: ${getApiErrorMessage(err)}`);
    }
  };

  const handleDepositSlipSubmit = async () => {
    const amount = Number(depositAmount);
    if (!depositFile) return toast.error("Attach the scanned deposit slip first.");
    if (!Number.isFinite(amount) || amount <= 0) return toast.error("Enter the amount you paid.");
    if (!bankRef.trim()) return toast.error("Enter the bank reference number.");

    try {
      await uploadSlipMutation.mutateAsync({
        file: depositFile,
        amount,
        bankReferenceNumber: bankRef.trim(),
      });
      toast.success("Deposit slip submitted. A cashier will verify it; your balance updates after verification.");
      setIsDepositModalOpen(false);
      setDepositFile(null);
      setDepositAmount("");
      setBankRef("");
    } catch (err) {
      toast.error(`Upload failed: ${getApiErrorMessage(err)}`);
    }
  };

  // Global search commands
  const searchCommands: CommandItem[] = [
    {
      id: "cmd-dash",
      title: "Go to Bento Dashboard",
      category: "Navigation",
      onSelect: () => setActiveTab("dashboard"),
    },
    {
      id: "cmd-reg",
      title: "Registration",
      category: "Academics",
      onSelect: () => setActiveTab("registration"),
    },
    {
      id: "cmd-bill",
      title: "Tuition Invoices & Payment",
      category: "Finance",
      onSelect: () => setActiveTab("billing"),
    },
    {
      id: "cmd-lms",
      title: "Coursework & Lecture Materials",
      category: "LMS",
      onSelect: () => setActiveTab("lms"),
    },
    {
      id: "cmd-exam",
      title: "Online Exam Runner",
      category: "Examinations",
      onSelect: () => setActiveTab("exams"),
    },
    {
      id: "cmd-grades",
      title: "Grades & Official Sealed Transcript",
      category: "Registrar",
      onSelect: () => setActiveTab("grades"),
    },
  ];

  const signOut = async () => {
    try {
      await logoutMutation.mutateAsync();
    } finally {
      await logout();
    }
  };

  return (
    <AppShell
      brand={`${institution.words.student} Portal`}
      brandSub={institution.schoolName || student.studentIdNumber}
      items={tabs}
      activeId={activeTab}
      onSelect={(id) => setActiveTab(id as TabId)}
      user={{ name: student.fullName, detail: student.studentIdNumber }}
      onHelp={() => setHelpOpen(true)}
      onChangePassword={() => setPwOpen(true)}
      onSignOut={signOut}
      reserveBottomBar
      welcomeKey={`student-${user?.userId ?? ""}`}
      welcomeText={isK12
        ? "First time here? The guide shows how to see your subjects, submit work, take exams and check fees."
        : "First time here? The guide shows how to register for courses, pay fees, submit work and take exams."}
      headerActions={
        <>
          <button
            onClick={() => setIsSearchOpen(true)}
            className="hidden sm:inline-flex items-center gap-2 rounded-lg border border-slate-200 dark:border-slate-800 bg-white dark:bg-slate-900 px-3 py-1.5 text-sm text-slate-500 shadow-sm hover:border-slate-300 dark:hover:border-slate-700 transition cursor-pointer min-h-[36px]"
            aria-label="Search modules and commands"
          >
            <Search className="h-3.5 w-3.5 text-slate-500 dark:text-slate-400" />
            <span>Search</span>
            <kbd className="rounded bg-slate-100 dark:bg-slate-800 px-1.5 py-0.5 text-[10px] text-slate-500 border border-slate-200 dark:border-slate-700">Ctrl K</kbd>
          </button>
          <NotificationMenu notifications={notifications} onMarkAllRead={() => markRead.mutate(undefined)} />
        </>
      }
    >
        {/* Financial Hold Alert Banner (Conditional) */}
        {student.hasActiveFinancialHold && (
          <FinancialHoldBanner
            outstandingAmount={student.outstandingBalance}
            reason={student.financialHoldReason ?? (isK12
              ? "There is an outstanding balance on your account. Please settle it with the school office."
              : "An outstanding balance is blocking registration, Add/Drop and official transcripts.")}
            onPayNow={() => setActiveTab("billing")}
          />
        )}

        {/* Page Renderers */}
        {activeTab === "dashboard" && institution.has("Classes") && (
          <div className="mb-6"><PupilClassCard status={pupilClass.data} loading={pupilClass.isLoading} /></div>
        )}
        {activeTab === "dashboard" && (
          <DashboardPage
            student={student}
            enrolledSections={enrolledSections}
            invoices={invoices}
            deadlines={dashboardQ.data?.upcomingDeadlines ?? []}
            announcements={dashboardQ.data?.announcements ?? []}
            onNavigateToRegistration={() => setActiveTab("registration")}
            onNavigateToExams={() => setActiveTab("exams")}
            onNavigateToBilling={() => setActiveTab("billing")}
            onNavigateToCoursework={() => setActiveTab("lms")}
            isK12={isK12}
          />
        )}

        {activeTab === "registration" && canRegister && (
          <CourseRegistrationPage
            student={student}
            enrolledSections={enrolledSections}
            availableSections={availableSections}
            selectedForRegistration={selectedForRegistration}
            onToggleSectionSelection={handleToggleSectionSelection}
            onRegisterCourses={handleRegisterCourses}
            onDropCourse={handleDropCourse}
          />
        )}

        {activeTab === "billing" && (
          <div className="space-y-6">
          <OnlinePaymentCard />
          <TuitionBillingPage
            student={student}
            invoices={invoices}
            payments={payments}
            isK12={isK12}
            onOpenDepositModal={() => setIsDepositModalOpen(true)}
          />
          </div>
        )}

        {activeTab === "lms" && <CourseworkPage enrolledSections={enrolledSections} />}

        {activeTab === "messages" && <MessagesPage />}

        {activeTab === "exams" && <OnlineExamPage studentId={student.id} />}

        {activeTab === "grades" && (
          <div className="space-y-6">
            <DisciplineCard />
            {institution.has("CourseEvaluations") && <EvaluationsCard />}
            {institution.has("Advising") && <AdvisorCard />}
            {institution.has("DegreeAudit") && <DegreeAuditCard />}
            {institution.has("TransferCredit") && <TransferCreditCard />}
            <EnrollmentLetterCard />
            <FamilyAccessCard />
            {institution.has("ReportCards") && <ReportCardsCard />}
            <GradesTranscriptPage student={student} grades={grades} isK12={isK12} />
          </div>
        )}
      {/* Fixed Mobile Bottom Navigation Bar (< lg screens) */}
      <MobileBottomNav
        items={mobileNavItems}
        activeId={activeTab}
        onChange={(id) => setActiveTab(id as TabId)}
      />

      {/* Global Search Dialog */}
      <GlobalSearchDialog
        isOpen={isSearchOpen}
        onClose={() => setIsSearchOpen(false)}
        commands={searchCommands.filter((c) => c.id !== "cmd-reg" || canRegister)}
      />

      <HelpGuide open={helpOpen} onClose={() => setHelpOpen(false)} groups={STUDENT_GUIDE} activeGroupId={activeTab} />

      <ChangePasswordModal isOpen={pwOpen} onClose={() => setPwOpen(false)} />

      {/* Deposit Slip Modal */}
      <Modal
        isOpen={isDepositModalOpen}
        onClose={() => setIsDepositModalOpen(false)}
        title="Upload Bank Transfer Deposit Slip"
        footer={
          <>
            <Button variant="outline" size="sm" onClick={() => setIsDepositModalOpen(false)}>
              Cancel
            </Button>
            <Button variant="primary" size="sm" disabled={uploadSlipMutation.isPending} onClick={handleDepositSlipSubmit}>
              {uploadSlipMutation.isPending ? "Uploading..." : "Submit Deposit Slip"}
            </Button>
          </>
        }
      >
        <div className="space-y-4">
          <Input
            label="Payment Amount (ETB)"
            inputMode="decimal"
            value={depositAmount}
            onChange={(e) => setDepositAmount(e.target.value)}
          />
          <Input
            label="Bank Reference / Transaction ID"
            value={bankRef}
            onChange={(e) => setBankRef(e.target.value)}
          />
          <div className="space-y-1.5">
            <label className="block text-xs font-semibold text-slate-700 dark:text-slate-300">
              Deposit Slip Document (PDF / JPG)
            </label>
            <label className="block border-2 border-dashed border-slate-300 dark:border-slate-700 rounded-xl p-6 text-center hover:border-primary-500 cursor-pointer transition">
              <Upload className="mx-auto h-8 w-8 text-slate-500 dark:text-slate-400" />
              <span className="mt-2 block text-xs text-slate-600 dark:text-slate-400">
                {depositFile ? depositFile.name : "Click to attach the scanned deposit slip (PDF, JPG or PNG, max 10 MB)"}
              </span>
              <input
                type="file"
                accept=".pdf,.jpg,.jpeg,.png"
                className="sr-only"
                onChange={(e) => setDepositFile(e.target.files?.[0] ?? null)}
              />
            </label>
          </div>
        </div>
      </Modal>
    </AppShell>
  );
}

/** Guardians get the read-only family view; students get the full portal. */
function RoleSwitch() {
  const { user } = useAuth();
  return user?.roles.includes("Student") ? <StudentPortalApp /> : <GuardianPortal />;
}

export default function App() {
  // The QR code on a printed document opens /?verify=CODE: public, no sign-in.
  const verifyCode = new URLSearchParams(window.location.search).get("verify");
  // The simulated gateway page. Public, like the gateway's own hosted page would be.
  const payRef = new URLSearchParams(window.location.search).get("pay");
  if (payRef) return <ThemeProvider defaultTheme="light"><CheckoutPage txRef={payRef} /></ThemeProvider>;
  if (verifyCode) return <ThemeProvider defaultTheme="light"><VerifyPage code={verifyCode} /></ThemeProvider>;

  return (
    <ThemeProvider defaultTheme="light">
      <AuthGate allowedRoles={["Student", "Guardian"]} title="Student Portal">
        <RoleSwitch />
      </AuthGate>
    </ThemeProvider>
  );
}
