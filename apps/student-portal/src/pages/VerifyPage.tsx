import React from "react";
import { Card, Badge } from "@sms/ui";
import { ShieldCheck, ShieldAlert } from "lucide-react";
import { useVerifyDocument } from "@sms/api-client";

const LABELS: Record<string, string> = {
  name: "Name", program: "Program", cumulativeGpa: "Cumulative GPA", creditsEarned: "Credits earned", standing: "Academic standing",
  semesters: "Semesters", courses: "Courses", status: "Enrollment status", semester: "Semester", creditsInProgress: "Credits in progress", asOf: "As of",
};

/** Public page reached from the QR code on a printed document. No sign-in. */
export const VerifyPage: React.FC<{ code: string }> = ({ code }) => {
  const q = useVerifyDocument(code);
  const v = q.data;

  return (
    <div className="min-h-screen flex items-start justify-center px-4 py-12 bg-slate-50 dark:bg-slate-950">
      <div className="w-full max-w-lg space-y-4">
        <h1 className="text-lg font-bold">Document verification</h1>
        <Card title={code}>
          {q.isLoading && <p className="text-sm text-slate-500">Checking…</p>}
          {q.isError && <p className="text-sm text-rose-600">Verification is unavailable right now. Please try again shortly.</p>}
          {v && (
            <div className="space-y-3">
              <div className="flex items-start gap-2">
                {v.valid ? <ShieldCheck className="h-6 w-6 text-emerald-700" /> : <ShieldAlert className="h-6 w-6 text-rose-600" />}
                <div>
                  <p className={`font-semibold ${v.valid ? "text-emerald-700" : "text-rose-700"}`}>{v.message}</p>
                  {v.type && <Badge variant="neutral">{v.type === "ReportCard" ? "Report card" : v.type === "EnrollmentLetter" ? "Enrolment letter" : v.type}</Badge>}
                </div>
              </div>
              {v.valid && v.facts && (
                <dl className="grid grid-cols-2 gap-y-1 text-sm">
                  {Object.entries(v.facts).filter(([, val]) => val !== "").map(([k, val]) => (
                    <React.Fragment key={k}>
                      <dt className="text-slate-500">{LABELS[k] ?? k}</dt>
                      <dd>{val}</dd>
                    </React.Fragment>
                  ))}
                  <dt className="text-slate-500">Issued</dt>
                  <dd>{v.issuedAtUtc ? new Date(v.issuedAtUtc).toLocaleDateString() : "—"}</dd>
                </dl>
              )}
              <p className="text-xs text-slate-500">
                This confirms the document was issued by the institution and its facts are unchanged. It does not show course grades.
              </p>
            </div>
          )}
        </Card>
      </div>
    </div>
  );
};
