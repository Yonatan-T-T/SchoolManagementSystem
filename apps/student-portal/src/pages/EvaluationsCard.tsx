import React, { useState } from "react";
import { Card, Badge, Button, Textarea, useToast } from "@sms/ui";
import { usePendingEvaluations, useSubmitEvaluationMutation, getApiErrorMessage, type PendingEvaluationDto } from "@sms/api-client";

const QUESTIONS = [
  ["clarity", "The instructor explained the material clearly"],
  ["organization", "The course was well organised"],
  ["fairAssessment", "Assessments were fair and matched the course"],
  ["support", "The instructor was available and supportive"],
  ["overall", "Overall, this was a good course"],
] as const;

const Form: React.FC<{ item: PendingEvaluationDto; onDone: () => void }> = ({ item, onDone }) => {
  const { toast } = useToast();
  const submit = useSubmitEvaluationMutation();
  const [r, setR] = useState<Record<string, number>>({});
  const [comment, setComment] = useState("");
  const complete = QUESTIONS.every(([k]) => r[k]);

  return (
    <form
      className="mt-3 space-y-3 border-t border-slate-200 dark:border-slate-800 pt-3"
      onSubmit={async (e) => {
        e.preventDefault();
        try {
          await submit.mutateAsync({
            enrollmentId: item.enrollmentId, clarity: r.clarity, organization: r.organization,
            fairAssessment: r.fairAssessment, support: r.support, overall: r.overall, comment: comment || undefined,
          });
          toast.success("Thank you. Your evaluation was submitted anonymously.");
          onDone();
        } catch (err) {
          toast.error(getApiErrorMessage(err));
        }
      }}
    >
      <p className="text-xs text-slate-500">Your answers are anonymous: instructors never see who wrote what, and results are only shown once enough students have responded.</p>
      {QUESTIONS.map(([key, label]) => (
        <div key={key} className="flex flex-wrap items-center justify-between gap-2 text-sm">
          <span>{label}</span>
          <span className="flex gap-1">
            {[1, 2, 3, 4, 5].map((n) => (
              <button
                key={n}
                type="button"
                aria-label={`${n} of 5`}
                onClick={() => setR((p) => ({ ...p, [key]: n }))}
                className={`h-8 w-8 rounded border text-xs ${r[key] === n ? "bg-primary-600 text-white border-primary-600" : "border-slate-300 dark:border-slate-700"}`}
              >
                {n}
              </button>
            ))}
          </span>
        </div>
      ))}
      <Textarea label="Comments (optional)" value={comment} onChange={(e) => setComment(e.target.value)} maxLength={2000} />
      <Button type="submit" size="sm" variant="primary" disabled={!complete || submit.isPending}>Submit evaluation</Button>
    </form>
  );
};

export const EvaluationsCard: React.FC = () => {
  const list = usePendingEvaluations();
  const [open, setOpen] = useState<string>();
  const open_ = (list.data ?? []).filter((e) => e.windowOpen && !e.submitted);
  const done = (list.data ?? []).filter((e) => e.submitted);
  if (open_.length === 0 && done.length === 0) return null;

  return (
    <Card title="Course evaluations" subtitle="Anonymous feedback on your courses">
      <ul className="divide-y divide-slate-100 dark:divide-slate-800">
        {open_.map((e) => (
          <li key={e.enrollmentId} className="py-2 text-sm">
            <div className="flex items-center justify-between">
              <span>{e.courseCode} — {e.courseTitle} <span className="text-slate-500">· {e.instructorName}</span></span>
              <Button size="sm" variant="outline" onClick={() => setOpen(open === e.enrollmentId ? undefined : e.enrollmentId)}>
                {open === e.enrollmentId ? "Close" : "Evaluate"}
              </Button>
            </div>
            {open === e.enrollmentId && <Form item={e} onDone={() => setOpen(undefined)} />}
          </li>
        ))}
        {done.map((e) => (
          <li key={e.enrollmentId} className="py-2 text-sm flex items-center justify-between">
            <span>{e.courseCode} — {e.courseTitle}</span>
            <Badge variant="success">Submitted</Badge>
          </li>
        ))}
      </ul>
    </Card>
  );
};
