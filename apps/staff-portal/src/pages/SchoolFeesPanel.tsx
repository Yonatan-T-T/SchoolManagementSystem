import React, { useState } from "react";
import { Card, Badge, Button, Input, Modal, Select, useToast } from "@sms/ui";
import {
  useMonthlyFees,
  useMonthBills,
  useMonthlyFeeActions,
  getApiErrorMessage,
  type GradeFeeDto,
  type MonthBillDto,
} from "@sms/api-client";
import { DataTable, Metric, money } from "../components/bits";

/** "2026-09-01" → "10 Sep 2026" without time-zone shifts. */
const day = (iso?: string | null) => {
  if (!iso) return "—";
  const [y, m, d] = iso.split("-").map(Number);
  return new Date(y, m - 1, d).toLocaleDateString(undefined, { day: "numeric", month: "short", year: "numeric" });
};
const tenthOf = (month: string) => `${month.slice(0, 8)}10`;
const statusBadge = (b: MonthBillDto) =>
  b.status === "PaidInFull" ? <Badge variant="success">Paid</Badge>
  : b.isOverdue ? <Badge variant="danger">Overdue</Badge>
  : b.status === "PartiallyPaid" ? <Badge variant="warning">Part paid</Badge>
  : <Badge variant="neutral">Open</Badge>;

const FeeModal: React.FC<{ grade?: GradeFeeDto; yearName: string; onClose: () => void; onSave: (v: { monthly: number; registration: number; late: number }) => Promise<boolean>; busy: boolean }> =
  ({ grade, yearName, onClose, onSave, busy }) => {
    const [monthly, setMonthly] = useState("");
    const [registration, setRegistration] = useState("");
    const [late, setLate] = useState("");
    React.useEffect(() => {
      if (!grade) return;
      setMonthly(grade.isSet ? String(grade.monthlyFee) : "");
      setRegistration(grade.isSet ? String(grade.registrationFee) : "");
      setLate(String(grade.latePenaltyPercentage));
    }, [grade]);
    const valid = [monthly, registration, late].every((v) => v.trim() !== "" && Number(v) >= 0) && Number(late) <= 100;
    return (
      <Modal
        isOpen={!!grade}
        onClose={onClose}
        title={grade ? `${grade.gradeName} fees, ${yearName}` : ""}
        footer={
          <>
            <Button size="sm" variant="outline" onClick={onClose}>Cancel</Button>
            <Button size="sm" variant="primary" disabled={!valid} isLoading={busy}
              onClick={async () => { if (await onSave({ monthly: Number(monthly), registration: Number(registration), late: Number(late) })) onClose(); }}>
              Save
            </Button>
          </>
        }
      >
        <div className="space-y-3">
          <Input label="Monthly fee (ETB)" inputMode="decimal" value={monthly} onChange={(e) => setMonthly(e.target.value)} />
          <Input label="Registration fee for the year (ETB)" inputMode="decimal" value={registration} onChange={(e) => setRegistration(e.target.value)} />
          <Input label="Late fee (% of what is unpaid after the due date)" inputMode="decimal" value={late} onChange={(e) => setLate(e.target.value)} />
          <p className="text-xs text-slate-500">Bills already issued keep their amount. A new fee applies from the next month's bills.</p>
        </div>
      </Modal>
    );
  };

const DiscountModal: React.FC<{ bill?: MonthBillDto; monthLabel: string; onClose: () => void; onSave: (amount: number, reason: string) => Promise<boolean>; busy: boolean }> =
  ({ bill, monthLabel, onClose, onSave, busy }) => {
    const [amount, setAmount] = useState("");
    const [reason, setReason] = useState("");
    React.useEffect(() => { setAmount(""); setReason(""); }, [bill]);
    const n = Number(amount);
    const valid = n > 0 && !!bill && n <= bill.unpaid && reason.trim().length > 0;
    return (
      <Modal
        isOpen={!!bill}
        onClose={onClose}
        title={bill ? `Discount for ${bill.pupilName}, ${monthLabel}` : ""}
        footer={
          <>
            <Button size="sm" variant="outline" onClick={onClose}>Cancel</Button>
            <Button size="sm" variant="primary" disabled={!valid} isLoading={busy}
              onClick={async () => { if (await onSave(n, reason.trim())) onClose(); }}>
              Apply discount
            </Button>
          </>
        }
      >
        <div className="space-y-3">
          <p className="text-sm text-slate-600 dark:text-slate-300">Still to pay on this bill: <span className="font-mono">{money(bill?.unpaid)}</span></p>
          <Input label="Amount (ETB)" inputMode="decimal" value={amount} onChange={(e) => setAmount(e.target.value)} />
          <Input label="Reason" placeholder="For example: sibling discount" value={reason} onChange={(e) => setReason(e.target.value)} />
          <p className="text-xs text-slate-500">The discount is recorded as a waiver with your name. It comes off this bill and the family's balance.</p>
        </div>
      </Modal>
    );
  };

/** K-12: each grade's monthly fee, the month's bills, late fees and discounts. Shown on the finance page instead of per-credit fees. */
export const SchoolFeesPanel: React.FC = () => {
  const { toast } = useToast();
  const [yearId, setYearId] = useState<string | undefined>();
  const fees = useMonthlyFees(yearId);
  const data = fees.data;
  const [month, setMonth] = useState<string | undefined>();
  const bills = useMonthBills(data?.yearId, month);
  const actions = useMonthlyFeeActions();
  const [editing, setEditing] = useState<GradeFeeDto | undefined>();
  const [generating, setGenerating] = useState<string | undefined>();
  const [dueDate, setDueDate] = useState("");
  const [discounting, setDiscounting] = useState<MonthBillDto | undefined>();

  const ok = async (fn: () => Promise<unknown>, message: (r: never) => string) => {
    try {
      toast.success(message((await fn()) as never));
      return true;
    } catch (e) {
      toast.error(getApiErrorMessage(e));
      return false;
    }
  };

  if (fees.isLoading) return <Card title="Monthly school fees"><p className="text-sm text-slate-500">Loading…</p></Card>;
  if (fees.isError || !data)
    return <Card title="Monthly school fees"><p className="text-sm text-rose-600">{getApiErrorMessage(fees.error, "The school fees could not be loaded.")}</p></Card>;

  const monthLabel = (m?: string) => data.months.find((x) => x.month === m)?.label ?? "";
  const missing = data.grades.filter((g) => g.pupils > 0 && !g.isSet);

  return (
    <div className="space-y-6">
      <Card
        title="Monthly school fees"
        subtitle="Each grade pays a fixed fee every month and a registration fee once a year."
        action={
          data.years.length > 1 ? (
            <div className="w-48">
              <Select label="School year" value={data.yearId} onChange={(e) => { setYearId(e.target.value); setMonth(undefined); }}>
                {data.years.map((y) => <option key={y.id} value={y.id}>{y.name}{y.isActive ? " (current)" : ""}</option>)}
              </Select>
            </div>
          ) : undefined
        }
      >
        {missing.length > 0 && (
          <p className="mb-3 text-sm text-amber-700 dark:text-amber-400">
            No fee is set yet for {missing.map((g) => g.gradeName).join(", ")}. Pupils in these grades are not billed until it is.
          </p>
        )}
        <DataTable
          rows={data.grades}
          rowKey={(g) => g.programId}
          empty="No grades are set up yet. The registrar sets up the grades first."
          columns={[
            { header: "Grade", cell: (g) => g.gradeName },
            { header: "Pupils", cell: (g) => g.pupils },
            { header: "Monthly fee", cell: (g) => (g.isSet ? <span className="font-mono">{money(g.monthlyFee)}</span> : <span className="text-slate-400">Not set</span>) },
            { header: "Registration fee", cell: (g) => (g.isSet ? <span className="font-mono">{money(g.registrationFee)}</span> : "—") },
            { header: "Late fee", cell: (g) => (g.isSet ? `${g.latePenaltyPercentage}%` : "—") },
            { header: "", cell: (g) => <Button size="sm" variant="outline" onClick={() => setEditing(g)}>{g.isSet ? "Change" : "Set fee"}</Button> },
          ]}
        />
      </Card>

      <Card
        title={`Bills by month, ${data.yearName}`}
        subtitle="Bills are due on the 10th of their month unless you choose another day. Running a month again bills only pupils not billed yet."
        action={
          <Button size="sm" variant="danger" isLoading={actions.lateFees.isPending}
            onClick={() =>
              window.confirm("Add the late fee to every monthly bill that is still unpaid after its due date? Each bill gets a late fee only once.") &&
              ok(() => actions.lateFees.mutateAsync(), (r: { bills: number; total: number }) =>
                r.bills ? `Late fees added to ${r.bills} bills (${money(r.total)}).` : "No bill needed a late fee.")
            }>
            Add late fees
          </Button>
        }
      >
        <DataTable
          rows={data.months}
          rowKey={(m) => m.month}
          columns={[
            { header: "Month", cell: (m) => m.label },
            { header: "Bills", cell: (m) => m.bills },
            { header: "Billed", cell: (m) => <span className="font-mono">{money(m.billed)}</span> },
            { header: "Paid", cell: (m) => <span className="font-mono">{money(m.paid)}</span> },
            { header: "Still to pay", cell: (m) => <span className="font-mono">{money(m.outstanding)}</span> },
            { header: "Late fees", cell: (m) => (m.lateFees ? <span className="font-mono">{money(m.lateFees)}</span> : "—") },
            {
              header: "",
              cell: (m) => (
                <div className="flex gap-2 justify-end">
                  {m.bills > 0 && <Button size="sm" variant="outline" onClick={() => setMonth(m.month)}>View bills</Button>}
                  <Button size="sm" variant={m.bills ? "outline" : "primary"} onClick={() => { setGenerating(m.month); setDueDate(tenthOf(m.month)); }}>
                    {m.bills ? "Bill new pupils" : "Generate bills"}
                  </Button>
                </div>
              ),
            },
          ]}
        />
      </Card>

      {month && (
        <Card title={`Bills for ${monthLabel(month)}`} action={<Button size="sm" variant="outline" onClick={() => setMonth(undefined)}>Close</Button>}>
          {bills.data && (
            <div className="grid grid-cols-2 lg:grid-cols-4 gap-4 mb-4">
              <Metric label="Bills" value={bills.data.length} />
              <Metric label="Paid in full" value={bills.data.filter((b) => b.status === "PaidInFull").length} />
              <Metric label="Overdue" value={bills.data.filter((b) => b.isOverdue).length} />
              <Metric label="Still to pay" value={money(bills.data.reduce((t, b) => t + b.unpaid, 0))} />
            </div>
          )}
          <DataTable
            loading={bills.isLoading}
            error={bills.isError}
            rows={bills.data}
            rowKey={(b) => b.invoiceId}
            empty="No bills for this month."
            columns={[
              { header: "Pupil", cell: (b) => `${b.pupilName} (${b.studentIdNumber})` },
              { header: "Grade", cell: (b) => b.gradeName },
              { header: "Amount", cell: (b) => <span className="font-mono">{money(b.amount)}</span> },
              { header: "Paid", cell: (b) => <span className="font-mono">{money(b.paid)}</span> },
              { header: "Still to pay", cell: (b) => <span className="font-mono">{money(b.unpaid)}</span> },
              { header: "Discount", cell: (b) => (b.discounts ? <span className="font-mono">{money(b.discounts)}</span> : "—") },
              { header: "Due", cell: (b) => day(b.dueDate) },
              { header: "Status", cell: statusBadge },
              { header: "", cell: (b) => (b.unpaid > 0 ? <Button size="sm" variant="outline" onClick={() => setDiscounting(b)}>Discount</Button> : null) },
            ]}
          />
        </Card>
      )}

      <FeeModal
        grade={editing}
        yearName={data.yearName}
        busy={actions.setFee.isPending}
        onClose={() => setEditing(undefined)}
        onSave={(v) =>
          ok(() => actions.setFee.mutateAsync({
            programId: editing!.programId, academicCalendarYearId: data.yearId,
            monthlyFee: v.monthly, registrationFee: v.registration, latePenaltyPercentage: v.late,
          }), () => `${editing!.gradeName} fees saved.`)
        }
      />

      <Modal
        isOpen={!!generating}
        onClose={() => setGenerating(undefined)}
        title={`Generate bills for ${monthLabel(generating)}`}
        footer={
          <>
            <Button size="sm" variant="outline" onClick={() => setGenerating(undefined)}>Cancel</Button>
            <Button size="sm" variant="primary" isLoading={actions.generate.isPending} disabled={!dueDate || (!!generating && dueDate < generating)}
              onClick={async () => {
                const done = await ok(
                  () => actions.generate.mutateAsync({ academicCalendarYearId: data.yearId, month: generating!, dueDate }),
                  (r: { created: number; alreadyBilled: number; notInAClass: number; gradesWithoutFee: string[]; totalBilled: number }) =>
                    [
                      `${r.created} bills issued (${money(r.totalBilled)}).`,
                      r.alreadyBilled ? `${r.alreadyBilled} pupils already had a bill.` : "",
                      r.gradesWithoutFee.length ? `Not billed, no fee set: ${r.gradesWithoutFee.join(", ")}.` : "",
                      r.notInAClass ? `${r.notInAClass} pupils are not in a class this month and were not billed.` : "",
                    ].filter(Boolean).join(" "),
                );
                if (done) { setMonth(generating); setGenerating(undefined); }
              }}>
              Generate bills
            </Button>
          </>
        }
      >
        <div className="space-y-3">
          <p className="text-sm text-slate-600 dark:text-slate-300">
            Every pupil in a class this month gets a bill for their class's grade fee. A pupil's first bill of the year also has the registration fee.
            Guardians are told the bill is ready.
          </p>
          <Input label="Due date" type="date" value={dueDate} onChange={(e) => setDueDate(e.target.value)} />
        </div>
      </Modal>

      <DiscountModal
        bill={discounting}
        monthLabel={monthLabel(month)}
        busy={actions.waive.isPending}
        onClose={() => setDiscounting(undefined)}
        onSave={(amount, reason) =>
          ok(() => actions.waive.mutateAsync({ studentId: discounting!.studentId, semesterId: discounting!.semesterId, invoiceId: discounting!.invoiceId, amount, reason }),
            () => `Discount of ${money(amount)} applied.`)
        }
      />
    </div>
  );
};
