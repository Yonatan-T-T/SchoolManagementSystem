import React, { useState } from "react";
import { Card, Button, Badge, Select, Input, useToast } from "@sms/ui";
import { useRegistrarTransferCredits, useReviewTransferCreditMutation, useCourses, getApiErrorMessage, type TransferCreditDto } from "@sms/api-client";
import { DataTable, dateTime } from "../components/bits";

const Review: React.FC<{ t: TransferCreditDto; onDone: () => void }> = ({ t, onDone }) => {
  const { toast } = useToast();
  const courses = useCourses();
  const review = useReviewTransferCreditMutation();
  const [mapped, setMapped] = useState("");
  const [credits, setCredits] = useState(String(t.externalCredits));
  const [note, setNote] = useState("");

  const go = async (approve: boolean) => {
    try {
      await review.mutateAsync({ id: t.id, approve, mappedCourseId: mapped || undefined, creditsAwarded: approve ? Number(credits) : 0, note: note || undefined });
      toast.success(approve ? "Transfer credit approved." : "Request declined.");
      onDone();
    } catch (e) {
      toast.error(getApiErrorMessage(e));
    }
  };

  return (
    <div className="mt-4 border-t border-slate-200 dark:border-slate-800 pt-3 grid sm:grid-cols-4 gap-3 items-end">
      <Select label="Equivalent course (blank = elective)" value={mapped} onChange={(e) => setMapped(e.target.value)}>
        <option value="">Elective credit</option>
        {(courses.data ?? []).map((c) => <option key={c.courseId} value={c.courseId}>{c.code} — {c.title}</option>)}
      </Select>
      <Input label="Credits to award" type="number" min={1} max={30} value={credits} onChange={(e) => setCredits(e.target.value)} />
      <Input label="Note (required to decline)" value={note} onChange={(e) => setNote(e.target.value)} />
      <div className="flex gap-2">
        <Button size="sm" variant="success" disabled={review.isPending} onClick={() => go(true)}>Approve</Button>
        <Button size="sm" variant="danger" disabled={review.isPending || !note.trim()} onClick={() => go(false)}>Decline</Button>
      </div>
    </div>
  );
};

export const TransferCreditDesk: React.FC = () => {
  const [filter, setFilter] = useState("Pending");
  const [page, setPage] = useState(1);
  const list = useRegistrarTransferCredits(filter || undefined, page);
  const [open, setOpen] = useState<string>();
  const current = list.data?.items.find((t) => t.id === open);

  return (
    <Card
      title="Transfer credit"
      subtitle="Map outside courses to ours, or award elective credit. Capped at half the program."
      action={
        <select className="rounded border border-slate-300 dark:border-slate-700 bg-transparent px-2 py-1 text-sm" value={filter} onChange={(e) => { setFilter(e.target.value); setPage(1); }}>
          {["Pending", "Approved", "Rejected", ""].map((s) => <option key={s} value={s}>{s || "All"}</option>)}
        </select>
      }
    >
      <DataTable
        loading={list.isLoading}
        error={list.isError}
        rows={list.data?.items}
        paging={{ page, total: list.data?.total ?? 0, onPage: setPage }}
        rowKey={(t) => t.id}
        empty="No requests."
        columns={[
          { header: "Student", cell: (t) => `${t.studentName} (${t.studentIdNumber})` },
          { header: "Outside course", cell: (t) => <span>{t.externalCourseCode} — {t.externalCourseTitle}<div className="text-xs text-slate-500">{t.institution} · {t.externalCredits} cr · grade {t.externalGrade ?? "—"}</div></span> },
          { header: "Requested", cell: (t) => dateTime(t.submittedAtUtc) },
          { header: "Status", cell: (t) => <Badge variant={t.status === "Approved" ? "success" : t.status === "Rejected" ? "danger" : "warning"}>{t.status}</Badge> },
          { header: "", cell: (t) => t.status === "Pending" ? <Button size="sm" variant="outline" onClick={() => setOpen(open === t.id ? undefined : t.id)}>Review</Button> : null },
        ]}
      />
      {current && current.status === "Pending" && <Review key={current.id} t={current} onDone={() => setOpen(undefined)} />}
    </Card>
  );
};
