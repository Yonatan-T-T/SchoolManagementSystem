import React, { useState } from "react";
import { Card, Badge, Button, Input, Select, Textarea, useToast } from "@sms/ui";
import {
  PAGE_SIZE, useIncidents, useDisciplineStudentSearch, useDisciplineStaffActions, getApiErrorMessage,
  type IncidentDto, type IncidentCategoryName, type SanctionName, type DisciplineStudentDto,
} from "@sms/api-client";
import { useAuth } from "@sms/auth";

const CATEGORIES: [IncidentCategoryName, string][] = [
  ["AcademicIntegrity", "Academic integrity"], ["Conduct", "Conduct"], ["Safety", "Safety"], ["Harassment", "Harassment"], ["Property", "Property"], ["Other", "Other"],
];
const VARIANT: Record<string, "warning" | "danger" | "success" | "neutral" | "info"> = { Reported: "warning", Decided: "danger", Dismissed: "success", Appealed: "info", Overturned: "success" };
const today = () => new Date().toISOString().slice(0, 10);

const ReportForm: React.FC = () => {
  const { toast } = useToast();
  const { report } = useDisciplineStaffActions();
  const [search, setSearch] = useState("");
  const [student, setStudent] = useState<DisciplineStudentDto | null>(null);
  const [date, setDate] = useState(today());
  const [category, setCategory] = useState<IncidentCategoryName>("Conduct");
  const [description, setDescription] = useState("");
  const found = useDisciplineStudentSearch(student ? "" : search);

  return (
    <Card title="Report an incident" subtitle="The student is notified and can respond before the board decides. State facts, not conclusions.">
      <div className="grid gap-3 md:grid-cols-2 max-w-3xl">
        <div>
          {student ? (
            <p className="text-sm pt-6">Student: <strong>{student.name}</strong> <span className="text-slate-500">({student.studentIdNumber})</span>{" "}
              <button className="text-blue-600 underline" onClick={() => setStudent(null)}>change</button></p>
          ) : (
            <>
              <Input label="Find student (name or ID)" value={search} onChange={(e) => setSearch(e.target.value)} />
              <ul className="mt-1 divide-y divide-slate-100 dark:divide-slate-800">
                {found.data?.map((s) => (
                  <li key={s.studentId}><button className="w-full text-left py-1.5 px-2 text-sm hover:bg-slate-50 dark:hover:bg-slate-800" onClick={() => setStudent(s)}>{s.name} <span className="text-xs text-slate-500">{s.studentIdNumber}</span></button></li>
                ))}
              </ul>
            </>
          )}
        </div>
        <Input label="Date it happened" type="date" max={today()} value={date} onChange={(e) => setDate(e.target.value)} />
        <Select label="Category" value={category} onChange={(e) => setCategory(e.target.value as IncidentCategoryName)}>
          {CATEGORIES.map(([v, l]) => <option key={v} value={v}>{l}</option>)}
        </Select>
        <div className="md:col-span-2">
          <Textarea label="What happened" rows={4} maxLength={2000} value={description} onChange={(e) => setDescription(e.target.value)} />
        </div>
      </div>
      <Button className="mt-3" disabled={!student || description.trim().length < 10 || report.isPending}
        onClick={async () => {
          try {
            await report.mutateAsync({ studentId: student!.studentId, occurredOn: date, category, description: description.trim() });
            toast.success("Report filed. The student has been notified.");
            setStudent(null); setSearch(""); setDescription("");
          } catch (e) { toast.error(getApiErrorMessage(e)); }
        }}>File report</Button>
    </Card>
  );
};

const DecisionForm: React.FC<{ i: IncidentDto }> = ({ i }) => {
  const { toast } = useToast();
  const { decide } = useDisciplineStaffActions();
  const [sanction, setSanction] = useState<SanctionName | "Dismiss">("Warning");
  const [notes, setNotes] = useState("");
  const [start, setStart] = useState(today());
  const [end, setEnd] = useState("");
  const run = async () => {
    try {
      await decide.mutateAsync({
        id: i.id, dismiss: sanction === "Dismiss", sanction: sanction === "Dismiss" ? "None" : sanction, notes: notes.trim() || undefined,
        start: sanction === "Suspension" ? start : undefined, end: sanction === "Suspension" ? end : undefined,
      });
      toast.success("Decision recorded. The student has been notified.");
    } catch (e) { toast.error(getApiErrorMessage(e)); }
  };
  return (
    <div className="mt-2 grid gap-2 sm:grid-cols-2 max-w-2xl">
      <Select label="Decision" value={sanction} onChange={(e) => setSanction(e.target.value as SanctionName | "Dismiss")}>
        <option value="Dismiss">Dismiss the case</option>
        <option value="None">Closed, no sanction</option>
        <option value="Warning">Warning</option>
        <option value="Probation">Probation</option>
        <option value="Suspension">Suspension</option>
        <option value="Expulsion">Expulsion</option>
      </Select>
      {sanction === "Suspension" && (
        <>
          <Input label="Suspended from" type="date" value={start} onChange={(e) => setStart(e.target.value)} />
          <Input label="Suspended until" type="date" min={start} value={end} onChange={(e) => setEnd(e.target.value)} />
        </>
      )}
      <div className="sm:col-span-2"><Textarea label="Reasons (the student will read this)" rows={3} maxLength={2000} value={notes} onChange={(e) => setNotes(e.target.value)} /></div>
      <div><Button size="sm" disabled={decide.isPending || (sanction === "Suspension" && !end) || (sanction !== "Dismiss" && sanction !== "None" && !notes.trim())} onClick={run}>Record decision</Button></div>
    </div>
  );
};

const AppealForm: React.FC<{ i: IncidentDto }> = ({ i }) => {
  const { toast } = useToast();
  const { decideAppeal } = useDisciplineStaffActions();
  const [notes, setNotes] = useState("");
  const run = async (uphold: boolean) => {
    try { await decideAppeal.mutateAsync({ id: i.id, uphold, notes: notes.trim() || undefined }); toast.success("Appeal decided."); }
    catch (e) { toast.error(getApiErrorMessage(e)); }
  };
  return (
    <div className="mt-2 space-y-2 max-w-2xl">
      <Textarea label="Reasons for the appeal decision" rows={3} maxLength={2000} value={notes} onChange={(e) => setNotes(e.target.value)} />
      <div className="flex gap-2">
        <Button size="sm" variant="outline" disabled={decideAppeal.isPending} onClick={() => run(true)}>Uphold the sanction</Button>
        <Button size="sm" disabled={decideAppeal.isPending} onClick={() => run(false)}>Overturn the sanction</Button>
      </div>
    </div>
  );
};

export const DisciplinePage: React.FC = () => {
  const { user } = useAuth();
  const [status, setStatus] = useState("");
  const [page, setPage] = useState(1);
  const q = useIncidents(status || undefined, page);
  const has = (...r: string[]) => !!user?.roles.some((x) => r.includes(x));
  const isBoard = has("Dean", "AcademicVP", "Registrar", "SuperAdmin");
  const canDecideAppeal = has("AcademicVP", "SuperAdmin");

  return (
    <div className="space-y-6">
      <ReportForm />
      <Card title={isBoard ? "All cases" : "Cases I reported"} subtitle="Conduct records are confidential. Open a case only when you need to act on it.">
        <div className="max-w-xs mb-3">
          <Select label="Status" value={status} onChange={(e) => { setStatus(e.target.value); setPage(1); }}>
            <option value="">All</option><option value="Reported">Awaiting decision</option><option value="Decided">Decided</option>
            <option value="Appealed">Under appeal</option><option value="Dismissed">Dismissed</option><option value="Overturned">Overturned on appeal</option>
          </Select>
        </div>
        {q.isLoading && <p className="text-sm text-slate-500">Loading…</p>}
        {q.data?.items.length === 0 && <p className="text-sm text-slate-500">No cases.</p>}
        <ul className="divide-y divide-slate-100 dark:divide-slate-800">
          {q.data?.items.map((i) => (
            <li key={i.id} className="py-3 space-y-1">
              <div className="flex items-center justify-between gap-2">
                <span className="text-sm font-medium">{i.studentName} <span className="text-xs text-slate-500">{i.studentIdNumber}</span> · {CATEGORIES.find(([v]) => v === i.category)?.[1] ?? i.category} · {i.occurredOn}</span>
                <Badge variant={VARIANT[i.status] ?? "neutral"}>{i.status}</Badge>
              </div>
              <p className="text-sm">{i.description}</p>
              <p className="text-xs text-slate-500">Reported by {i.reportedByName}</p>
              {i.studentStatement && <p className="text-xs"><strong>Student's response:</strong> {i.studentStatement}</p>}
              {i.decidedByName && <p className="text-xs"><strong>{i.sanction === "None" ? "Closed" : i.sanction}</strong>{i.sanctionStart && i.sanctionEnd && <> {i.sanctionStart} to {i.sanctionEnd}</>} by {i.decidedByName}{i.decisionNotes && <> · {i.decisionNotes}</>}</p>}
              {i.appealGrounds && <p className="text-xs"><strong>Appeal:</strong> {i.appealGrounds}</p>}
              {i.status === "Reported" && isBoard && <DecisionForm i={i} />}
              {i.status === "Appealed" && canDecideAppeal && <AppealForm i={i} />}
            </li>
          ))}
        </ul>
        {q.data && q.data.total > PAGE_SIZE && (
          <div className="flex items-center justify-between pt-3 text-xs text-slate-600 dark:text-slate-400">
            <span>{q.data.total} cases</span>
            <div className="flex items-center gap-2">
              <Button size="sm" variant="outline" disabled={page <= 1} onClick={() => setPage(page - 1)}>Previous</Button>
              <span>Page {page} of {Math.ceil(q.data.total / PAGE_SIZE)}</span>
              <Button size="sm" variant="outline" disabled={page >= Math.ceil(q.data.total / PAGE_SIZE)} onClick={() => setPage(page + 1)}>Next</Button>
            </div>
          </div>
        )}
      </Card>
    </div>
  );
};
