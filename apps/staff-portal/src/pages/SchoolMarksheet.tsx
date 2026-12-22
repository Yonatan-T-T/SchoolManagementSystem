import React, { useEffect, useState } from "react";
import { Card, Badge, Button, Input, Modal, Select, Textarea, useToast } from "@sms/ui";
import {
  useMarksheet,
  useMarkActions,
  getApiErrorMessage,
  DESCRIPTIVE_RESULTS,
  descriptorLabel,
  type DescriptiveResult,
  type MarksheetPupilDto,
  type MarkEntry,
} from "@sms/api-client";
import { DataTable } from "../components/bits";

const cellInput = "w-16 rounded border border-slate-300 dark:border-slate-700 bg-transparent px-2 py-1 font-mono text-sm disabled:opacity-60";
const fmt = (n: number) => (Math.round(n * 100) / 100).toString();

/**
 * K-12 marks for one subject class: a mark per assessment (out of 100 in total), or in kindergarten a description per pupil.
 * Submitting locks the marks; after that a change goes to the registrar for approval.
 */
export const SchoolMarksheet: React.FC<{ sectionId: string }> = ({ sectionId }) => {
  const { toast } = useToast();
  const sheet = useMarksheet(sectionId);
  const actions = useMarkActions();
  // Unsaved edits: "gradeRecordId|componentId" -> typed text, and gradeRecordId -> description.
  const [edits, setEdits] = useState<Record<string, string>>({});
  const [descs, setDescs] = useState<Record<string, DescriptiveResult | "">>({});
  const [planOpen, setPlanOpen] = useState(false);
  const [plan, setPlan] = useState<{ name: string; max: string }[]>([]);
  const [changeFor, setChangeFor] = useState<MarksheetPupilDto | null>(null);
  const [changeMarks, setChangeMarks] = useState<Record<string, string>>({});
  const [changeDesc, setChangeDesc] = useState<DescriptiveResult | "">("");
  const [why, setWhy] = useState("");

  useEffect(() => { setEdits({}); setDescs({}); }, [sectionId]);

  const data = sheet.data;
  const components = data?.components ?? [];
  const dirty = Object.keys(edits).length + Object.keys(descs).length;

  const run = async (fn: () => Promise<unknown>, ok: string) => {
    try {
      await fn();
      toast.success(ok);
      return true;
    } catch (e) {
      toast.error(getApiErrorMessage(e));
      return false;
    }
  };

  const save = () => {
    if (!data) return;
    if (data.isKindergarten) {
      const descriptors = Object.entries(descs).map(([gradeRecordId, d]) => ({ gradeRecordId, descriptor: d === "" ? null : d }));
      return run(async () => { await actions.saveMarks.mutateAsync({ sectionId, descriptors }); setDescs({}); }, "Results saved.");
    }
    const marks: MarkEntry[] = [];
    for (const [key, text] of Object.entries(edits)) {
      const [gradeRecordId, componentId] = key.split("|");
      const trimmed = text.trim();
      const score = trimmed === "" ? null : Number(trimmed);
      if (score !== null && !Number.isFinite(score)) return toast.error("Marks must be numbers.");
      marks.push({ gradeRecordId, componentId, score });
    }
    return run(async () => { await actions.saveMarks.mutateAsync({ sectionId, marks }); setEdits({}); }, "Marks saved.");
  };

  const total = (p: MarksheetPupilDto) =>
    components.reduce((sum, c) => {
      const text = edits[`${p.gradeRecordId}|${c.id}`];
      const v = text !== undefined ? Number(text || 0) : (p.scores[c.id] ?? 0);
      return sum + (Number.isFinite(v) ? v : 0);
    }, 0);

  const openPlan = () => {
    setPlan(components.map((c) => ({ name: c.name, max: fmt(c.maxScore) })));
    setPlanOpen(true);
  };
  const planTotal = plan.reduce((s, c) => s + (Number(c.max) || 0), 0);

  const openChange = (p: MarksheetPupilDto) => {
    setChangeFor(p);
    setChangeMarks(Object.fromEntries(components.map((c) => [c.id, fmt(p.scores[c.id] ?? 0)])));
    setChangeDesc(p.descriptor ?? "");
    setWhy("");
  };
  const sendChange = () => {
    if (!changeFor) return;
    const marks = data?.isKindergarten ? undefined : components
      .filter((c) => Number(changeMarks[c.id]) !== (changeFor.scores[c.id] ?? 0))
      .map((c) => ({ componentId: c.id, score: Number(changeMarks[c.id]) }));
    return run(async () => {
      await actions.requestChange.mutateAsync({ gradeRecordId: changeFor.gradeRecordId, marks, descriptor: data?.isKindergarten && changeDesc ? changeDesc : undefined, justification: why.trim() });
      setChangeFor(null);
    }, "Mark change sent to the registrar for approval.");
  };

  const subtitle = !data ? undefined
    : data.isSubmitted ? "Submitted and locked. To correct a mark, ask for a change."
    : data.isKindergarten ? "Choose a description for each pupil, save, then submit when final."
    : `Out of 100: ${components.map((c) => `${c.name} ${fmt(c.maxScore)}`).join(", ")}. Enter 0 for a missed assessment.`;

  return (
    <Card
      title={data ? `Marks — ${data.title} · ${data.className} · ${data.semesterName}` : "Marks"}
      subtitle={subtitle}
      action={
        data && (
          <div className="flex flex-wrap gap-2">
            {data.canChangeAssessments && <Button size="sm" variant="outline" onClick={openPlan}>Change assessments</Button>}
            {data.canEdit && <Button size="sm" variant="primary" disabled={dirty === 0} isLoading={actions.saveMarks.isPending} onClick={save}>Save{dirty ? ` (${dirty})` : ""}</Button>}
            {data.canEdit && (
              <Button
                size="sm" variant="success" disabled={dirty > 0} isLoading={actions.submit.isPending}
                onClick={() => window.confirm("Submit these marks? You cannot change them afterwards without approval.") && run(() => actions.submit.mutateAsync(sectionId), "Marks submitted.")}
              >Submit marks</Button>
            )}
          </div>
        )
      }
    >
      <DataTable
        loading={sheet.isLoading}
        error={sheet.isError}
        rows={data?.pupils}
        rowKey={(p) => p.gradeRecordId}
        empty="No pupils take this subject class."
        columns={[
          { header: "Pupil", cell: (p) => <><span className="font-medium">{p.name}</span> <span className="text-xs text-slate-500">{p.studentIdNumber}</span></> },
          ...(data?.isKindergarten
            ? [{
                header: "Result",
                cell: (p: MarksheetPupilDto) => (
                  <select
                    className="rounded border border-slate-300 dark:border-slate-700 bg-transparent px-2 py-1 text-sm disabled:opacity-60"
                    disabled={p.isLocked || !data.canEdit}
                    value={descs[p.gradeRecordId] ?? p.descriptor ?? ""}
                    onChange={(e) => setDescs((d) => ({ ...d, [p.gradeRecordId]: e.target.value as DescriptiveResult | "" }))}
                  >
                    <option value="">—</option>
                    {DESCRIPTIVE_RESULTS.map((r) => <option key={r.value} value={r.value}>{r.label}</option>)}
                  </select>
                ),
              }]
            : [
                ...components.map((c) => ({
                  header: `${c.name} /${fmt(c.maxScore)}`,
                  cell: (p: MarksheetPupilDto) => {
                    const key = `${p.gradeRecordId}|${c.id}`;
                    return (
                      <input
                        className={cellInput}
                        inputMode="decimal"
                        disabled={p.isLocked || !data?.canEdit}
                        value={edits[key] ?? (p.scores[c.id] !== undefined ? fmt(p.scores[c.id]!) : "")}
                        onChange={(e) => setEdits((x) => ({ ...x, [key]: e.target.value }))}
                      />
                    );
                  },
                })),
                { header: "Total /100", cell: (p: MarksheetPupilDto) => <span className="font-mono font-semibold">{fmt(total(p))}</span> },
              ]),
          {
            header: "",
            cell: (p) =>
              p.hasPendingChange ? <Badge variant="warning">Change waiting</Badge>
                : p.isLocked ? <Button size="sm" variant="outline" onClick={() => openChange(p)}>Ask for change</Button>
                : !p.isComplete ? <Badge variant="neutral">Incomplete</Badge>
                : null,
          },
        ]}
      />

      <Modal
        isOpen={planOpen}
        onClose={() => setPlanOpen(false)}
        title="Assessments for this subject"
        footer={
          <>
            <Button variant="outline" size="sm" onClick={() => setPlanOpen(false)}>Cancel</Button>
            <Button
              variant="primary" size="sm" disabled={planTotal !== 100 || plan.some((c) => !c.name.trim())} isLoading={actions.setAssessments.isPending}
              onClick={async () => {
                if (await run(() => actions.setAssessments.mutateAsync({ sectionId, components: plan.map((c) => ({ name: c.name.trim(), maxScore: Number(c.max) })) }), "Assessments saved.")) setPlanOpen(false);
              }}
            >Save</Button>
          </>
        }
      >
        <div className="space-y-3">
          <p className="text-sm text-slate-600 dark:text-slate-400">
            Every class of this grade uses the same assessments for the subject this semester. They must add up to 100 and cannot change once marks are entered.
          </p>
          {plan.map((c, i) => (
            <div key={i} className="flex items-end gap-2">
              <div className="flex-1"><Input label={i === 0 ? "Assessment" : undefined} value={c.name} onChange={(e) => setPlan((p) => p.map((x, j) => (j === i ? { ...x, name: e.target.value } : x)))} /></div>
              <div className="w-24"><Input label={i === 0 ? "Out of" : undefined} inputMode="decimal" value={c.max} onChange={(e) => setPlan((p) => p.map((x, j) => (j === i ? { ...x, max: e.target.value } : x)))} /></div>
              <Button size="sm" variant="ghost" disabled={plan.length === 1} onClick={() => setPlan((p) => p.filter((_, j) => j !== i))}>Remove</Button>
            </div>
          ))}
          <div className="flex items-center justify-between">
            <Button size="sm" variant="outline" disabled={plan.length >= 10} onClick={() => setPlan((p) => [...p, { name: "", max: "0" }])}>Add assessment</Button>
            <span className={`text-sm font-semibold ${planTotal === 100 ? "text-emerald-600" : "text-rose-600"}`}>Total {fmt(planTotal)} / 100</span>
          </div>
        </div>
      </Modal>

      <Modal
        isOpen={changeFor !== null}
        onClose={() => setChangeFor(null)}
        title={`Mark change — ${changeFor?.name ?? ""}`}
        footer={
          <>
            <Button variant="outline" size="sm" onClick={() => setChangeFor(null)}>Cancel</Button>
            <Button variant="primary" size="sm" disabled={why.trim().length < 10} isLoading={actions.requestChange.isPending} onClick={sendChange}>Send for approval</Button>
          </>
        }
      >
        <div className="space-y-3">
          {data?.isKindergarten ? (
            <Select label={`Result (now: ${descriptorLabel(changeFor?.descriptor)})`} value={changeDesc} onChange={(e) => setChangeDesc(e.target.value as DescriptiveResult | "")}>
              <option value="">—</option>
              {DESCRIPTIVE_RESULTS.map((r) => <option key={r.value} value={r.value}>{r.label}</option>)}
            </Select>
          ) : (
            <div className="grid grid-cols-2 gap-2">
              {components.map((c) => (
                <Input key={c.id} label={`${c.name} (out of ${fmt(c.maxScore)})`} inputMode="decimal" value={changeMarks[c.id] ?? ""} onChange={(e) => setChangeMarks((m) => ({ ...m, [c.id]: e.target.value }))} />
              ))}
            </div>
          )}
          <Textarea label="Reason (at least 10 characters)" value={why} onChange={(e) => setWhy(e.target.value)} />
        </div>
      </Modal>
    </Card>
  );
};
