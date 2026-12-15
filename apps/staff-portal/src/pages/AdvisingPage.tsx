import React, { useState } from "react";
import { Card, Button, Badge, Textarea, useToast } from "@sms/ui";
import { useAdvisees, useAdviseeDetail, useAddAdvisingNoteMutation, getApiErrorMessage } from "@sms/api-client";
import { DataTable, dateTime, standingBadge } from "../components/bits";

const Detail: React.FC<{ studentId: string; onClose: () => void }> = ({ studentId, onClose }) => {
  const { toast } = useToast();
  const detail = useAdviseeDetail(studentId);
  const add = useAddAdvisingNoteMutation(studentId);
  const [text, setText] = useState("");
  const [shared, setShared] = useState(false);
  const d = detail.data;

  return (
    <Card
      title={d ? `${d.advisee.fullName} (${d.advisee.studentIdNumber})` : "Advisee"}
      subtitle={d ? `${d.audit.programName} · ${d.advisee.email}` : undefined}
      action={<Button size="sm" variant="outline" onClick={onClose}>Close</Button>}
    >
      {!d ? (
        <p className="text-sm text-slate-500">Loading…</p>
      ) : (
        <div className="space-y-5">
          <div>
            <p className="text-sm">
              Credits {d.audit.creditsEarned}/{d.audit.creditsRequired} (+{d.audit.creditsInProgress} in progress) · GPA {d.audit.cumulativeGpa.toFixed(2)} (min {d.audit.minimumGpa.toFixed(2)})
            </p>
            {d.audit.blockers.length > 0 && (
              <ul className="list-disc pl-5 mt-2 text-xs text-amber-700 dark:text-amber-400">
                {d.audit.blockers.map((b) => <li key={b}>{b}</li>)}
              </ul>
            )}
          </div>

          {d.audit.requiredCourses.length > 0 && (
            <ul className="divide-y divide-slate-100 dark:divide-slate-800">
              {d.audit.requiredCourses.map((c) => (
                <li key={c.courseId} className="flex justify-between py-1.5 text-sm">
                  <span>{c.code} — {c.title}</span>
                  <Badge variant={c.status === "Satisfied" ? "success" : c.status === "InProgress" ? "warning" : "danger"}>
                    {c.status === "Satisfied" ? `Done (${c.grade})` : c.status === "InProgress" ? "In progress" : "Not taken"}
                  </Badge>
                </li>
              ))}
            </ul>
          )}

          <div>
            <h4 className="text-sm font-semibold mb-2">Notes</h4>
            <form
              className="space-y-2"
              onSubmit={async (e) => {
                e.preventDefault();
                try {
                  await add.mutateAsync({ text, visibleToStudent: shared });
                  setText("");
                  toast.success("Note saved.");
                } catch (err) {
                  toast.error(getApiErrorMessage(err));
                }
              }}
            >
              <Textarea label="New note" value={text} onChange={(e) => setText(e.target.value)} required />
              <label className="flex items-center gap-2 text-xs">
                <input type="checkbox" checked={shared} onChange={(e) => setShared(e.target.checked)} />
                Share with the student (they are notified)
              </label>
              <Button type="submit" size="sm" variant="primary" disabled={add.isPending || !text.trim()}>Save note</Button>
            </form>
            <ul className="mt-3 space-y-2">
              {d.notes.map((n) => (
                <li key={n.id} className="rounded border border-slate-200 dark:border-slate-800 p-2 text-sm">
                  <div className="flex justify-between text-xs text-slate-500 mb-1">
                    <span>{n.authorName} · {dateTime(n.createdAtUtc)}</span>
                    <Badge variant={n.visibleToStudent ? "info" : "neutral"}>{n.visibleToStudent ? "Shared" : "Private"}</Badge>
                  </div>
                  <p className="whitespace-pre-wrap">{n.text}</p>
                </li>
              ))}
              {d.notes.length === 0 && <li className="text-xs text-slate-500">No notes yet.</li>}
            </ul>
          </div>
        </div>
      )}
    </Card>
  );
};

export const AdvisingPage: React.FC = () => {
  const advisees = useAdvisees();
  const [open, setOpen] = useState<string>();

  return (
    <div className="space-y-6">
      <Card title="My advisees" subtitle="Students assigned to you by the registrar">
        <DataTable
          loading={advisees.isLoading}
          error={advisees.isError}
          rows={advisees.data}
          rowKey={(a) => a.studentId}
          empty="No students are assigned to you yet."
          columns={[
            { header: "Student", cell: (a) => `${a.fullName} (${a.studentIdNumber})` },
            { header: "Program", cell: (a) => a.programCode },
            { header: "GPA", cell: (a) => a.cumulativeGpa.toFixed(2) },
            { header: "Credits", cell: (a) => a.creditsEarned },
            { header: "Standing", cell: (a) => standingBadge(a.standing) },
            { header: "Holds", cell: (a) => (a.hasHold ? <Badge variant="danger">Hold</Badge> : "—") },
            { header: "", cell: (a) => <Button size="sm" variant="outline" onClick={() => setOpen(a.studentId)}>Open</Button> },
          ]}
        />
      </Card>
      {open && <Detail studentId={open} onClose={() => setOpen(undefined)} />}
    </div>
  );
};
