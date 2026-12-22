import React from "react";
import { Card, Badge, Button, ResponsiveDataView, formatMoney } from "@sms/ui";
import {
  BookOpen,
  ShieldCheck,
  CreditCard,
  Award,
  PlusCircle,
  Clock,
  Bell,
  CheckCircle2,
} from "lucide-react";
import type { UpcomingDeadlineDto, StudentAnnouncementSummaryDto } from "@sms/api-client";
import type { StudentProfile, CourseSection, Invoice } from "../types/student";

interface DashboardPageProps {
  student: StudentProfile;
  enrolledSections: CourseSection[];
  invoices: Invoice[];
  deadlines: UpcomingDeadlineDto[];
  announcements: StudentAnnouncementSummaryDto[];
  onNavigateToRegistration: () => void;
  onNavigateToExams: () => void;
  onNavigateToBilling: () => void;
  onNavigateToCoursework: () => void;
  /** K-12 school: no GPA, credits, standing or self-registration; pupils take their class's subjects. */
  isK12?: boolean;
}

export const DashboardPage: React.FC<DashboardPageProps> = ({
  student,
  enrolledSections,
  invoices,
  deadlines,
  announcements,
  onNavigateToRegistration,
  onNavigateToExams,
  onNavigateToBilling,
  onNavigateToCoursework,
  isK12 = false,
}) => {
  const totalEnrolledCredits = enrolledSections.reduce(
    (acc, curr) => acc + curr.credits,
    0,
  );
  // The invoice that still owes money, else the latest one.
  const currentInvoice = invoices.find((i) => i.balance > 0) ?? invoices[0];
  const openDeadlines = deadlines.filter((d) => !d.isSubmitted);
  const standingLabel = student.academicStanding.replace(/([a-z])([A-Z])/g, "$1 $2");
  const inGoodStanding = student.academicStanding === "GoodStanding";
  const restricted = student.hasActiveAcademicHold || student.hasActiveFinancialHold;
  const graduationProgress = Math.min(
    100,
    Math.round((student.totalCreditsEarned / 120) * 100),
  );

  // CGPA circular progress ring calculation (0 - 4.00 scale)
  const gpaPercentage = Math.min(100, (student.cumulativeGpa / 4.0) * 100);
  const strokeDashoffset = 283 - (283 * gpaPercentage) / 100; // circumference for r=45 is ~283

  return (
    <div className="space-y-6 animate-in fade-in duration-200">
      {/* Welcome Banner */}
      <div className="relative overflow-hidden rounded-2xl bg-gradient-to-r from-primary-900 via-primary-800 to-slate-900 p-6 sm:p-8 text-white shadow-lg">
        <div className="relative z-10 flex flex-col md:flex-row md:items-center justify-between gap-6">
          <div className="space-y-2">
            <div className="flex flex-wrap items-center gap-2">
              <span className="inline-flex items-center gap-1.5 rounded-full bg-primary-500/20 border border-primary-400/30 px-3 py-1 text-xs font-semibold text-primary-200">
                <span className="h-2 w-2 rounded-full bg-emerald-400 animate-pulse" />
                Current Academic Term
              </span>
              <span className="text-xs text-primary-300 font-mono tabular-nums">
                {student.studentIdNumber}
              </span>
            </div>
            <h1 className="text-2xl sm:text-3xl font-semibold tracking-tight">
              Welcome back, {student.fullName}
            </h1>
            <p className="text-xs sm:text-sm text-primary-200/90 max-w-xl">
              {isK12 ? (
                <>{student.programName} &bull; {enrolledSections.length} subjects this semester.</>
              ) : (
                <>
                  {student.programName} &bull; {student.departmentName}. Academic standing: {standingLabel}.{" "}
                  {totalEnrolledCredits} registered credit hours this term.
                </>
              )}
            </p>
          </div>

          <div className="flex flex-wrap items-center gap-3">
            {!isK12 && (
              <Button
                variant="outline"
                size="sm"
                onClick={onNavigateToRegistration}
                className="bg-white/10 hover:bg-white/20 text-white border-white/20 backdrop-blur"
              >
                <PlusCircle className="mr-1.5 h-4 w-4" /> Add / Drop Courses
              </Button>
            )}
            <Button
              variant="primary"
              size="sm"
              onClick={onNavigateToExams}
              className="bg-accent-500 hover:bg-accent-400 text-ink-950 shadow-md"
            >
              <Clock className="mr-1.5 h-4 w-4" /> Take Timed Exam
            </Button>
          </div>
        </div>

        {/* Ambient background decoration */}
        <div className="absolute -right-10 -bottom-10 h-64 w-64 rounded-full bg-primary-500/10 blur-3xl pointer-events-none" />
        <div className="absolute right-40 top-0 h-48 w-48 rounded-full bg-sky-500/10 blur-2xl pointer-events-none" />
      </div>

      {/* Bento Grid: Progress Ring + Academic Standing + Balances + Upcoming */}
      <div className={`grid grid-cols-1 md:grid-cols-2 ${isK12 ? "" : "lg:grid-cols-4"} gap-5`}>
        {/* Bento 1: CGPA Progress Ring (university only) */}
        {!isK12 && (
        <div className="rounded-xl border border-slate-200 dark:border-slate-800 bg-white dark:bg-slate-900 p-5 shadow-sm flex flex-col justify-between">
          <div className="flex items-center justify-between">
            <span className="text-xs font-semibold text-slate-500 dark:text-slate-400">
              Cumulative GPA
            </span>
            <Award className="h-5 w-5 text-primary-600 dark:text-primary-400" />
          </div>

          <div className="my-3 flex items-center justify-center">
            <div className="relative flex items-center justify-center">
              <svg
                className="h-28 w-28 transform -rotate-90"
                viewBox="0 0 100 100"
              >
                <circle
                  cx="50"
                  cy="50"
                  r="45"
                  className="stroke-slate-100 dark:stroke-slate-800"
                  strokeWidth="8"
                  fill="transparent"
                />
                <circle
                  cx="50"
                  cy="50"
                  r="45"
                  className="stroke-primary-600 dark:stroke-primary-400 transition-all duration-1000 ease-out"
                  strokeWidth="8"
                  strokeDasharray="283"
                  strokeDashoffset={strokeDashoffset}
                  strokeLinecap="round"
                  fill="transparent"
                />
              </svg>
              <div className="absolute text-center">
                <span className="text-2xl font-semibold tracking-tight text-slate-900 dark:text-white tabular-nums">
                  {student.cumulativeGpa.toFixed(2)}
                </span>
                <span className="block text-[10px] uppercase font-semibold text-slate-500 dark:text-slate-400">
                  of 4.00
                </span>
              </div>
            </div>
          </div>

          <div className="text-center pt-2 border-t border-slate-100 dark:border-slate-800 text-xs">
            <Badge variant={inGoodStanding ? "success" : "warning"}>{standingLabel}</Badge>
          </div>
        </div>

        )}

        {/* Bento 2: Degree Credits Meter (university only) */}
        {!isK12 && (
        <div className="rounded-xl border border-slate-200 dark:border-slate-800 bg-white dark:bg-slate-900 p-5 shadow-sm flex flex-col justify-between">
          <div className="flex items-center justify-between">
            <span className="text-xs font-semibold text-slate-500 dark:text-slate-400">
              Graduation Progress
            </span>
            <BookOpen className="h-5 w-5 text-emerald-700 dark:text-emerald-400" />
          </div>

          <div className="my-4 space-y-2">
            <div className="flex items-baseline justify-between">
              <span className="text-3xl font-semibold text-slate-900 dark:text-white tabular-nums">
                {student.totalCreditsEarned}
              </span>
              <span className="text-xs font-mono text-slate-500 dark:text-slate-400">
                / 120 Credits ({graduationProgress}%)
              </span>
            </div>
            <div className="h-3 w-full bg-slate-100 dark:bg-slate-800 rounded-full overflow-hidden">
              <div
                className="h-full bg-emerald-500 rounded-full transition-all duration-700"
                style={{ width: `${graduationProgress}%` }}
              />
            </div>
          </div>

          <p className="text-xs text-slate-500 dark:text-slate-400 pt-2 border-t border-slate-100 dark:border-slate-800">
            {120 - student.totalCreditsEarned} credits remaining to graduate
          </p>
        </div>
        )}

        {/* Bento 3: Academic Standing */}
        <div className="rounded-xl border border-slate-200 dark:border-slate-800 bg-white dark:bg-slate-900 p-5 shadow-sm flex flex-col justify-between">
          <div className="flex items-center justify-between">
            <span className="text-xs font-semibold text-slate-500 dark:text-slate-400">
              {isK12 ? "Clearance" : "Clearance & Standing"}
            </span>
            <ShieldCheck className="h-5 w-5 text-sky-600 dark:text-sky-400" />
          </div>

          <div className="my-3 space-y-2">
            <div className="flex items-center gap-2">
              <CheckCircle2 className={`h-6 w-6 flex-shrink-0 ${inGoodStanding && !restricted ? "text-emerald-700 dark:text-emerald-400" : "text-amber-500"}`} />
              <div>
                <h4 className="text-base font-bold text-slate-900 dark:text-white">
                  {isK12 ? (restricted ? "Needs attention" : "All clear") : standingLabel}
                </h4>
                <p className="text-xs text-slate-500 dark:text-slate-400">
                  {student.hasActiveAcademicHold
                    ? "An academic hold is active"
                    : student.hasActiveFinancialHold
                      ? "A financial hold is active"
                      : "No holds or restrictions"}
                </p>
              </div>
            </div>
          </div>

          <div className="pt-2 border-t border-slate-100 dark:border-slate-800 flex items-center justify-between text-xs">
            <span className="text-slate-500">Hold Status:</span>
            {restricted ? (
              <Badge variant="danger">Hold Active</Badge>
            ) : (
              <Badge variant="success">Fully Cleared</Badge>
            )}
          </div>
        </div>

        {/* Bento 4: Tuition Balance & Fast Pay */}
        <div className="rounded-xl border border-slate-200 dark:border-slate-800 bg-white dark:bg-slate-900 p-5 shadow-sm flex flex-col justify-between">
          <div className="flex items-center justify-between">
            <span className="text-xs font-semibold text-slate-500 dark:text-slate-400">
              {isK12 ? "Fee balance" : "Tuition Balance"}
            </span>
            <CreditCard className="h-5 w-5 text-amber-500" />
          </div>

          <div className="my-2">
            <span className="text-2xl sm:text-3xl font-semibold text-slate-900 dark:text-white tabular-nums">
              {formatMoney(currentInvoice?.balance)}
            </span>
            <p className="text-xs text-slate-500 dark:text-slate-400 mt-1">
              Due Date:{" "}
              <span className="font-medium font-mono">
                {currentInvoice?.dueDate ?? "None"}
              </span>
            </p>
          </div>

          <Button
            size="sm"
            variant={
              currentInvoice?.balance && currentInvoice.balance > 0
                ? "primary"
                : "outline"
            }
            className="w-full mt-2"
            onClick={onNavigateToBilling}
          >
            {currentInvoice?.balance && currentInvoice.balance > 0
              ? "Resolve / Pay Now"
              : "View Billing History"}
          </Button>
        </div>
      </div>

      {/* Main Content Area: Enrolled Courses Table & Upcoming Deadlines */}
      <div className="grid grid-cols-1 lg:grid-cols-3 gap-6">
        {/* Enrolled Courses Responsive Table */}
        <div className="lg:col-span-2 space-y-6">
          <Card
            title={isK12 ? "This semester's subjects" : "Enrolled Courses"}
            subtitle={isK12 ? `${enrolledSections.length} subjects` : `${enrolledSections.length} sections • ${totalEnrolledCredits} total credit hours`}
            action={
              isK12 ? undefined : (
                <Button
                  size="sm"
                  variant="outline"
                  onClick={onNavigateToRegistration}
                >
                  <PlusCircle className="mr-1.5 h-4 w-4" /> Add / Drop
                </Button>
              )
            }
          >
            <ResponsiveDataView
              data={enrolledSections as unknown as Record<string, unknown>[]}
              columns={[
                {
                  header: isK12 ? "Code" : "Course Code",
                  accessorKey: "courseCode",
                  cell: (row) => (
                    <div>
                      <span className="font-bold text-slate-900 dark:text-white">
                        {String(row.courseCode)}
                      </span>
                      <div className="text-[11px] text-slate-500 dark:text-slate-400">
                        Sec {String(row.sectionNumber)}
                      </div>
                    </div>
                  ),
                },
                {
                  header: isK12 ? "Subject" : "Course Title",
                  accessorKey: "courseTitle",
                  cell: (row) => (
                    <div>
                      <p className="font-medium text-slate-800 dark:text-slate-200">
                        {String(row.courseTitle)}
                      </p>
                      <p className="text-xs text-slate-500 dark:text-slate-400">
                        {String(row.instructorName)} &bull; Room{" "}
                        {String(row.room)}
                      </p>
                    </div>
                  ),
                },
                {
                  header: "Schedule",
                  accessorKey: "schedule",
                  cell: (row) => (
                    <span className="text-xs text-slate-600 dark:text-slate-300 font-mono">
                      {String(row.schedule)}
                    </span>
                  ),
                },
                ...(isK12
                  ? []
                  : [
                      {
                        header: "Credits",
                        accessorKey: "credits",
                        cell: (row: Record<string, unknown>) => (
                          <Badge variant="neutral">{String(row.credits)} Cr</Badge>
                        ),
                      },
                    ]),
                {
                  header: "Status",
                  cell: () => <Badge variant="success">Enrolled</Badge>,
                },
              ]}
              searchPlaceholder="Filter current enrollments..."
            />
          </Card>
        </div>

        {/* Upcoming Deadlines & LMS Alerts */}
        <div className="space-y-6">
          <Card title="Upcoming Deadlines" subtitle="Assignments & Exams">
            <div className="space-y-3.5">
              {openDeadlines.length === 0 && announcements.length === 0 && (
                <p className="text-sm text-slate-500 dark:text-slate-400">Nothing due. New assignments, exams and announcements will show up here.</p>
              )}
              {openDeadlines.map((d) => {
                const isExam = d.type === "Exam";
                const due = new Date(d.dueDateUtc);
                return (
                  <div key={`${d.type}-${d.itemId}`} className={`rounded-xl border p-4 ${isExam ? "border-primary-200 bg-primary-50/70 dark:border-primary-900/60 dark:bg-primary-950/40" : "border-amber-200 bg-amber-50/70 dark:border-amber-900/60 dark:bg-amber-950/40"}`}>
                    <div className="flex items-center justify-between">
                      <Badge variant={isExam ? "purple" : "amber"}>{isExam ? "Online Exam" : "Assignment"}</Badge>
                      <span className="text-xs font-mono font-semibold text-slate-600 dark:text-slate-300">
                        {d.isSubmitted ? "Done" : `${isExam ? "Closes" : "Due"} ${due.toLocaleString()}`}
                      </span>
                    </div>
                    <h4 className="text-sm font-bold text-slate-900 dark:text-white mt-2">{d.title}</h4>
                    <p className="text-xs text-slate-600 dark:text-slate-400 mt-0.5">{d.courseCode}</p>
                    {!d.isSubmitted && (
                      <Button size="sm" variant={isExam ? "primary" : "outline"} className="mt-3 w-full" onClick={isExam ? onNavigateToExams : onNavigateToCoursework}>
                        {isExam ? "Go to exams" : "View & submit"}
                      </Button>
                    )}
                  </div>
                );
              })}

              {announcements.slice(0, 3).map((a) => (
                <div key={a.id} className="rounded-xl border border-slate-200 bg-slate-50 p-4 dark:border-slate-800 dark:bg-slate-800/40">
                  <div className="flex items-center gap-2">
                    <Bell className="h-4 w-4 text-slate-500" />
                    <span className="text-xs font-bold uppercase text-slate-600 dark:text-slate-400">{a.courseCode} announcement</span>
                  </div>
                  <p className="text-xs font-semibold text-slate-800 dark:text-slate-200 mt-1">{a.title}</p>
                  <p className="text-xs text-slate-600 dark:text-slate-400 mt-0.5 line-clamp-3">{a.content}</p>
                  <span className="text-[10px] text-slate-500 dark:text-slate-400 mt-1 block">{a.authorName} • {new Date(a.publishedAtUtc).toLocaleString()}</span>
                </div>
              ))}
            </div>
          </Card>
        </div>
      </div>
    </div>
  );
};
