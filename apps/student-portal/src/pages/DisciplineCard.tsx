import React, { useState } from "react";
import { Card, Badge, Button, Textarea, useToast } from "@sms/ui";
import { useMyDiscipline, useDisciplineStudentActions, getApiErrorMessage, type MyIncidentDto } from "@sms/api-client";

const VARIANT: Record<string, "warning" | "danger" | "success" | "neutral" | "info"> = { Reported: "warning", Decided: "danger", Dismissed: "success", Appealed: "info", Overturned: "success" };
const LABEL: Record<string, string> = { AcademicIntegrity: "Academic integrity", Conduct: "Conduct", Safety: "Safety", Harassment: "Harassment", Property: "Property", Other: "Other" };

const Row: React.FC<{ i: MyIncidentDto }> = ({ i }) => {
  const { toast } = useToast();
  const { respond, appeal } = useDisciplineStudentActions();
  const [mode, setMode] = useState<null | "respond" | "appeal">(null);
  const [text, setText] = useState("");
  const submit = async () => {
    try {
      await (mode === "respond" ? respond : appeal).mutateAsync({ incidentId: i.id, text: text.trim() });
      toast.success(mode === "respond" ? "Your response was recorded." : "Your appeal was submitted.");
      setMode(null); setText("");
    } catch (e) { toast.error(getApiErrorMessage(e)); }
  };

  return (
    <li className="py-3 space-y-1">
      <div className="flex items-center justify-between gap-2">
        <span className="font-medium text-sm">{LABEL[i.category] ?? i.category} · {i.occurredOn}</span>
        <Badge variant={VARIANT[i.status] ?? "neutral"}>{i.status}</Badge>
      </div>
      <p className="text-sm text-slate-700 dark:text-slate-300">{i.description}</p>
      {i.studentStatement && <p className="text-xs text-slate-500">Your response: {i.studentStatement}</p>}
      {i.status !== "Reported" && (
        <p className="text-sm">
          Outcome: <strong>{i.sanction === "None" ? (i.status === "Dismissed" ? "Dismissed" : "No sanction") : i.sanction}</strong>
          {i.sanctionStart && i.sanctionEnd && <> ({i.sanctionStart} to {i.sanctionEnd})</>}
          {i.decisionNotes && <span className="block text-xs text-slate-500">{i.decisionNotes}</span>}
        </p>
      )}
      {i.appealGrounds && <p className="text-xs text-slate-500">Your appeal: {i.appealGrounds}{i.appealNotes && <> · Decision: {i.appealNotes}</>}</p>}
      {i.canAppeal && i.appealDeadlineUtc && <p className="text-xs text-slate-500">You may appeal until {new Date(i.appealDeadlineUtc).toLocaleDateString()}.</p>}

      {mode ? (
        <div className="space-y-2 pt-1">
          <Textarea label={mode === "respond" ? "Your response" : "Grounds for appeal"} rows={3} maxLength={2000} value={text} onChange={(e) => setText(e.target.value)} />
          <div className="flex gap-2">
            <Button size="sm" disabled={text.trim().length < (mode === "appeal" ? 10 : 1)} onClick={submit}>Submit</Button>
            <Button size="sm" variant="ghost" onClick={() => setMode(null)}>Cancel</Button>
          </div>
        </div>
      ) : (
        <div className="flex gap-2 pt-1">
          {i.canRespond && <Button size="sm" variant="outline" onClick={() => setMode("respond")}>{i.studentStatement ? "Update response" : "Respond"}</Button>}
          {i.canAppeal && <Button size="sm" variant="outline" onClick={() => setMode("appeal")}>Appeal</Button>}
        </div>
      )}
    </li>
  );
};

/** Only shown when the student has at least one conduct case. */
export const DisciplineCard: React.FC = () => {
  const q = useMyDiscipline();
  if (!q.data || q.data.length === 0) return null;
  return (
    <Card title="Conduct cases" subtitle="You can respond before a decision is made and appeal a sanction within 14 days.">
      <ul className="divide-y divide-slate-100 dark:divide-slate-800">{q.data.map((i) => <Row key={i.id} i={i} />)}</ul>
    </Card>
  );
};
