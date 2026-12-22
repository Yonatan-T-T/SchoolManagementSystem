import { useEffect, useMemo, useState, type ComponentType } from "react";
import { useAuth, type RoleName } from "@sms/auth";
import { AppShell, HelpGuide, NotificationMenu, ThemeProvider, type GuideGroup } from "@sms/ui";
import { STAFF_GUIDES, ACCOUNT_GUIDE } from "./guides";
import { useLogoutMutation, useNotifications, useMarkNotificationsReadMutation, useInstitution, type InstitutionFeature } from "@sms/api-client";
import { BookOpen, CreditCard, DollarSign, FileCheck, GraduationCap, Users, ShieldCheck, UserCheck, MessageSquare, Settings, School, ClipboardCheck } from "lucide-react";

import { AuthGate } from "./components/AuthGate";
import { MfaEnrollment } from "./components/MfaEnrollment";
import { TeacherWorkspacePage } from "./pages/TeacherWorkspacePage";
import { AdvisingPage } from "./pages/AdvisingPage";
import { DisciplinePage } from "./pages/DisciplinePage";
import { MessagesPage } from "./pages/MessagesPage";
import { EvaluationResultsPage } from "./pages/EvaluationResultsPage";
import { ReportsPage } from "./pages/ReportsPage";
import { RegistrarDeskPage } from "./pages/RegistrarDeskPage";
import { SecretaryDeskPage } from "./pages/SecretaryDeskPage";
import { CashierDeskPage } from "./pages/CashierDeskPage";
import { FinanceDirectorPage } from "./pages/FinanceDirectorPage";
import { DeanApprovalsPage } from "./pages/DeanApprovalsPage";
import { ResultsApprovalPage } from "./pages/SchoolResultsPanels";
import { ChangePasswordModal } from "./components/ChangePasswordModal";
import { AdminUsersPage } from "./pages/AdminUsersPage";
import { SchoolSettingsPage } from "./pages/SchoolSettingsPage";
import { ClassesPage } from "./pages/ClassesPage";

/** Staff roles this portal serves. Students use the student portal. */
const STAFF_ROLES: RoleName[] = [
  "Teacher",
  "Registrar",
  "Secretary",
  "Cashier",
  "FinanceOfficer",
  "FinanceDirector",
  "DepartmentHead",
  "Dean",
  "AcademicVP",
  "SuperAdmin",
];

interface Workspace {
  id: string;
  label: string;
  icon: ComponentType<{ className?: string }>;
  /** Roles that see this workspace. The API enforces the same rules; hiding a tab is only a convenience. */
  roles: RoleName[];
  /** Hidden when the school does not have this feature (for example advising in a K-12 school). */
  feature?: InstitutionFeature;
}

const WORKSPACES: Workspace[] = [
  { id: "teacher", label: "Teaching", icon: BookOpen, roles: ["Teacher", "SuperAdmin"] },
  { id: "advising", label: "Advising", icon: UserCheck, roles: ["Teacher", "DepartmentHead", "Dean", "SuperAdmin"], feature: "Advising" },
  { id: "evaluations", label: "Evaluations", icon: FileCheck, roles: ["Teacher", "DepartmentHead", "Dean", "AcademicVP", "SuperAdmin"], feature: "CourseEvaluations" },
  { id: "discipline", label: "Discipline", icon: ShieldCheck, roles: ["Teacher", "DepartmentHead", "Dean", "AcademicVP", "Registrar", "SuperAdmin"] },
  { id: "reports", label: "Reports", icon: FileCheck, roles: ["Registrar", "DepartmentHead", "Dean", "AcademicVP", "SuperAdmin"] },
  { id: "registrar", label: "Registrar", icon: GraduationCap, roles: ["Registrar", "SuperAdmin"] },
  { id: "classes", label: "Classes", icon: School, roles: ["Registrar", "SuperAdmin"], feature: "Classes" },
  { id: "results", label: "Results", icon: ClipboardCheck, roles: ["Dean", "AcademicVP", "DepartmentHead", "Registrar", "SuperAdmin"], feature: "ReportCards" },
  { id: "secretary", label: "Secretary", icon: FileCheck, roles: ["Secretary", "Registrar", "SuperAdmin"] },
  { id: "cashier", label: "Cashier", icon: CreditCard, roles: ["Cashier", "SuperAdmin"] },
  { id: "finance", label: "Finance", icon: DollarSign, roles: ["FinanceOfficer", "FinanceDirector", "SuperAdmin"] },
  { id: "admin", label: "Users", icon: Users, roles: ["SuperAdmin"] },
  { id: "settings", label: "School settings", icon: Settings, roles: ["SuperAdmin"] },
  { id: "management", label: "Management", icon: UserCheck, roles: ["DepartmentHead", "Dean", "AcademicVP", "SuperAdmin"] },
  { id: "messages", label: "Messages", icon: MessageSquare, roles: ["Teacher", "DepartmentHead", "Dean", "AcademicVP", "Registrar", "Secretary", "Cashier", "FinanceOfficer", "FinanceDirector", "SuperAdmin"] },
];

const NAV_GROUP: Record<string, string> = {
  teacher: "Academics", results: "Academics", advising: "Academics", evaluations: "Academics", discipline: "Academics",
  reports: "Offices", registrar: "Offices", classes: "Offices", secretary: "Offices", cashier: "Offices", finance: "Offices",
  admin: "Administration", settings: "Administration", management: "Administration",
  messages: "Communication",
};

/** Where a user lands first: their own desk, not the first tab in the list. */
const LANDING_ORDER = ["teacher", "registrar", "secretary", "cashier", "finance", "results", "management", "admin"];

function StaffPortalApp() {
  const { user, logout } = useAuth();
  const logoutMutation = useLogoutMutation();
  const notificationsQ = useNotifications();
  const markRead = useMarkNotificationsReadMutation();
  const institution = useInstitution();
  const available = useMemo(
    () => WORKSPACES.filter((w) => user?.roles.some((r) => w.roles.includes(r)) && (!w.feature || institution.has(w.feature))),
    // eslint-disable-next-line react-hooks/exhaustive-deps
    [user, institution.mode, institution.isLoading, institution.profile]
  );
  const [active, setActive] = useState<string>("");
  const [pwOpen, setPwOpen] = useState(false);
  const [helpOpen, setHelpOpen] = useState(false);

  useEffect(() => {
    if (!available.some((w) => w.id === active)) setActive(LANDING_ORDER.find((id) => available.some((w) => w.id === id)) ?? available[0]?.id ?? "");
  }, [available, active]);

  if (!user) return null;

  // Privileged accounts must enrol MFA before the API will answer anything else.
  if (user.mfaEnrollmentRequired) return <MfaEnrollment />;

  const signOut = async () => {
    try {
      await logoutMutation.mutateAsync();
    } finally {
      await logout();
    }
  };

  const guideGroups: GuideGroup[] = [...available.map((w) => STAFF_GUIDES[w.id]).filter(Boolean), ACCOUNT_GUIDE];

  return (
    <AppShell
      brand="Staff Portal"
      brandSub={institution.schoolName || institution.words.brand}
      items={available.map((w) => ({ id: w.id, label: w.label, icon: w.icon, group: NAV_GROUP[w.id] }))}
      activeId={active}
      onSelect={setActive}
      user={{ name: user.fullName, detail: user.roles.map((r) => institution.roleLabel(r)).join(", ") }}
      onHelp={() => setHelpOpen(true)}
      onChangePassword={() => setPwOpen(true)}
      onSignOut={signOut}
      welcomeKey={`staff-${user.userId}`}
      welcomeText="New here? The guide covers what each of your workspaces does, step by step."
      headerActions={
        <NotificationMenu
          notifications={(notificationsQ.data?.items ?? []).map((n) => ({
            id: n.id,
            title: n.title,
            message: n.message,
            timestamp: new Date(n.createdAtUtc).toLocaleString(),
            read: n.isRead,
          }))}
          onMarkAllRead={() => markRead.mutate(undefined)}
        />
      }
    >
      <ChangePasswordModal isOpen={pwOpen} onClose={() => setPwOpen(false)} />
      <HelpGuide open={helpOpen} onClose={() => setHelpOpen(false)} groups={guideGroups} activeGroupId={active} />
        {available.length === 0 && <p className="text-sm text-slate-600">Your account has no staff workspace assigned.</p>}
        {active === "messages" && <MessagesPage />}
        {active === "teacher" && <TeacherWorkspacePage facultyUserId={user.userId} />}
        {active === "advising" && <AdvisingPage />}
        {active === "evaluations" && <EvaluationResultsPage />}
        {active === "discipline" && <DisciplinePage />}
        {active === "reports" && <ReportsPage />}
        {active === "registrar" && <RegistrarDeskPage />}
        {active === "classes" && <ClassesPage />}
        {active === "results" && <ResultsApprovalPage />}
        {active === "secretary" && <SecretaryDeskPage />}
        {active === "cashier" && <CashierDeskPage />}
        {active === "finance" && <FinanceDirectorPage />}
        {active === "management" && <DeanApprovalsPage />}
        {active === "admin" && <AdminUsersPage />}
        {active === "settings" && <SchoolSettingsPage />}
    </AppShell>
  );
}

export default function App() {
  return (
    <ThemeProvider defaultTheme="light">
      <AuthGate title="Staff Portal" subtitle="Sign in with your staff account" allowedRoles={STAFF_ROLES}>
        <StaffPortalApp />
      </AuthGate>
    </ThemeProvider>
  );
}
