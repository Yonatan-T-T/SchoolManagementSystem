import React, { useState } from "react";
import { Card, Badge, Button, Input, Select, useToast } from "@sms/ui";
import { usePaymentOptions, useOnlinePayments, useStartOnlinePaymentMutation, getApiErrorMessage, type OnlineProvider } from "@sms/api-client";

const VARIANT: Record<string, "success" | "warning" | "danger" | "neutral"> = { Succeeded: "success", Pending: "warning", Failed: "danger", Cancelled: "neutral", Expired: "neutral" };

export const OnlinePaymentCard: React.FC = () => {
  const { toast } = useToast();
  const options = usePaymentOptions();
  const history = useOnlinePayments();
  const start = useStartOnlinePaymentMutation();
  const [provider, setProvider] = useState<OnlineProvider>("Chapa");
  const [amount, setAmount] = useState("");
  const [phone, setPhone] = useState("");
  const o = options.data;
  if (!o?.enabled) return null;
  const owed = o.outstandingBalance;
  const value = amount === "" ? owed : Number(amount);

  const pay = async () => {
    try {
      const r = await start.mutateAsync({ provider, amount: value, phone: phone.trim() || undefined });
      window.location.href = r.checkoutUrl;
    } catch (e) {
      toast.error(getApiErrorMessage(e));
    }
  };

  return (
    <Card title="Pay online" subtitle={o.simulated ? "Chapa and telebirr (demonstration mode: no real money moves)" : "Chapa and telebirr"}>
      {owed <= 0 ? (
        <p className="text-sm text-slate-600 dark:text-slate-400">You have no outstanding balance.</p>
      ) : (
        <div className="grid gap-3 sm:grid-cols-2 max-w-xl">
          <Select label="Pay with" value={provider} onChange={(e) => setProvider(e.target.value as OnlineProvider)}>
            <option value="Chapa">Chapa (card, mobile money, bank)</option>
            <option value="Telebirr">telebirr</option>
          </Select>
          <Input label={`Amount (${o.currency})`} type="number" min={1} max={owed} step="0.01" value={amount} placeholder={owed.toFixed(2)} onChange={(e) => setAmount(e.target.value)} helperText={`Outstanding: ${owed.toLocaleString(undefined, { minimumFractionDigits: 2 })} ${o.currency}`} />
          <Input label={provider === "Telebirr" ? "telebirr phone number" : "Phone number (optional)"} value={phone} placeholder="0911234567" onChange={(e) => setPhone(e.target.value)} />
          <div className="flex items-end">
            <Button onClick={pay} disabled={start.isPending || !(value > 0) || value > owed || (provider === "Telebirr" && !phone.trim())}>Continue to {provider === "Chapa" ? "Chapa" : "telebirr"}</Button>
          </div>
        </div>
      )}

      {history.data && history.data.length > 0 && (
        <ul className="mt-4 divide-y divide-slate-100 dark:divide-slate-800 text-sm">
          {history.data.slice(0, 5).map((p) => (
            <li key={p.id} className="py-2 flex items-center justify-between gap-2">
              <span>{p.provider} · {p.amount.toLocaleString(undefined, { minimumFractionDigits: 2 })} {p.currency}<span className="block text-xs text-slate-500">{new Date(p.createdAtUtc).toLocaleString()}{p.receiptNumber ? ` · ${p.receiptNumber}` : ""}</span></span>
              <span className="flex items-center gap-2">
                {p.status === "Pending" && <a className="text-xs text-blue-600 underline" href={`/?pay=${encodeURIComponent(p.txRef)}`}>Resume</a>}
                <Badge variant={VARIANT[p.status] ?? "neutral"}>{p.status}</Badge>
              </span>
            </li>
          ))}
        </ul>
      )}
    </Card>
  );
};
