import React from "react";
import { Card, Badge, Button, useToast } from "@sms/ui";
import {
  useDegreeAudit,
  useApplyForGraduationMutation,
  useWithdrawGraduationMutation,
  getApiErrorMessage,
} from "@sms/api-client";

const courseVariant = (s: string) => (s === "Satisfied" ? "success" : s === "InProgress" ? "warning" : "danger");

export const DegreeAuditCard: React.FC = () => {
  const { toast } = useToast();
  const audit = useDegreeAudit();
  const apply = useApplyForGraduationMutation();
  const withdraw = useWithdrawGraduationMutation();

  if (audit.isLoading) return <Card title="Degree progress"><p className="text-sm text-slate-500">Loading…</p></Card>;
  if (audit.isError || !audit.data) return <Card title="Degree progress"><p className="text-sm text-red-600">Could not load your degree audit.</p></Card>;

  const a = audit.data;
  const pct = a.creditsRequired > 0 ? Math.min(100, Math.round((a.creditsEarned / a.creditsRequired) * 100)) : 0;
  const pending = a.application?.status === "Pending";
  const run = async (fn: () => Promise<unknown>, ok: string) => {
    try {
      await fn();
      toast.success(ok);
    } catch (e) {
      toast.error(getApiErrorMessage(e));
    }
  };

  return (
    <Card title="Degree progress" subtitle={`${a.programCode} · ${a.programName}`}>
      {a.isGraduated ? (
        <p className="text-sm text-emerald-700 font-medium">
          Degree conferred{a.graduationDate ? ` on ${new Date(a.graduationDate).toLocaleDateString()}` : ""}. Congratulations!
        </p>
      ) : (
        <>
          <div className="flex justify-between text-sm mb-1">
            <span>{a.creditsEarned} of {a.creditsRequired} credits</span>
            <span>{pct}%</span>
          </div>
          <div className="h-2 rounded bg-slate-200 dark:bg-slate-800 overflow-hidden mb-3">
            <div className="h-full bg-primary-600" style={{ width: `${pct}%` }} />
          </div>
          <p className="text-xs text-slate-500 mb-3">
            GPA {a.cumulativeGpa.toFixed(2)} (minimum {a.minimumGpa.toFixed(2)}) · {a.creditsInProgress} credits in progress
          </p>

          {a.requiredCourses.length > 0 && (
            <ul className="divide-y divide-slate-100 dark:divide-slate-800 mb-3">
              {a.requiredCourses.map((c) => (
                <li key={c.courseId} className="flex items-center justify-between py-1.5 text-sm">
                  <span>{c.code} — {c.title}</span>
                  <Badge variant={courseVariant(c.status)}>{c.status === "Satisfied" ? `Done (${c.grade})` : c.status === "InProgress" ? "In progress" : "Not taken"}</Badge>
                </li>
              ))}
            </ul>
          )}

          {a.blockers.length > 0 && (
            <ul className="list-disc pl-5 text-xs text-amber-700 dark:text-amber-400 mb-3">
              {a.blockers.map((b) => <li key={b}>{b}</li>)}
            </ul>
          )}

          {a.application && (
            <p className="text-xs mb-3">
              Application: <strong>{a.application.status}</strong>
              {a.application.decisionNote ? ` — ${a.application.decisionNote}` : ""}
            </p>
          )}

          {pending ? (
            <Button size="sm" variant="outline" onClick={() => run(() => withdraw.mutateAsync(), "Application withdrawn.")}>
              Withdraw application
            </Button>
          ) : (
            <Button
              size="sm"
              variant="primary"
              disabled={!a.canApply || apply.isPending}
              onClick={() => run(() => apply.mutateAsync(undefined), "Graduation application submitted.")}
            >
              Apply to graduate
            </Button>
          )}
        </>
      )}
    </Card>
  );
};
