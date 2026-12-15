import React, { useState } from "react";
import { Card, Button, Badge, Select, useToast } from "@sms/ui";
import {
  useGraduationApplications,
  useReviewGraduationMutation,
  useRegistrarDegreeAudit,
  useProgramLookup,
  useProgramRequirements,
  useSetProgramRequirementsMutation,
  useCourses,
  getApiErrorMessage,
} from "@sms/api-client";
import { DataTable, dateTime } from "../components/bits";

const statusVariant = (s: string) => (s === "Conferred" ? "success" : s === "Pending" ? "warning" : "danger");

const RequirementsEditor: React.FC = () => {
  const { toast } = useToast();
  const programs = useProgramLookup();
  const courses = useCourses();
  const [programId, setProgramId] = useState("");
  const current = useProgramRequirements(programId || undefined);
  const save = useSetProgramRequirementsMutation(programId);
  const [selected, setSelected] = useState<Set<string> | null>(null);

  const chosen = selected ?? new Set(current.data?.requiredCourseIds ?? []);
  const toggle = (id: string) => {
    const next = new Set(chosen);
    next.has(id) ? next.delete(id) : next.add(id);
    setSelected(next);
  };

  return (
    <Card title="Program requirements" subtitle="Courses every student of a program must pass. Remaining credits are electives.">
      <Select
        label="Program"
        value={programId}
        onChange={(e) => {
          setProgramId(e.target.value);
          setSelected(null);
        }}
      >
        <option value="">Select…</option>
        {(programs.data ?? []).map((p) => (
          <option key={p.id} value={p.id}>
            {p.code} — {p.name}
          </option>
        ))}
      </Select>
      {programId && (
        <>
          <p className="text-xs text-slate-500 my-3">
            {current.data?.totalCreditsRequired} credits and a {current.data?.minimumGpa.toFixed(2)} GPA are required.
          </p>
          <div className="grid sm:grid-cols-2 gap-1.5 max-h-72 overflow-auto">
            {(courses.data ?? []).map((c) => (
              <label key={c.courseId} className="flex items-center gap-2 text-sm">
                <input type="checkbox" checked={chosen.has(c.courseId)} onChange={() => toggle(c.courseId)} />
                {c.code} — {c.title} ({c.credits} cr)
              </label>
            ))}
          </div>
          <div className="mt-3">
            <Button
              size="sm"
              variant="primary"
              disabled={selected === null || save.isPending}
              onClick={async () => {
                try {
                  await save.mutateAsync([...chosen]);
                  setSelected(null);
                  toast.success("Requirements saved.");
                } catch (e) {
                  toast.error(getApiErrorMessage(e));
                }
              }}
            >
              Save requirements
            </Button>
          </div>
        </>
      )}
    </Card>
  );
};

export const GraduationDesk: React.FC = () => {
  const { toast } = useToast();
  const [appPage, setAppPage] = useState(1);
  const apps = useGraduationApplications("Pending", appPage);
  const review = useReviewGraduationMutation();
  const [auditFor, setAuditFor] = useState<string>();
  const audit = useRegistrarDegreeAudit(auditFor);

  const decide = async (id: string, approve: boolean) => {
    let note: string | undefined;
    if (!approve) {
      note = window.prompt("Reason for declining this application:")?.trim();
      if (!note) return;
    }
    try {
      await review.mutateAsync({ id, approve, note });
      toast.success(approve ? "Degree conferred." : "Application declined.");
      setAuditFor(undefined);
    } catch (e) {
      toast.error(getApiErrorMessage(e));
    }
  };

  return (
    <div className="space-y-6">
      <Card title="Graduation applications" subtitle="Conferring is only possible when the degree audit is complete and no holds remain">
        <DataTable
          loading={apps.isLoading}
          error={apps.isError}
          rows={apps.data?.items}
          paging={{ page: appPage, total: apps.data?.total ?? 0, onPage: setAppPage }}
          rowKey={(a) => a.id}
          empty="No pending applications."
          columns={[
            { header: "Student", cell: (a) => `${a.studentName} (${a.studentIdNumber})` },
            { header: "Applied", cell: (a) => dateTime(a.submittedAtUtc) },
            { header: "Note", cell: (a) => <span className="text-xs">{a.studentNote ?? "—"}</span> },
            { header: "Status", cell: (a) => <Badge variant={statusVariant(a.status)}>{a.status}</Badge> },
            {
              header: "",
              cell: (a) => (
                <div className="flex gap-1.5">
                  <Button size="sm" variant="outline" onClick={() => setAuditFor(a.studentId)}>Audit</Button>
                  <Button size="sm" variant="success" onClick={() => decide(a.id, true)}>Confer</Button>
                  <Button size="sm" variant="danger" onClick={() => decide(a.id, false)}>Decline</Button>
                </div>
              ),
            },
          ]}
        />
      </Card>

      {auditFor && audit.data && (
        <Card title={`Degree audit — ${audit.data.studentName}`} subtitle={`${audit.data.programCode} · ${audit.data.programName}`}>
          <p className="text-sm mb-2">
            Credits {audit.data.creditsEarned}/{audit.data.creditsRequired} (+{audit.data.creditsInProgress} in progress) · GPA{" "}
            {audit.data.cumulativeGpa.toFixed(2)} (min {audit.data.minimumGpa.toFixed(2)})
          </p>
          {audit.data.blockers.length > 0 ? (
            <ul className="list-disc pl-5 text-sm text-amber-700 dark:text-amber-400">
              {audit.data.blockers.map((b) => (
                <li key={b}>{b}</li>
              ))}
            </ul>
          ) : (
            <p className="text-sm text-emerald-700">All requirements met.</p>
          )}
        </Card>
      )}

      <RequirementsEditor />
    </div>
  );
};
