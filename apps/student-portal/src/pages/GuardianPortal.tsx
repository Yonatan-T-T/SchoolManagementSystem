import React, { useState } from "react";
import { Card, Badge, Button, AppShell, HelpGuide } from "@sms/ui";
import { Users } from "lucide-react";
import { GUARDIAN_GUIDE } from "../guides";
import { ReportCardsCard } from "../components/ReportCardsCard";
import { PupilClassCard } from "../components/PupilClassCard";
import { useAuth } from "@sms/auth";
import {
  useChildren,
  useChildGrades,
  useChildEnrollments,
  useChildInvoices,
  useChildAttendance,
  useChildDegreeAudit,
  useChildClass,
  useLogoutMutation,
  useInstitution,
} from "@sms/api-client";

const money = (n: number, c = "ETB") => new Intl.NumberFormat(undefined, { style: "currency", currency: c }).format(n);

const Child: React.FC<{ id: string; hasHold: boolean }> = ({ id, hasHold }) => {
  const institution = useInstitution();
  const isK12 = institution.isK12;
  const grades = useChildGrades(id);
  const enrollments = useChildEnrollments(id);
  const invoices = useChildInvoices(id);
  const attendance = useChildAttendance(id);
  const audit = useChildDegreeAudit(id, institution.has("DegreeAudit"));
  const pupilClass = useChildClass(id, institution.has("Classes"));
  const a = audit.data;

  return (
    <div className="space-y-6">
      {institution.has("Classes") && <PupilClassCard status={pupilClass.data} loading={pupilClass.isLoading} who="guardian" />}
      {institution.has("ReportCards") && id && <ReportCardsCard childId={id} who="guardian" />}
      {isK12 && hasHold && (
        <Card title="Needs attention">
          <p className="text-sm text-rose-600">There is an outstanding balance or a hold on this pupil's record. Please contact the school office.</p>
        </Card>
      )}
      {a && (
        <Card title="Degree progress" subtitle={`${a.programCode} · ${a.programName}`}>
          <p className="text-sm">{a.creditsEarned} of {a.creditsRequired} credits · GPA {a.cumulativeGpa.toFixed(2)}</p>
          {(a.hasFinancialHold || a.hasAcademicHold) && (
            <p className="text-sm text-rose-600 mt-2">
              {a.hasFinancialHold ? "There is an outstanding balance blocking registration. " : ""}
              {a.hasAcademicHold ? "An academic hold is in place." : ""}
            </p>
          )}
          {a.isGraduated && <p className="text-sm text-emerald-700 mt-2">Degree conferred.</p>}
        </Card>
      )}

      <Card title={isK12 ? "This semester's subjects" : "Current courses"}>
        {(enrollments.data ?? []).length === 0 ? <p className="text-sm text-slate-500">{isK12 ? "No subjects yet." : "No current enrollments."}</p> : (
          <ul className="divide-y divide-slate-100 dark:divide-slate-800 text-sm">
            {enrollments.data!.map((e) => (
              <li key={e.enrollmentId} className="py-1.5 flex justify-between">
                <span>{e.courseCode} — {e.courseTitle}</span>
                <span className="text-slate-500">{e.instructorName}{isK12 ? "" : ` · ${e.credits} cr`}</span>
              </li>
            ))}
          </ul>
        )}
      </Card>

      <Card title="Attendance">
        {(attendance.data ?? []).length === 0 ? <p className="text-sm text-slate-500">No attendance recorded yet.</p> : (
          <ul className="divide-y divide-slate-100 dark:divide-slate-800 text-sm">
            {attendance.data!.map((r) => (
              <li key={r.courseSectionId} className="py-1.5 flex justify-between">
                <span>{r.courseCode} — {r.courseTitle}</span>
                <span>
                  <Badge variant={r.attendancePercentage >= 85 ? "success" : r.attendancePercentage >= 70 ? "warning" : "danger"}>
                    {r.attendancePercentage.toFixed(0)}%
                  </Badge>
                  <span className="text-xs text-slate-500 ml-2">{r.absent} absent · {r.late} late</span>
                </span>
              </li>
            ))}
          </ul>
        )}
      </Card>

      <Card title={isK12 ? "Marks" : "Grades"} subtitle={grades.data && !isK12 ? `Cumulative GPA ${grades.data.cumulativeGpa.toFixed(2)}` : undefined}>
        {(grades.data?.semesters ?? []).length === 0 ? <p className="text-sm text-slate-500">{isK12 ? "No published marks yet." : "No published grades yet."}</p> : (
          <div className="space-y-4">
            {grades.data!.semesters.map((s) => (
              <div key={s.semesterId}>
                <p className="text-sm font-semibold mb-1">{s.semesterName}{isK12 ? "" : ` — GPA ${s.semesterGpa.toFixed(2)}`}</p>
                <ul className="text-sm divide-y divide-slate-100 dark:divide-slate-800">
                  {s.courses.map((c) => (
                    <li key={c.courseCode} className="py-1 flex justify-between">
                      <span>{c.courseCode} — {c.courseTitle}</span>
                      <span className="font-mono">{isK12 ? `${c.finalScore.toFixed(1)} / 100` : c.letterGrade}</span>
                    </li>
                  ))}
                </ul>
              </div>
            ))}
          </div>
        )}
      </Card>

      <Card title={isK12 ? "School fees" : "Tuition & fees"}>
        {(invoices.data ?? []).length === 0 ? <p className="text-sm text-slate-500">No invoices.</p> : (
          <ul className="divide-y divide-slate-100 dark:divide-slate-800 text-sm">
            {invoices.data!.map((i) => (
              <li key={i.invoiceId} className="py-1.5 flex justify-between">
                <span>{i.periodLabel ?? i.semesterName} · {i.invoiceNumber}</span>
                <span>
                  {money(i.balanceRemaining, i.currency)} due <Badge variant={i.balanceRemaining > 0 ? "warning" : "success"}>{i.status}</Badge>
                </span>
              </li>
            ))}
          </ul>
        )}
        <p className="text-xs text-slate-500 mt-3">Payments are made by the student at the bursar's office or through their own portal.</p>
      </Card>
    </div>
  );
};

/** Read-only family view. A guardian only ever sees students who have granted them access. */
export const GuardianPortal: React.FC = () => {
  const { user, logout } = useAuth();
  const logoutMutation = useLogoutMutation();
  const children = useChildren();
  const [picked, setPicked] = useState<string>();
  const selected = picked ?? children.data?.[0]?.studentId;
  const kid = children.data?.find((c) => c.studentId === selected);
  const institution = useInstitution();

  const [helpOpen, setHelpOpen] = useState(false);
  const signOut = async () => { try { await logoutMutation.mutateAsync(); } finally { await logout(); } };

  return (
    <AppShell
      brand="Family Portal"
      brandSub={institution.schoolName || "Read-only view"}
      items={[{ id: "family", label: "Family view", icon: Users }]}
      activeId="family"
      onSelect={() => {}}
      user={{ name: user?.fullName ?? "Guardian", detail: institution.roleLabel("Guardian") }}
      onHelp={() => setHelpOpen(true)}
      onSignOut={signOut}
      welcomeKey={`guardian-${user?.userId ?? ""}`}
      welcomeText="This view is read-only. The guide explains what you can see and how to read it."
    >
      <HelpGuide open={helpOpen} onClose={() => setHelpOpen(false)} groups={GUARDIAN_GUIDE} />
        {children.isLoading && <p className="text-sm text-slate-500">Loading…</p>}
        {children.data && children.data.length === 0 && (
          <Card title="No students linked">
            <p className="text-sm text-slate-600">
              A student must invite you from their own portal before you can see their record. If they already did, ask them to check that this email address was used.
            </p>
          </Card>
        )}
        {children.data && children.data.length > 0 && (
          <>
            <div className="flex flex-wrap gap-2">
              {children.data.map((c) => (
                <Button key={c.studentId} size="sm" variant={c.studentId === selected ? "primary" : "outline"} onClick={() => setPicked(c.studentId)}>
                  {c.fullName}
                </Button>
              ))}
            </div>
            {kid && <p className="text-sm text-slate-500">{kid.studentIdNumber} · {kid.programName} · your relationship: {kid.relationship}</p>}
            {selected && <Child key={selected} id={selected} hasHold={kid?.hasHold ?? false} />}
          </>
        )}
    </AppShell>
  );
};
