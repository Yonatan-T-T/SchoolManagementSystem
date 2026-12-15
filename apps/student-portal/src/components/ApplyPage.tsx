import React, { useState } from "react";
import { Card, Button, Input, Select, Textarea } from "@sms/ui";
import {
  useOpenPrograms,
  useApplyForAdmissionMutation,
  useApplicationStatusMutation,
  getApiErrorMessage,
} from "@sms/api-client";

/** Public admission form and status check. No account is needed or created until the applicant is enrolled. */
export const ApplyPage: React.FC<{ onBack: () => void }> = ({ onBack }) => {
  const programs = useOpenPrograms();
  const apply = useApplyForAdmissionMutation();
  const check = useApplicationStatusMutation();
  const [tab, setTab] = useState<"apply" | "status">("apply");
  const [error, setError] = useState<string | null>(null);
  const [receipt, setReceipt] = useState<string | null>(null);
  const [f, setF] = useState({
    firstName: "", lastName: "", email: "", phoneNumber: "", dateOfBirth: "",
    programId: "", previousSchool: "", previousGpa: "", statement: "",
  });
  const [lookup, setLookup] = useState({ referenceNumber: "", email: "" });
  const set = (k: keyof typeof f) => (e: React.ChangeEvent<HTMLInputElement | HTMLSelectElement | HTMLTextAreaElement>) =>
    setF((p) => ({ ...p, [k]: e.target.value }));

  const submit = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    try {
      const r = await apply.mutateAsync({
        ...f,
        phoneNumber: f.phoneNumber || undefined,
        previousGpa: f.previousGpa ? Number(f.previousGpa) : undefined,
        statement: f.statement || undefined,
      });
      setReceipt(r.referenceNumber);
    } catch (err) {
      setError(getApiErrorMessage(err, "Could not submit your application."));
    }
  };

  const doCheck = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    try {
      await check.mutateAsync(lookup);
    } catch (err) {
      setError(getApiErrorMessage(err, "Could not find that application."));
    }
  };

  return (
    <div className="min-h-screen flex items-start justify-center px-4 py-10">
      <div className="w-full max-w-xl space-y-4">
        <div className="flex gap-2">
          <Button size="sm" variant="outline" onClick={onBack}>← Back to sign in</Button>
          <Button size="sm" variant={tab === "apply" ? "primary" : "outline"} onClick={() => { setTab("apply"); setError(null); }}>Apply</Button>
          <Button size="sm" variant={tab === "status" ? "primary" : "outline"} onClick={() => { setTab("status"); setError(null); }}>Check status</Button>
        </div>

        {error && <p role="alert" className="text-sm text-red-600">{error}</p>}

        {tab === "apply" && receipt && (
          <Card title="Application received">
            <p className="text-sm">Keep this reference number to check your status:</p>
            <p className="text-2xl font-bold my-3">{receipt}</p>
            <p className="text-xs text-slate-500">You will need it together with the email address you applied with.</p>
          </Card>
        )}

        {tab === "apply" && !receipt && (
          <Card title="Apply for admission" subtitle="Tell us about yourself and the program you want to join">
            <form onSubmit={submit} className="space-y-3">
              <div className="grid grid-cols-2 gap-3">
                <Input label="First name" required value={f.firstName} onChange={set("firstName")} />
                <Input label="Last name" required value={f.lastName} onChange={set("lastName")} />
              </div>
              <Input label="Email" type="email" required value={f.email} onChange={set("email")} />
              <div className="grid grid-cols-2 gap-3">
                <Input label="Phone (optional)" value={f.phoneNumber} onChange={set("phoneNumber")} />
                <Input label="Date of birth" type="date" required value={f.dateOfBirth} onChange={set("dateOfBirth")} />
              </div>
              <Select label="Program" required value={f.programId} onChange={set("programId")}>
                <option value="">Select…</option>
                {(programs.data ?? []).map((p) => (
                  <option key={p.id} value={p.id}>{p.name}</option>
                ))}
              </Select>
              <div className="grid grid-cols-2 gap-3">
                <Input label="Previous school" required value={f.previousSchool} onChange={set("previousSchool")} />
                <Input label="Previous GPA (0–4, optional)" type="number" step="0.01" min="0" max="4" value={f.previousGpa} onChange={set("previousGpa")} />
              </div>
              <Textarea label="Personal statement (optional)" value={f.statement} onChange={set("statement")} />
              <Button type="submit" variant="primary" disabled={apply.isPending}>Submit application</Button>
            </form>
          </Card>
        )}

        {tab === "status" && (
          <Card title="Check application status">
            <form onSubmit={doCheck} className="space-y-3">
              <Input label="Reference number" required value={lookup.referenceNumber} onChange={(e) => setLookup((p) => ({ ...p, referenceNumber: e.target.value }))} />
              <Input label="Email" type="email" required value={lookup.email} onChange={(e) => setLookup((p) => ({ ...p, email: e.target.value }))} />
              <Button type="submit" variant="primary" disabled={check.isPending}>Check</Button>
            </form>
            {check.data && (
              <div className="mt-4 text-sm space-y-1">
                <p><strong>{check.data.applicantName}</strong> — {check.data.programName}</p>
                <p>Status: <strong>{check.data.status}</strong></p>
                {check.data.decisionNote && <p className="text-slate-600">{check.data.decisionNote}</p>}
                {check.data.status === "Enrolled" && <p className="text-emerald-700">Check your email for a link to set your password, then sign in.</p>}
              </div>
            )}
          </Card>
        )}
      </div>
    </div>
  );
};
