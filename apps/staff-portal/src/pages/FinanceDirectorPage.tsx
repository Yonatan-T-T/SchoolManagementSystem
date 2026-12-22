import React, { useState } from "react";
import { Card, Button, Input, Select, useToast } from "@sms/ui";
import {
  useAccountsReceivableAging,
  useRevenueReport,
  useFeeStructures,
  useSemesterLookup,
  useGenerateSemesterInvoicesMutation,
  useEvaluateFinancialHoldsMutation,
  useInstitution,
  getApiErrorMessage,
} from "@sms/api-client";
import { DataTable, Metric, money } from "../components/bits";
import { SchoolFeesPanel } from "./SchoolFeesPanel";

export const FinanceDirectorPage: React.FC = () => {
  const { toast } = useToast();
  const institution = useInstitution();
  // Per-credit fees and semester invoices are how a university bills; a school bills a monthly fee per grade instead.
  const perCredit = institution.has("PerCreditBilling");
  const monthly = institution.has("MonthlyBilling");
  const semesters = useSemesterLookup();
  const [semesterId, setSemesterId] = useState("");
  const aging = useAccountsReceivableAging();
  const revenue = useRevenueReport(semesterId || undefined);
  const fees = useFeeStructures();
  const generate = useGenerateSemesterInvoicesMutation();
  const holds = useEvaluateFinancialHoldsMutation();
  const [threshold, setThreshold] = useState("");

  const run = async (fn: () => Promise<unknown>, ok: (r: unknown) => string) => {
    try {
      toast.success(ok(await fn()));
    } catch (e) {
      toast.error(getApiErrorMessage(e));
    }
  };

  const a = aging.data;
  const cur = a?.currency ?? "ETB";
  const r = revenue.data;

  return (
    <div className="space-y-6">
      <div className="grid grid-cols-2 lg:grid-cols-4 gap-4">
        <Metric label="Total outstanding" value={money(a?.totalOutstanding, cur)} hint={monthly ? "Includes bills not due yet" : undefined} />
        <Metric label="0–30 days" value={money(a?.currentBucket_0_30, cur)} />
        <Metric label="31–60 days" value={money(a?.bucket_31_60, cur)} />
        <Metric label="Over 60 days" value={money((a?.bucket_61_90 ?? 0) + (a?.bucket_Over_90 ?? 0), cur)} />
      </div>

      <Card title="Revenue" subtitle="Billed vs collected vs waived">
        <div className="max-w-xs mb-4">
          <Select label="Semester" value={semesterId} onChange={(e) => setSemesterId(e.target.value)}>
            <option value="">All semesters</option>
            {(semesters.data ?? []).map((s) => (
              <option key={s.semesterId} value={s.semesterId}>
                {s.name}
              </option>
            ))}
          </Select>
        </div>
        <div className="grid grid-cols-2 lg:grid-cols-5 gap-4">
          <Metric label="Billed" value={money(r?.totalBilled, r?.currency)} />
          <Metric label="Collected" value={money(r?.totalCollected, r?.currency)} />
          <Metric label="Waived" value={money(r?.totalWaived, r?.currency)} />
          <Metric label="Outstanding" value={money(r?.outstandingBalance, r?.currency)} />
          <Metric label="Collection rate" value={`${(r?.collectionRatePercentage ?? 0).toFixed(1)}%`} />
        </div>
      </Card>

      <Card title="Overdue accounts">
        <DataTable
          loading={aging.isLoading}
          error={aging.isError}
          rows={a?.overdueStudents}
          rowKey={(s) => s.studentId}
          empty="No overdue accounts."
          columns={[
            { header: "Student", cell: (s) => `${s.fullName} (${s.studentIdNumber})` },
            { header: "Program", cell: (s) => s.programName },
            { header: "Balance", cell: (s) => <span className="font-mono">{money(s.totalBalance, cur)}</span> },
            { header: "Days overdue", cell: (s) => s.daysOverdue },
            { header: "Hold", cell: (s) => (s.hasFinancialHold ? "Yes" : "No") },
          ]}
        />
      </Card>

      {monthly && <SchoolFeesPanel />}

      {perCredit && (
      <Card title="Fee structures">
        <DataTable
          loading={fees.isLoading}
          error={fees.isError}
          rows={fees.data}
          rowKey={(f) => f.id}
          empty="No fee structure is configured. Registration is blocked for programs without one."
          columns={[
            { header: "Program", cell: (f) => f.programName },
            { header: "Academic year", cell: (f) => f.academicYearName },
            { header: "Per credit", cell: (f) => money(f.perCreditRate, f.currency) },
            { header: "Registration fee", cell: (f) => money(f.registrationFee, f.currency) },
            { header: "Lab rate", cell: (f) => money(f.labFeeRate, f.currency) },
            { header: "Late penalty", cell: (f) => `${f.latePenaltyPercentage}%` },
          ]}
        />
      </Card>
      )}

      <Card title="Month-end actions" subtitle="These change student accounts; they are recorded in the audit log.">
        <div className="grid grid-cols-1 lg:grid-cols-2 gap-6">
          {perCredit && (
          <div className="space-y-2">
            <p className="text-sm font-semibold">Generate semester invoices</p>
            <p className="text-xs text-slate-500">Uses the semester selected above.</p>
            <Button
              variant="primary"
              size="sm"
              disabled={!semesterId}
              isLoading={generate.isPending}
              onClick={() =>
                window.confirm("Generate invoices for every enrolled student in this semester?") &&
                run(() => generate.mutateAsync(semesterId), (n) => `${n} invoices generated.`)
              }
            >
              Generate invoices
            </Button>
          </div>
          )}
          <div className="space-y-2">
            <p className="text-sm font-semibold">Apply financial holds</p>
            <div className="flex items-end gap-2">
              <div className="w-40">
                <Input label={monthly ? `Overdue fees over (${cur})` : `Balance over (${cur})`} inputMode="decimal" value={threshold} onChange={(e) => setThreshold(e.target.value)} />
              </div>
              <Button
                variant="danger"
                size="sm"
                disabled={!(Number(threshold) > 0)}
                isLoading={holds.isPending}
                onClick={() =>
                  window.confirm(monthly
                    ? `Place a hold on every pupil whose fees past their due date add up to more than ${threshold} ${cur}? Bills not due yet do not count.`
                    : `Place a financial hold on every student owing more than ${threshold} ${cur}?`) &&
                  run(() => holds.mutateAsync({ thresholdAmount: Number(threshold), currency: cur }), (n) => `${n} holds applied.`)
                }
              >
                Apply holds
              </Button>
            </div>
          </div>
        </div>
      </Card>
    </div>
  );
};
