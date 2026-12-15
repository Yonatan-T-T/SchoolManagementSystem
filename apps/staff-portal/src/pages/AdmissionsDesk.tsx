import React, { useState } from "react";
import { Card, Button, Badge, useToast } from "@sms/ui";
import {
  useAdmissionApplications,
  useDecideApplicationMutation,
  useEnrollApplicantMutation,
  useSemesters,
  getApiErrorMessage,
} from "@sms/api-client";
import { DataTable, dateTime } from "../components/bits";

const variant = (s: string) =>
  s === "Accepted" || s === "Enrolled" ? "success" : s === "Rejected" || s === "Withdrawn" ? "danger" : "warning";

export const AdmissionsDesk: React.FC = () => {
  const { toast } = useToast();
  const [filter, setFilter] = useState("");
  const [page, setPage] = useState(1);
  const apps = useAdmissionApplications(filter || undefined, page);
  const decide = useDecideApplicationMutation();
  const enroll = useEnrollApplicantMutation();
  const semesters = useSemesters();
  const [open, setOpen] = useState<string>();

  const act = async (fn: () => Promise<unknown>, ok: string) => {
    try {
      await fn();
      toast.success(ok);
    } catch (e) {
      toast.error(getApiErrorMessage(e));
    }
  };
  const currentSemester = semesters.data?.find((s) => s.isCurrent)?.semesterId;

  return (
    <Card
      title="Admission applications"
      subtitle="Review, accept and enroll applicants. Enrolling creates the student account and emails a password link."
      action={
        <select className="rounded border border-slate-300 dark:border-slate-700 bg-transparent px-2 py-1 text-sm" value={filter} onChange={(e) => { setFilter(e.target.value); setPage(1); }}>
          <option value="">All</option>
          {["Submitted", "UnderReview", "Accepted", "Rejected", "Enrolled"].map((s) => <option key={s} value={s}>{s}</option>)}
        </select>
      }
    >
      <DataTable
        loading={apps.isLoading}
        error={apps.isError}
        rows={apps.data?.items}
        paging={{ page, total: apps.data?.total ?? 0, onPage: setPage }}
        rowKey={(a) => a.id}
        empty="No applications."
        columns={[
          { header: "Ref", cell: (a) => <span className="font-mono text-xs">{a.referenceNumber}</span> },
          {
            header: "Applicant",
            cell: (a) => (
              <button className="text-left hover:underline" onClick={() => setOpen(open === a.id ? undefined : a.id)}>
                {a.applicantName}
                <div className="text-xs text-slate-500">{a.email}</div>
              </button>
            ),
          },
          { header: "Program", cell: (a) => a.programName },
          { header: "GPA", cell: (a) => a.previousGpa?.toFixed(2) ?? "—" },
          { header: "Applied", cell: (a) => dateTime(a.submittedAtUtc) },
          { header: "Status", cell: (a) => <Badge variant={variant(a.status)}>{a.status}</Badge> },
          {
            header: "",
            cell: (a) => (
              <div className="flex gap-1.5 flex-wrap">
                {(a.status === "Submitted") && (
                  <Button size="sm" variant="outline" onClick={() => act(() => decide.mutateAsync({ id: a.id, decision: "UnderReview" }), "Marked under review.")}>Review</Button>
                )}
                {(a.status === "Submitted" || a.status === "UnderReview") && (
                  <>
                    <Button size="sm" variant="success" onClick={() => act(() => decide.mutateAsync({ id: a.id, decision: "Accepted", note: window.prompt("Note to applicant (optional):") ?? undefined }), "Accepted.")}>Accept</Button>
                    <Button
                      size="sm"
                      variant="danger"
                      onClick={() => {
                        const note = window.prompt("Reason for rejection:")?.trim();
                        if (note) void act(() => decide.mutateAsync({ id: a.id, decision: "Rejected", note }), "Rejected.");
                      }}
                    >
                      Reject
                    </Button>
                  </>
                )}
                {a.status === "Accepted" && (
                  <Button
                    size="sm"
                    variant="primary"
                    disabled={enroll.isPending}
                    onClick={() => act(() => enroll.mutateAsync({ id: a.id, admissionDate: new Date().toISOString().slice(0, 10), currentSemesterId: currentSemester }), "Student enrolled; password link sent.")}
                  >
                    Enroll
                  </Button>
                )}
              </div>
            ),
          },
        ]}
      />
      {open && (() => {
        const a = apps.data?.items.find((x) => x.id === open);
        return a ? (
          <div className="mt-4 text-sm space-y-1 border-t border-slate-200 dark:border-slate-800 pt-3">
            <p><strong>Previous school:</strong> {a.previousSchool} · <strong>Born:</strong> {a.dateOfBirth} · <strong>Phone:</strong> {a.phoneNumber ?? "—"}</p>
            <p className="whitespace-pre-wrap"><strong>Statement:</strong> {a.statement ?? "—"}</p>
            {a.decisionNote && <p><strong>Decision note:</strong> {a.decisionNote}</p>}
          </div>
        ) : null;
      })()}
    </Card>
  );
};
