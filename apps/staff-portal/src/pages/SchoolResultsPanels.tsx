import React, { useEffect, useState } from "react";
import { Card, Badge, Button, Modal, Select, Textarea, ReportCardPrintLayout, useToast } from "@sms/ui";
import {
  useHomeroomClasses,
  useClassGroups,
  useResultSemesters,
  useClassResults,
  usePromotionList,
  usePendingResultSheets,
  useResultActions,
  useReportCard,
  getApiErrorMessage,
  CONDUCT_GRADES,
  PROMOTION_DECISIONS,
  descriptorLabel,
  promotionLabel,
  type ConductGrade,
  type PromotionDecision,
  type ResultSheetStatus,
  type ClassResultPupilDto,
  type PromotionPupilDto,
} from "@sms/api-client";
import { DataTable, dateTime } from "../components/bits";

const num = (n?: number | null) => (n === null || n === undefined ? "—" : (Math.round(n * 100) / 100).toString());
const statusBadge = (s?: ResultSheetStatus) =>
  s === "Approved" ? <Badge variant="success">Approved</Badge> : s === "Submitted" ? <Badge variant="warning">With the principal</Badge> : <Badge variant="neutral">With the homeroom teacher</Badge>;

const useRun = () => {
  const { toast } = useToast();
  return async (fn: () => Promise<unknown>, ok: string) => {
    try {
      await fn();
      toast.success(ok);
      return true;
    } catch (e) {
      toast.error(getApiErrorMessage(e));
      return false;
    }
  };
};

/** Asks for the principal's reason before sending results back. */
const SendBackModal: React.FC<{ open: boolean; onClose: () => void; onSend: (note: string) => Promise<boolean>; busy: boolean }> = ({ open, onClose, onSend, busy }) => {
  const [note, setNote] = useState("");
  return (
    <Modal
      isOpen={open}
      onClose={onClose}
      title="Send back to the homeroom teacher"
      footer={
        <>
          <Button size="sm" variant="outline" onClick={onClose}>Cancel</Button>
          <Button size="sm" variant="danger" disabled={!note.trim()} isLoading={busy} onClick={async () => { if (await onSend(note.trim())) { setNote(""); onClose(); } }}>Send back</Button>
        </>
      }
    >
      <Textarea label="What needs to change?" value={note} onChange={(e) => setNote(e.target.value)} />
    </Modal>
  );
};

/** A pupil's report card as the school sees it (staff are never blocked by unpaid fees). */
export const StaffReportCardModal: React.FC<{ studentId?: string; semesterId?: string; onClose: () => void }> = ({ studentId, semesterId, onClose }) => {
  const card = useReportCard({ staffStudentId: studentId }, studentId ? semesterId : undefined);
  return (
    <Modal isOpen={!!studentId} onClose={onClose} title="Report card" size="xl" footer={<Button size="sm" variant="outline" onClick={onClose}>Close</Button>}>
      {card.isLoading && <p className="text-sm text-slate-500">Loading…</p>}
      {card.isError && <p className="text-sm text-rose-600">{getApiErrorMessage(card.error, "The report card could not be loaded.")}</p>}
      {card.data && <ReportCardPrintLayout card={{ ...card.data, verificationUrl: undefined }} />}
    </Modal>
  );
};

/** One class's results for a semester: the homeroom teacher gives conduct and comments and sends them; the principal approves. */
export const ClassResultsPanel: React.FC<{ classId: string; semesterId: string }> = ({ classId, semesterId }) => {
  const run = useRun();
  const results = useClassResults(classId, semesterId);
  const actions = useResultActions();
  const [edits, setEdits] = useState<Record<string, { conduct?: ConductGrade | ""; comment?: string }>>({});
  const [sendBack, setSendBack] = useState(false);
  const [card, setCard] = useState<string>();
  useEffect(() => setEdits({}), [classId, semesterId]);

  const r = results.data;
  const dirty = Object.keys(edits).length;
  const subjects = r?.subjects ?? [];

  const save = () =>
    run(async () => {
      await actions.saveConduct.mutateAsync({
        classId, semesterId,
        pupils: Object.entries(edits).map(([studentId, e]) => {
          const p = r!.pupils.find((x) => x.studentId === studentId)!;
          const conduct = e.conduct === undefined ? p.conduct : e.conduct || null;
          return { studentId, conduct, comment: e.comment ?? p.comment ?? null };
        }),
      });
      setEdits({});
    }, "Conduct and comments saved.");

  return (
    <Card
      title={r ? `${r.className} — ${r.semesterName}` : "Results"}
      subtitle={r && <span className="flex flex-wrap items-center gap-2">{statusBadge(r.status)} {r.approvedAtUtc && <span>Approved {dateTime(r.approvedAtUtc)}</span>}</span>}
      action={
        r && (
          <div className="flex flex-wrap gap-2">
            {r.canEdit && <Button size="sm" variant="primary" disabled={dirty === 0} isLoading={actions.saveConduct.isPending} onClick={save}>Save{dirty ? ` (${dirty})` : ""}</Button>}
            {r.canEdit && (
              <Button size="sm" variant="success" disabled={dirty > 0 || r.missing.length > 0} isLoading={actions.submit.isPending}
                onClick={() => run(() => actions.submit.mutateAsync({ classId, semesterId }), "Results sent to the principal.")}>Send to principal</Button>
            )}
            {r.canApprove && <Button size="sm" variant="outline" onClick={() => setSendBack(true)}>Send back</Button>}
            {r.canApprove && (
              <Button size="sm" variant="success" isLoading={actions.approve.isPending}
                onClick={() => window.confirm("Approve these results? Report cards become visible to pupils and guardians.") && run(() => actions.approve.mutateAsync({ classId, semesterId }), "Results approved. Families have been told.")}>Approve</Button>
            )}
          </div>
        )
      }
    >
      {r?.returnNote && r.status === "Draft" && <p className="mb-3 rounded-lg bg-amber-50 dark:bg-amber-950/40 p-3 text-sm text-amber-900 dark:text-amber-200">Sent back by the principal: {r.returnNote}</p>}
      {r && r.missing.length > 0 && (
        <ul className="mb-3 list-disc pl-5 text-sm text-slate-600 dark:text-slate-400">{r.missing.map((m) => <li key={m}>{m}</li>)}</ul>
      )}
      <DataTable
        loading={results.isLoading}
        error={results.isError}
        rows={r?.pupils}
        rowKey={(p) => p.studentId}
        empty="No pupils in this class's subjects this semester."
        columns={[
          { header: "Pupil", cell: (p: ClassResultPupilDto) => <span className="font-medium whitespace-nowrap">{p.name}</span> },
          ...subjects.map((s, i) => ({
            header: s.code,
            cell: (p: ClassResultPupilDto) => <span className={`font-mono ${s.submitted ? "" : "text-slate-400"}`}>{r!.isKindergarten ? descriptorLabel(p.descriptors[i]) : num(p.marks[i])}</span>,
          })),
          ...(r?.isKindergarten ? [] : [
            { header: "Average", cell: (p: ClassResultPupilDto) => <span className="font-mono font-semibold">{num(p.average)}</span> },
            ...(r?.showRank ? [{ header: "Rank", cell: (p: ClassResultPupilDto) => p.rank ?? "—" }] : []),
          ]),
          { header: "Absent", cell: (p: ClassResultPupilDto) => p.daysAbsent },
          {
            header: "Conduct",
            cell: (p: ClassResultPupilDto) => (
              <select
                className="rounded border border-slate-300 dark:border-slate-700 bg-transparent px-2 py-1 text-sm disabled:opacity-60"
                disabled={!r?.canEdit}
                value={edits[p.studentId]?.conduct ?? p.conduct ?? ""}
                onChange={(e) => setEdits((x) => ({ ...x, [p.studentId]: { ...x[p.studentId], conduct: e.target.value as ConductGrade | "" } }))}
              >
                <option value="">—</option>
                {CONDUCT_GRADES.map((c) => <option key={c.value} value={c.value}>{c.value}</option>)}
              </select>
            ),
          },
          {
            header: "Comment",
            cell: (p: ClassResultPupilDto) => (
              <input
                className="w-56 rounded border border-slate-300 dark:border-slate-700 bg-transparent px-2 py-1 text-sm disabled:opacity-60"
                disabled={!r?.canEdit}
                maxLength={500}
                value={edits[p.studentId]?.comment ?? p.comment ?? ""}
                onChange={(e) => setEdits((x) => ({ ...x, [p.studentId]: { ...x[p.studentId], comment: e.target.value } }))}
              />
            ),
          },
          {
            header: "",
            cell: (p: ClassResultPupilDto) => r?.status === "Approved" ? <Button size="sm" variant="outline" onClick={() => setCard(p.studentId)}>Report card</Button> : null,
          },
        ]}
      />
      {r && subjects.some((s) => !s.submitted) && <p className="mt-2 text-xs text-slate-500">Grey marks are not submitted yet.</p>}
      <SendBackModal open={sendBack} onClose={() => setSendBack(false)} busy={actions.sendBack.isPending}
        onSend={(note) => run(() => actions.sendBack.mutateAsync({ classId, semesterId, note }), "Sent back to the homeroom teacher.")} />
      <StaffReportCardModal studentId={card} semesterId={semesterId} onClose={() => setCard(undefined)} />
    </Card>
  );
};

/** The year's promotion list: proposed from the year average, reviewed by the homeroom teacher, approved by the principal. */
export const PromotionPanel: React.FC<{ classId: string }> = ({ classId }) => {
  const run = useRun();
  const list = usePromotionList(classId);
  const actions = useResultActions();
  const [edits, setEdits] = useState<Record<string, { decision?: PromotionDecision; note?: string }>>({});
  const [sendBack, setSendBack] = useState(false);
  useEffect(() => setEdits({}), [classId]);

  const l = list.data;
  const dirty = Object.keys(edits).length;
  const choices = PROMOTION_DECISIONS.filter((d) => (l?.isFinalGrade ? d.value === "Completed" || d.value === "Repeats" : d.value !== "Completed"));

  const save = () =>
    run(async () => {
      await actions.savePromotion.mutateAsync({
        classId,
        pupils: Object.entries(edits).map(([studentId, e]) => {
          const p = l!.pupils.find((x) => x.studentId === studentId)!;
          return { studentId, decision: e.decision ?? p.decision, note: e.note ?? p.note ?? null };
        }),
      });
      setEdits({});
    }, "Promotion list saved.");

  return (
    <Card
      title={l ? `Promotion — ${l.className}, ${l.yearName}` : "Promotion"}
      subtitle={l && <span className="flex flex-wrap items-center gap-2">{statusBadge(l.status)} <span>Pass mark {num(l.passMark)} (year average). {l.isFinalGrade ? "Grade 12 pupils who pass complete school." : `Promoted pupils move to ${l.nextGradeName ?? "the next grade"}.`}</span></span>}
      action={
        l && (
          <div className="flex flex-wrap gap-2">
            {l.canEdit && <Button size="sm" variant="primary" disabled={dirty === 0} isLoading={actions.savePromotion.isPending} onClick={save}>Save{dirty ? ` (${dirty})` : ""}</Button>}
            {l.canEdit && (
              <Button size="sm" variant="success" disabled={dirty > 0 || l.missing.length > 0} isLoading={actions.submitPromotion.isPending}
                onClick={() => run(() => actions.submitPromotion.mutateAsync(classId), "Promotion list sent to the principal.")}>Send to principal</Button>
            )}
            {l.canApprove && <Button size="sm" variant="outline" onClick={() => setSendBack(true)}>Send back</Button>}
            {l.canApprove && (
              <Button size="sm" variant="success" isLoading={actions.approvePromotion.isPending}
                onClick={() => window.confirm("Approve the promotion list? Promoted pupils move to the next grade and Grade 12 pupils who pass are marked as having completed school.") &&
                  run(async () => {
                    const o = await actions.approvePromotion.mutateAsync(classId);
                    return o;
                  }, "Promotion approved. Pupils have been moved and families told.")}>Approve</Button>
            )}
          </div>
        )
      }
    >
      {l?.returnNote && l.status === "Draft" && <p className="mb-3 rounded-lg bg-amber-50 dark:bg-amber-950/40 p-3 text-sm text-amber-900 dark:text-amber-200">Sent back by the principal: {l.returnNote}</p>}
      {l && l.missing.length > 0 && <ul className="mb-3 list-disc pl-5 text-sm text-slate-600 dark:text-slate-400">{l.missing.map((m) => <li key={m}>{m}</li>)}</ul>}
      <DataTable
        loading={list.isLoading}
        error={list.isError}
        rows={l?.pupils}
        rowKey={(p) => p.studentId}
        empty="No pupils in this class."
        columns={[
          { header: "Pupil", cell: (p: PromotionPupilDto) => <span className="font-medium whitespace-nowrap">{p.name}</span> },
          ...(l?.semesterNames ?? []).map((name, i) => ({ header: name, cell: (p: PromotionPupilDto) => <span className="font-mono">{num(p.semesterAverages[i])}</span> })),
          { header: "Year average", cell: (p: PromotionPupilDto) => <span className="font-mono font-semibold">{num(p.yearAverage)}</span> },
          { header: "Proposed", cell: (p: PromotionPupilDto) => promotionLabel(p.proposed) },
          {
            header: "Decision",
            cell: (p: PromotionPupilDto) => (
              <select
                className="rounded border border-slate-300 dark:border-slate-700 bg-transparent px-2 py-1 text-sm disabled:opacity-60"
                disabled={!l?.canEdit}
                value={edits[p.studentId]?.decision ?? p.decision}
                onChange={(e) => setEdits((x) => ({ ...x, [p.studentId]: { ...x[p.studentId], decision: e.target.value as PromotionDecision } }))}
              >
                {choices.map((c) => <option key={c.value} value={c.value}>{c.label}</option>)}
              </select>
            ),
          },
          {
            header: "Note",
            cell: (p: PromotionPupilDto) => (
              <input
                className="w-48 rounded border border-slate-300 dark:border-slate-700 bg-transparent px-2 py-1 text-sm disabled:opacity-60"
                disabled={!l?.canEdit}
                maxLength={300}
                value={edits[p.studentId]?.note ?? p.note ?? ""}
                onChange={(e) => setEdits((x) => ({ ...x, [p.studentId]: { ...x[p.studentId], note: e.target.value } }))}
              />
            ),
          },
        ]}
      />
      <SendBackModal open={sendBack} onClose={() => setSendBack(false)} busy={actions.sendBackPromotion.isPending}
        onSend={(note) => run(() => actions.sendBackPromotion.mutateAsync({ classId, note }), "Sent back to the homeroom teacher.")} />
    </Card>
  );
};

/** Picks a semester of the class's year (defaults to the current one) and shows its results, plus the promotion list. */
const ClassResultsBrowser: React.FC<{ classId: string; picker?: React.ReactNode }> = ({ classId, picker }) => {
  const semesters = useResultSemesters(classId);
  const [semesterId, setSemesterId] = useState<string>();
  const [view, setView] = useState<"semester" | "promotion">("semester");
  useEffect(() => {
    const list = semesters.data ?? [];
    if (list.length && !list.some((s) => s.id === semesterId)) setSemesterId((list.find((s) => s.isCurrent) ?? list[0]).id);
  }, [semesters.data, semesterId]);

  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-end gap-3">
        {picker}
        <div className="w-64">
          <Select label="Results for" value={view === "promotion" ? "promotion" : semesterId ?? ""} onChange={(e) => {
            if (e.target.value === "promotion") setView("promotion");
            else { setView("semester"); setSemesterId(e.target.value); }
          }}>
            {(semesters.data ?? []).filter((s) => s.hasSubjects).map((s) => <option key={s.id} value={s.id}>{s.name} — {s.status === "Approved" ? "approved" : s.status === "Submitted" ? "with the principal" : "in progress"}</option>)}
            <option value="promotion">Year-end promotion</option>
          </Select>
        </div>
      </div>
      {view === "semester" && semesterId && <ClassResultsPanel classId={classId} semesterId={semesterId} />}
      {view === "promotion" && <PromotionPanel classId={classId} />}
    </div>
  );
};

/** Teacher workspace: the homeroom teacher's class results and promotion. Shown only to teachers with a homeroom class. */
export const HomeroomResults: React.FC = () => {
  const classes = useHomeroomClasses();
  const [classId, setClassId] = useState<string>();
  useEffect(() => {
    if (!classId && classes.data?.length) setClassId(classes.data[0].id);
  }, [classes.data, classId]);
  if (!classes.data?.length || !classId) return null;
  return (
    <Card title="Homeroom results" subtitle="When every subject's marks are in, give conduct and a comment for each pupil and send the results to the principal.">
      <ClassResultsBrowser
        classId={classId}
        picker={classes.data.length > 1 && (
          <div className="w-56">
            <Select label="Class" value={classId} onChange={(e) => setClassId(e.target.value)}>
              {classes.data.map((c) => <option key={c.id} value={c.id}>{c.displayName}</option>)}
            </Select>
          </div>
        )}
      />
    </Card>
  );
};

/** Principal (and leaders, registrar): results waiting for approval, and any class's results and report cards. */
export const ResultsApprovalPage: React.FC = () => {
  const pending = usePendingResultSheets();
  const classes = useClassGroups();
  const [classId, setClassId] = useState<string>();
  const [focus, setFocus] = useState<{ classId: string; semesterId?: string | null } | null>(null);
  useEffect(() => {
    if (!classId && classes.data?.length) setClassId(classes.data[0].id);
  }, [classes.data, classId]);

  return (
    <div className="space-y-6">
      <Card title="Waiting for approval" subtitle="Results and promotion lists sent by homeroom teachers.">
        <DataTable
          loading={pending.isLoading}
          error={pending.isError}
          rows={pending.data}
          rowKey={(p) => `${p.classGroupId}-${p.semesterId ?? "year"}`}
          empty="Nothing is waiting for approval."
          columns={[
            { header: "Class", cell: (p) => <span className="font-medium">{p.className}</span> },
            { header: "For", cell: (p) => p.period },
            { header: "Sent by", cell: (p) => p.submittedBy ?? "—" },
            { header: "Sent", cell: (p) => dateTime(p.submittedAtUtc) },
            { header: "", cell: (p) => <Button size="sm" variant="outline" onClick={() => setFocus({ classId: p.classGroupId, semesterId: p.semesterId })}>Review</Button> },
          ]}
        />
      </Card>

      {focus && (
        <div className="space-y-2">
          <div className="flex justify-end"><Button size="sm" variant="ghost" onClick={() => setFocus(null)}>Close review</Button></div>
          {focus.semesterId ? <ClassResultsPanel classId={focus.classId} semesterId={focus.semesterId} /> : <PromotionPanel classId={focus.classId} />}
        </div>
      )}

      <Card title="All classes" subtitle="Look up any class's results and print report cards.">
        {classes.data && classes.data.length === 0 && <p className="text-sm text-slate-500">There are no classes this year.</p>}
        {classId && (
          <ClassResultsBrowser
            classId={classId}
            picker={
              <div className="w-56">
                <Select label="Class" value={classId} onChange={(e) => setClassId(e.target.value)}>
                  {(classes.data ?? []).map((c) => <option key={c.id} value={c.id}>{c.displayName}</option>)}
                </Select>
              </div>
            }
          />
        )}
      </Card>
    </div>
  );
};
