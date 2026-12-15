import React, { useState } from "react";
import { Card, Button, QrImage } from "@sms/ui";
import { useEnrollmentLetter, getApiErrorMessage } from "@sms/api-client";

export const EnrollmentLetterCard: React.FC = () => {
  const [requested, setRequested] = useState(false);
  const letter = useEnrollmentLetter(requested);
  const d = letter.data;
  const url = d ? `${window.location.origin}/?verify=${d.verificationCode}` : "";

  return (
    <Card
      title="Proof of enrollment"
      subtitle="A signed letter you can give to banks, embassies or employers"
      action={!requested ? <Button size="sm" variant="outline" onClick={() => setRequested(true)}>Get letter</Button> : undefined}
    >
      {letter.isLoading && <p className="text-sm text-slate-500">Preparing your letter…</p>}
      {letter.isError && <p className="text-sm text-rose-600">{getApiErrorMessage(letter.error, "The letter could not be issued.")}</p>}
      {d && (
        <div className="bg-white text-slate-900 border border-slate-300 rounded-lg p-6 print:border-none">
          <p className="text-xs text-slate-500">{new Date(d.issuedAtUtc).toLocaleDateString()}</p>
          <h3 className="text-base font-bold mt-2">To whom it may concern</h3>
          <p className="text-sm mt-3 leading-relaxed">
            This confirms that <strong>{d.fullName}</strong> (student number {d.studentIdNumber}) is registered in the
            <strong> {d.programName}</strong> program ({d.degreeType}) and their current status is <strong>{d.status}</strong>
            {d.currentSemester ? <> for {d.currentSemester}</> : null}, with {d.creditsInProgress} credits in progress and {d.creditsEarned} credits earned to date.
            They were admitted on {new Date(d.admissionDate).toLocaleDateString()}.
          </p>
          <div className="flex items-center gap-3 mt-5 pt-4 border-t border-slate-200">
            <QrImage value={url} size={72} />
            <div className="text-[11px] text-slate-600">
              <p className="font-semibold uppercase text-slate-900">Verify this letter</p>
              <p className="font-mono text-xs text-slate-900">{d.verificationCode}</p>
              <p className="break-all">{url}</p>
            </div>
          </div>
          <div className="mt-4 print:hidden"><Button size="sm" variant="outline" onClick={() => window.print()}>Print</Button></div>
        </div>
      )}
    </Card>
  );
};
