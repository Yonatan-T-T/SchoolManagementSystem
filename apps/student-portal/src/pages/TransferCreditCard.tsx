import React, { useState } from "react";
import { Card, Badge, Button, Input, Textarea, useToast } from "@sms/ui";
import { useTransferCredits, useSubmitTransferCreditMutation, getApiErrorMessage } from "@sms/api-client";

const variant = (s: string) => (s === "Approved" ? "success" : s === "Rejected" ? "danger" : "warning");
const EMPTY = { institution: "", externalCourseCode: "", externalCourseTitle: "", externalCredits: "3", externalGrade: "", note: "" };

export const TransferCreditCard: React.FC = () => {
  const { toast } = useToast();
  const list = useTransferCredits();
  const submit = useSubmitTransferCreditMutation();
  const [open, setOpen] = useState(false);
  const [f, setF] = useState(EMPTY);
  const set = (k: keyof typeof EMPTY) => (e: React.ChangeEvent<HTMLInputElement | HTMLTextAreaElement>) => setF((p) => ({ ...p, [k]: e.target.value }));

  return (
    <Card
      title="Transfer credit"
      subtitle="Credit earned at another institution, reviewed by the registrar"
      action={<Button size="sm" variant="outline" onClick={() => setOpen((o) => !o)}>{open ? "Cancel" : "Request credit"}</Button>}
    >
      {open && (
        <form
          className="space-y-3 mb-4"
          onSubmit={async (e) => {
            e.preventDefault();
            try {
              await submit.mutateAsync({
                institution: f.institution, externalCourseCode: f.externalCourseCode, externalCourseTitle: f.externalCourseTitle,
                externalCredits: Number(f.externalCredits), externalGrade: f.externalGrade || undefined, note: f.note || undefined,
              });
              toast.success("Request submitted.");
              setF(EMPTY);
              setOpen(false);
            } catch (err) {
              toast.error(getApiErrorMessage(err));
            }
          }}
        >
          <Input label="Institution" required value={f.institution} onChange={set("institution")} />
          <div className="grid grid-cols-3 gap-3">
            <Input label="Course code" required value={f.externalCourseCode} onChange={set("externalCourseCode")} />
            <Input label="Credits" type="number" min={1} max={30} required value={f.externalCredits} onChange={set("externalCredits")} />
            <Input label="Grade" value={f.externalGrade} onChange={set("externalGrade")} />
          </div>
          <Input label="Course title" required value={f.externalCourseTitle} onChange={set("externalCourseTitle")} />
          <Textarea label="Note (optional)" value={f.note} onChange={set("note")} />
          <Button type="submit" size="sm" variant="primary" disabled={submit.isPending}>Submit request</Button>
        </form>
      )}
      {(list.data ?? []).length === 0 ? (
        <p className="text-sm text-slate-500">No transfer credit requests.</p>
      ) : (
        <ul className="divide-y divide-slate-100 dark:divide-slate-800">
          {list.data!.map((t) => (
            <li key={t.id} className="py-2 text-sm flex justify-between gap-3">
              <div>
                <p>{t.externalCourseCode} — {t.externalCourseTitle} <span className="text-slate-500">({t.institution}, {t.externalCredits} cr)</span></p>
                {t.status === "Approved" && <p className="text-xs text-emerald-700">{t.creditsAwarded} credit(s) awarded{t.mappedCourseCode ? ` as ${t.mappedCourseCode}` : " as elective"}</p>}
                {t.decisionNote && <p className="text-xs text-slate-500">{t.decisionNote}</p>}
              </div>
              <Badge variant={variant(t.status)}>{t.status}</Badge>
            </li>
          ))}
        </ul>
      )}
    </Card>
  );
};
