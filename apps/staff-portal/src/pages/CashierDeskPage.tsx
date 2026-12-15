import React, { useRef, useState } from "react";
import { Card, Button, Input, Modal, Select, Textarea, Badge, useToast } from "@sms/ui";
import {
  useCashierDailyCollection,
  usePendingDepositSlips,
  useVerifyDepositSlipMutation,
  useRecordPaymentMutation,
  useStudentLookup,
  getApiErrorMessage,
  openProtectedFile,
  type PaymentMethod,
  type PendingDepositSlipDto,
} from "@sms/api-client";
import { DataTable, Metric, money, dateTime } from "../components/bits";

const METHODS: PaymentMethod[] = ["Cash", "PosTerminal", "CreditCard", "BankTransfer", "Check"];

export const CashierDeskPage: React.FC = () => {
  const { toast } = useToast();
  const daily = useCashierDailyCollection();
  const [slipPage, setSlipPage] = useState(1);
  const slips = usePendingDepositSlips(slipPage);
  const verify = useVerifyDepositSlipMutation();
  const record = useRecordPaymentMutation();

  const [open, setOpen] = useState(false);
  const [search, setSearch] = useState("");
  const candidates = useStudentLookup(search.trim());
  const [studentId, setStudentId] = useState("");
  const [amount, setAmount] = useState("");
  const [method, setMethod] = useState<PaymentMethod>("Cash");
  const [ref, setRef] = useState("");
  // One key per dialog session: a double-click or retry cannot record the payment twice.
  const idemKey = useRef<string>(crypto.randomUUID());

  const [rejecting, setRejecting] = useState<PendingDepositSlipDto | null>(null);
  const [rejectReason, setRejectReason] = useState("");

  const run = async (fn: () => Promise<unknown>, ok: string) => {
    try {
      await fn();
      toast.success(ok);
    } catch (e) {
      toast.error(getApiErrorMessage(e));
    }
  };

  const d = daily.data;
  const cur = d?.currency ?? "USD";

  return (
    <div className="space-y-6">
      <div className="grid grid-cols-2 lg:grid-cols-3 gap-4">
        <Metric label="Collected today" value={money(d?.totalCollected, cur)} />
        <Metric label="Transactions" value={d?.transactionCount ?? "—"} />
        <div className="flex items-center">
          <Button
            variant="primary"
            size="lg"
            onClick={() => {
              idemKey.current = crypto.randomUUID();
              setOpen(true);
            }}
          >
            Record payment
          </Button>
        </div>
      </div>

      <Card title="Deposit slips awaiting verification" subtitle="Check the slip against your bank statement before approving">
        <DataTable
          loading={slips.isLoading}
          error={slips.isError}
          rows={slips.data?.items}
          paging={{ page: slipPage, total: slips.data?.total ?? 0, onPage: setSlipPage }}
          rowKey={(s) => s.paymentId}
          empty="No slips are waiting."
          columns={[
            { header: "Student", cell: (s) => `${s.studentName} (${s.studentIdNumber})` },
            { header: "Amount", cell: (s) => <span className="font-mono">{money(s.amount, s.currency)}</span> },
            { header: "Bank ref", cell: (s) => s.bankReferenceNumber ?? "—" },
            { header: "Uploaded", cell: (s) => dateTime(s.uploadedAtUtc) },
            {
              header: "Slip",
              cell: (s) =>
                s.depositSlipUrl ? (
                  <button type="button" className="text-primary-600 underline" onClick={() => openProtectedFile(s.depositSlipUrl!).catch((e) => toast.error(getApiErrorMessage(e)))}>
                    View
                  </button>
                ) : (
                  "—"
                ),
            },
            {
              header: "",
              cell: (s) => (
                <div className="flex gap-1.5">
                  <Button size="sm" variant="success" onClick={() => run(() => verify.mutateAsync({ paymentId: s.paymentId, approved: true }), "Payment verified and posted.")}>
                    Approve
                  </Button>
                  <Button
                    size="sm"
                    variant="danger"
                    onClick={() => {
                      setRejecting(s);
                      setRejectReason("");
                    }}
                  >
                    Reject
                  </Button>
                </div>
              ),
            },
          ]}
        />
      </Card>

      <Card title="Recent payments">
        <DataTable
          loading={daily.isLoading}
          error={daily.isError}
          rows={d?.recentPayments}
          rowKey={(p) => p.paymentId}
          empty="No payments recorded today."
          columns={[
            { header: "Receipt", cell: (p) => <span className="font-mono text-xs">{p.serialNumber}</span> },
            { header: "Student", cell: (p) => `${p.studentName} (${p.studentIdNumber})` },
            { header: "Method", cell: (p) => p.paymentMethod },
            { header: "Amount", cell: (p) => <span className="font-mono">{money(p.amount, p.currency)}</span> },
            { header: "Status", cell: (p) => <Badge variant={p.status === "Verified" ? "success" : p.status === "PendingVerification" ? "warning" : "danger"}>{p.status}</Badge> },
            { header: "Time", cell: (p) => dateTime(p.paymentDateUtc) },
          ]}
        />
      </Card>

      <Modal
        isOpen={open}
        onClose={() => setOpen(false)}
        title="Record over-the-counter payment"
        footer={
          <>
            <Button variant="outline" size="sm" onClick={() => setOpen(false)}>
              Cancel
            </Button>
            <Button
              variant="primary"
              size="sm"
              isLoading={record.isPending}
              disabled={!studentId || !(Number(amount) > 0)}
              onClick={() =>
                run(async () => {
                  const r = await record.mutateAsync({
                    studentId,
                    amount: Number(amount),
                    currency: cur,
                    paymentMethod: method,
                    transactionReference: ref.trim() || undefined,
                    idempotencyKey: idemKey.current,
                  });
                  toast.info(`Receipt ${r.serialNumber}`);
                  setOpen(false);
                  setAmount("");
                  setRef("");
                  setStudentId("");
                }, "Payment recorded.")
              }
            >
              Record
            </Button>
          </>
        }
      >
        <div className="space-y-3">
          <Input label="Find student" placeholder="Type at least 2 characters" value={search} onChange={(e) => setSearch(e.target.value)} />
          <Select label="Student" value={studentId} onChange={(e) => setStudentId(e.target.value)}>
            <option value="">Select…</option>
            {(candidates.data ?? []).slice(0, 50).map((s) => (
              <option key={s.studentId} value={s.studentId}>
                {s.fullName} ({s.studentIdNumber})
              </option>
            ))}
          </Select>
          <div className="grid grid-cols-2 gap-2">
            <Input label={`Amount (${cur})`} inputMode="decimal" value={amount} onChange={(e) => setAmount(e.target.value)} />
            <Select label="Method" value={method} onChange={(e) => setMethod(e.target.value as PaymentMethod)}>
              {METHODS.map((m) => (
                <option key={m} value={m}>
                  {m}
                </option>
              ))}
            </Select>
          </div>
          <Input label="Reference (optional)" value={ref} onChange={(e) => setRef(e.target.value)} />
        </div>
      </Modal>

      <Modal
        isOpen={rejecting !== null}
        onClose={() => setRejecting(null)}
        title="Reject deposit slip"
        footer={
          <>
            <Button variant="outline" size="sm" onClick={() => setRejecting(null)}>
              Cancel
            </Button>
            <Button
              variant="danger"
              size="sm"
              disabled={rejectReason.trim().length < 5}
              onClick={() =>
                run(async () => {
                  await verify.mutateAsync({ paymentId: rejecting!.paymentId, approved: false, rejectionReason: rejectReason.trim() });
                  setRejecting(null);
                }, "Slip rejected.")
              }
            >
              Reject
            </Button>
          </>
        }
      >
        <Textarea label="Reason shown to the student" value={rejectReason} onChange={(e) => setRejectReason(e.target.value)} />
      </Modal>
    </div>
  );
};
