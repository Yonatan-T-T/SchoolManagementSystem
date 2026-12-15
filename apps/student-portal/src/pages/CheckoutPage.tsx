import React from "react";
import { Button } from "@sms/ui";
import { useCheckout, useCompleteCheckoutMutation, getApiErrorMessage } from "@sms/api-client";

const BRAND = {
  Chapa: { name: "Chapa", color: "#7DC400", blurb: "Pay with card, mobile money or bank through Chapa." },
  Telebirr: { name: "telebirr", color: "#0072BC", blurb: "Pay from your telebirr wallet." },
} as const;

/**
 * STAND-IN for the hosted Chapa / telebirr checkout page. Real money never moves here. It exists so the whole payment
 * flow (start, pay, settle, receipt) can be demonstrated before the school has merchant agreements. Public: reached
 * from the portal via /?pay=TX_REF.
 */
export const CheckoutPage: React.FC<{ txRef: string }> = ({ txRef }) => {
  const q = useCheckout(txRef);
  const done = useCompleteCheckoutMutation(txRef);
  const c = q.data;
  const brand = c ? BRAND[c.provider as keyof typeof BRAND] ?? BRAND.Chapa : BRAND.Chapa;
  const result = done.data;
  const status = result?.status ?? c?.status;
  const back = (
    <a href="/" className="block mt-4 text-center text-sm text-blue-600 underline">Back to the student portal</a>
  );

  return (
    <div className="min-h-screen flex items-start justify-center px-4 py-12 bg-slate-100">
      <div className="w-full max-w-sm rounded-xl bg-white shadow-lg overflow-hidden">
        <div className="px-5 py-4 text-white" style={{ background: brand.color }}>
          <div className="text-lg font-bold">{brand.name}</div>
          <div className="text-xs opacity-90">Secure checkout</div>
        </div>
        <div className="p-5 space-y-4 text-slate-800">
          <div role="note" className="text-[11px] rounded bg-amber-50 border border-amber-200 text-amber-800 px-2 py-1.5">
            Demonstration only. This is a simulated gateway page. No real money is charged.
          </div>

          {q.isLoading && <p className="text-sm text-slate-500">Loading…</p>}
          {q.isError && <p className="text-sm text-rose-600">This payment link is not valid or online payment is switched off.</p>}

          {c && (
            <>
              <div>
                <div className="text-xs text-slate-500">Paying</div>
                <div className="text-3xl font-bold tabular-nums">{c.amount.toLocaleString(undefined, { minimumFractionDigits: 2 })} <span className="text-base font-medium">{c.currency}</span></div>
                <div className="text-xs text-slate-500 mt-1">University tuition and fees · ref <span className="font-mono">{c.txRef}</span></div>
              </div>

              {status === "Pending" && (
                <div className="space-y-2">
                  <p className="text-sm text-slate-600">{brand.blurb}</p>
                  {done.isError && <p role="alert" className="text-sm text-rose-600">{getApiErrorMessage(done.error)}</p>}
                  <Button className="w-full" disabled={done.isPending} onClick={() => done.mutate("pay")}>Pay {c.amount.toLocaleString()} {c.currency}</Button>
                  <Button variant="outline" className="w-full" disabled={done.isPending} onClick={() => done.mutate("decline")}>Simulate a declined payment</Button>
                  <Button variant="ghost" className="w-full" disabled={done.isPending} onClick={() => done.mutate("cancel")}>Cancel</Button>
                </div>
              )}

              {status === "Succeeded" && (
                <div role="status" className="rounded bg-emerald-50 border border-emerald-200 p-3 text-sm text-emerald-800">
                  Payment successful.{result?.receiptNumber && <> Receipt <span className="font-mono">{result.receiptNumber}</span>.</>} Your balance has been updated.
                </div>
              )}
              {status === "Failed" && <div role="status" className="rounded bg-rose-50 border border-rose-200 p-3 text-sm text-rose-800">Payment failed. Nothing was charged.</div>}
              {status === "Cancelled" && <div role="status" className="rounded bg-slate-50 border border-slate-200 p-3 text-sm">Payment cancelled. Nothing was charged.</div>}
              {status === "Expired" && <div role="status" className="rounded bg-slate-50 border border-slate-200 p-3 text-sm">This payment link has expired. Start a new payment from the portal.</div>}
              {status !== "Pending" && back}
            </>
          )}
        </div>
      </div>
    </div>
  );
};
