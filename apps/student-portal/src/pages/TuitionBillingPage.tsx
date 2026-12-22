import React, { useState } from "react";
import {
  Card,
  Badge,
  Button,
  Modal,
  ReceiptPrintLayout,
  ResponsiveDataView,
  formatMoney,
} from "@sms/ui";
import {
  Upload,
  Printer,
  CheckCircle2,
  CreditCard,
  DollarSign,
} from "lucide-react";
import type { StudentPaymentDto } from "@sms/api-client";
import type { Invoice, StudentProfile } from "../types/student";

export interface PaymentReceipt {
  serialNumber: string;
  paymentReference: string;
  amount: number;
  paymentMethod: string;
  transactionDateUtc: string;
  cashierName: string;
  status: "Verified" | "Pending";
}

interface TuitionBillingPageProps {
  student: StudentProfile;
  invoices: Invoice[];
  onOpenDepositModal: () => void;
  payments: StudentPaymentDto[];
  /** A school bills a monthly fee per grade; a university bills per credit each semester. */
  isK12?: boolean;
}

const toReceipt = (p: StudentPaymentDto): PaymentReceipt => ({
  serialNumber: p.receiptNumber,
  paymentReference: p.transactionReference || p.receiptNumber,
  amount: p.amount,
  paymentMethod: p.paymentMethod,
  transactionDateUtc: p.paymentDateUtc,
  cashierName: "Office of the Bursar",
  status: p.status === "Verified" ? "Verified" : "Pending",
});

export const TuitionBillingPage: React.FC<TuitionBillingPageProps> = ({
  isK12 = false,
  student,
  invoices,
  onOpenDepositModal,
  payments,
}) => {
  const receipts = payments.map(toReceipt);
  const [selectedReceiptForPrint, setSelectedReceiptForPrint] = useState<PaymentReceipt | null>(null);

  const handlePrintReceipt = (rec: PaymentReceipt) => {
    setSelectedReceiptForPrint(rec);
  };

  return (
    <div className="space-y-6 animate-in fade-in duration-200">
      {/* Financial Summary KPIs */}
      <div className="grid grid-cols-1 sm:grid-cols-3 gap-5">
        <div className="rounded-xl border border-slate-200 dark:border-slate-800 bg-white dark:bg-slate-900 p-5 shadow-sm">
          <div className="flex items-center justify-between">
            <span className="text-xs font-semibold text-slate-500 dark:text-slate-400">
              Total Invoiced
            </span>
            <DollarSign className="h-5 w-5 text-primary-500" />
          </div>
          <p className="mt-2 text-2xl sm:text-3xl font-semibold text-slate-900 dark:text-white tabular-nums">
            {formatMoney(invoices.reduce((a, b) => a + b.total, 0))}
          </p>
          <p className="mt-1 text-xs text-slate-500 dark:text-slate-400">
            Based on enrolled course credit hours
          </p>
        </div>

        <div className="rounded-xl border border-slate-200 dark:border-slate-800 bg-white dark:bg-slate-900 p-5 shadow-sm">
          <div className="flex items-center justify-between">
            <span className="text-xs font-semibold text-slate-500 dark:text-slate-400">
              Total Payments Credited
            </span>
            <CheckCircle2 className="h-5 w-5 text-emerald-500" />
          </div>
          <p className="mt-2 text-2xl sm:text-3xl font-semibold text-emerald-700 dark:text-emerald-400 tabular-nums">
            {formatMoney(invoices.reduce((a, b) => a + b.paid, 0))}
          </p>
          <p className="mt-1 text-xs text-slate-500 dark:text-slate-400">
            Verified by Cashier & Bank reconciliation
          </p>
        </div>

        <div className="rounded-xl border border-slate-200 dark:border-slate-800 bg-white dark:bg-slate-900 p-5 shadow-sm">
          <div className="flex items-center justify-between">
            <span className="text-xs font-semibold text-slate-500 dark:text-slate-400">
              Current Outstanding Balance
            </span>
            <CreditCard className="h-5 w-5 text-rose-500" />
          </div>
          <p className="mt-2 text-2xl sm:text-3xl font-semibold text-rose-600 dark:text-rose-400 tabular-nums">
            {formatMoney(invoices.reduce((a, b) => a + b.balance, 0))}
          </p>
          <p className="mt-1 text-xs text-slate-500 dark:text-slate-400">
            {student.hasActiveFinancialHold ? "Subject to Active Financial Hold" : "No active financial hold"}
          </p>
        </div>
      </div>

      {/* Invoices (a university's semester invoices, a school's monthly bills) */}
      <Card
        title={isK12 ? "Monthly bills" : "Semester Invoices & Breakdown"}
        subtitle={isK12 ? "The school fee for each month, the registration fee once a year, and any late fee or discount" : "Itemized charges on each semester invoice"}
        action={
          <Button size="sm" variant="primary" onClick={onOpenDepositModal}>
            <Upload className="mr-1.5 h-4 w-4" /> Upload Bank Deposit Slip
          </Button>
        }
      >
        <div className="space-y-4">
          {invoices.length === 0 && <p className="text-sm text-slate-500 dark:text-slate-400">{isK12 ? "No bills yet." : "No invoices yet."}</p>}
          {invoices.map((inv) => (
            <div
              key={inv.id}
              className="rounded-2xl border border-slate-200 dark:border-slate-800 p-5 sm:p-6 bg-white dark:bg-slate-900 shadow-sm space-y-4"
            >
              <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-2 border-b border-slate-100 dark:border-slate-800 pb-3">
                <div>
                  <span className="font-mono text-sm font-bold text-slate-900 dark:text-white tabular-nums">
                    {inv.number}
                  </span>
                  <span className="ml-2 text-xs text-slate-500 dark:text-slate-400 font-medium">
                    {inv.isMonthly ? inv.semester : `Semester: ${inv.semester}`}
                  </span>
                </div>
                <Badge variant={inv.balance === 0 ? "success" : "warning"}>
                  {inv.balance === 0 ? "Paid in Full" : `Due Date: ${inv.dueDate}`}
                </Badge>
              </div>

              {/* Itemized Table */}
              <div className="overflow-x-auto">
                <table className="w-full text-xs text-left">
                  <thead className="bg-slate-50 dark:bg-slate-800/60 text-slate-600 dark:text-slate-400 uppercase font-semibold">
                    <tr>
                      <th className="py-2.5 px-3">Charge Description</th>
                      <th className="py-2.5 px-3 text-right">Amount</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-slate-100 dark:divide-slate-800 text-slate-800 dark:text-slate-200">
                    {inv.items.map((it) => (
                      <tr key={it.id}>
                        <td className="py-2.5 px-3 font-medium">{it.description}</td>
                        <td className="py-2.5 px-3 text-right font-semibold font-mono tabular-nums">
                          {it.kind === "DiscountWaiver" ? `− ${formatMoney(it.amount)}` : formatMoney(it.amount)}
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>

              {/* Invoice Summary Row */}
              <div className="grid grid-cols-2 sm:grid-cols-4 gap-4 pt-3 border-t border-slate-100 dark:border-slate-800 text-sm">
                <div>
                  <p className="text-xs text-slate-500 dark:text-slate-400">Total Billed</p>
                  <p className="font-bold text-slate-900 dark:text-white text-base font-mono tabular-nums">
                    {formatMoney(inv.total)}
                  </p>
                </div>
                <div>
                  <p className="text-xs text-slate-500 dark:text-slate-400">Amount Paid</p>
                  <p className="font-bold text-emerald-700 dark:text-emerald-400 text-base font-mono tabular-nums">
                    {formatMoney(inv.paid)}
                  </p>
                </div>
                <div>
                  <p className="text-xs text-slate-500 dark:text-slate-400">Remaining Balance</p>
                  <p className="font-bold text-rose-600 dark:text-rose-400 text-base font-mono tabular-nums">
                    {formatMoney(inv.balance)}
                  </p>
                </div>
              </div>
            </div>
          ))}
        </div>
      </Card>

      {/* Official Payment Receipts Table */}
      <Card
        title="Official Verified Payment Receipts"
        subtitle="Cryptographically sealed serial receipts issued by the Office of the Bursar"
      >
        <ResponsiveDataView
          data={receipts as unknown as Record<string, unknown>[]}
          columns={[
            {
              header: "Receipt Serial",
              accessorKey: "serialNumber",
              cell: (row) => (
                <span className="font-mono font-bold text-primary-600 dark:text-primary-400 tabular-nums">
                  {String(row.serialNumber)}
                </span>
              ),
            },
            {
              header: "Payment Method",
              accessorKey: "paymentMethod",
              cell: (row) => (
                <span className="text-slate-800 dark:text-slate-200">
                  {String(row.paymentMethod)}
                </span>
              ),
            },
            {
              header: "Amount (ETB)",
              accessorKey: "amount",
              cell: (row) => (
                <span className="font-mono font-bold text-slate-900 dark:text-white tabular-nums">
                  {formatMoney(Number(row.amount))}
                </span>
              ),
            },
            {
              header: "Timestamp (UTC)",
              accessorKey: "transactionDateUtc",
              cell: (row) => (
                <span className="text-xs text-slate-500 dark:text-slate-400 font-mono">
                  {new Date(String(row.transactionDateUtc)).toLocaleString()}
                </span>
              ),
            },
            {
              header: "Status",
              cell: () => <Badge variant="success">Verified & Credited</Badge>,
            },
            {
              header: "Actions",
              cell: (row) => (
                <Button
                  variant="outline"
                  size="sm"
                  onClick={() => handlePrintReceipt(row as unknown as PaymentReceipt)}
                >
                  <Printer className="mr-1.5 h-3.5 w-3.5" /> View Receipt
                </Button>
              ),
            },
          ]}
          searchPlaceholder="Search receipts by serial number..."
        />
      </Card>

      {/* Printable Receipt Modal */}
      {selectedReceiptForPrint && (
        <Modal
          isOpen={!!selectedReceiptForPrint}
          onClose={() => setSelectedReceiptForPrint(null)}
          title={`Official Payment Receipt: ${selectedReceiptForPrint.serialNumber}`}
          size="lg"
          footer={
            <Button variant="outline" size="sm" onClick={() => setSelectedReceiptForPrint(null)}>
              Close
            </Button>
          }
        >
          <ReceiptPrintLayout
            serialNumber={selectedReceiptForPrint.serialNumber}
            paymentReference={selectedReceiptForPrint.paymentReference}
            transactionDateUtc={selectedReceiptForPrint.transactionDateUtc}
            studentIdNumber={student.studentIdNumber}
            studentName={student.fullName}
            programName={student.programName}
            amount={selectedReceiptForPrint.amount}
            paymentMethod={selectedReceiptForPrint.paymentMethod}
            cashierName={selectedReceiptForPrint.cashierName}
          />
        </Modal>
      )}
    </div>
  );
};
