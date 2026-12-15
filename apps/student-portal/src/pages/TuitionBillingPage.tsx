import React, { useState } from "react";
import {
  Card,
  Badge,
  Button,
  Modal,
  ReceiptPrintLayout,
  ResponsiveDataView,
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
            ${invoices.reduce((a, b) => a + b.total, 0).toFixed(2)}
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
            ${invoices.reduce((a, b) => a + b.paid, 0).toFixed(2)}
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
            ${invoices.reduce((a, b) => a + b.balance, 0).toFixed(2)}
          </p>
          <p className="mt-1 text-xs text-slate-500 dark:text-slate-400">
            {student.hasActiveFinancialHold ? "Subject to Active Financial Hold" : "No active financial hold"}
          </p>
        </div>
      </div>

      {/* Semester Invoices List */}
      <Card
        title="Semester Invoices & Breakdown"
        subtitle="Itemized charges including tuition per credit hour, lab fees, and institutional registration"
        action={
          <Button size="sm" variant="primary" onClick={onOpenDepositModal}>
            <Upload className="mr-1.5 h-4 w-4" /> Upload Bank Deposit Slip
          </Button>
        }
      >
        <div className="space-y-4">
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
                    Semester: {inv.semester}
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
                      <th className="py-2.5 px-3 text-right">Assessment Rate</th>
                      <th className="py-2.5 px-3 text-right">Subtotal</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-slate-100 dark:divide-slate-800 text-slate-800 dark:text-slate-200">
                    <tr>
                      <td className="py-2.5 px-3 font-medium">Undergraduate Tuition (Per-Credit Assessment)</td>
                      <td className="py-2.5 px-3 text-right text-slate-500 font-mono tabular-nums">$350.00 / cr</td>
                      <td className="py-2.5 px-3 text-right font-semibold font-mono tabular-nums">
                        ${inv.tuition.toFixed(2)}
                      </td>
                    </tr>
                    <tr>
                      <td className="py-2.5 px-3 font-medium">Engineering & Computing Laboratory Fee</td>
                      <td className="py-2.5 px-3 text-right text-slate-500 font-mono">Flat Rate</td>
                      <td className="py-2.5 px-3 text-right font-semibold font-mono tabular-nums">
                        ${inv.fees.toFixed(2)}
                      </td>
                    </tr>
                  </tbody>
                </table>
              </div>

              {/* Invoice Summary Row */}
              <div className="grid grid-cols-2 sm:grid-cols-4 gap-4 pt-3 border-t border-slate-100 dark:border-slate-800 text-sm">
                <div>
                  <p className="text-xs text-slate-500 dark:text-slate-400">Total Billed</p>
                  <p className="font-bold text-slate-900 dark:text-white text-base font-mono tabular-nums">
                    ${inv.total.toFixed(2)}
                  </p>
                </div>
                <div>
                  <p className="text-xs text-slate-500 dark:text-slate-400">Amount Paid</p>
                  <p className="font-bold text-emerald-700 dark:text-emerald-400 text-base font-mono tabular-nums">
                    ${inv.paid.toFixed(2)}
                  </p>
                </div>
                <div>
                  <p className="text-xs text-slate-500 dark:text-slate-400">Remaining Balance</p>
                  <p className="font-bold text-rose-600 dark:text-rose-400 text-base font-mono tabular-nums">
                    ${inv.balance.toFixed(2)}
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
              header: "Amount (USD)",
              accessorKey: "amount",
              cell: (row) => (
                <span className="font-mono font-bold text-slate-900 dark:text-white tabular-nums">
                  ${Number(row.amount).toFixed(2)}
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
