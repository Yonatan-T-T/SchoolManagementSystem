import React from "react";
import { Card } from "@sms/ui";
import { useStudentAdvising } from "@sms/api-client";

export const AdvisorCard: React.FC = () => {
  const advising = useStudentAdvising();
  if (!advising.data) return null;
  const { advisor, notes } = advising.data;

  return (
    <Card title="Academic advisor">
      {advisor ? (
        <div className="text-sm space-y-0.5">
          <p className="font-semibold">{advisor.fullName} <span className="font-normal text-slate-500">· {advisor.title}</span></p>
          <p><a className="text-primary-600 hover:underline" href={`mailto:${advisor.email}`}>{advisor.email}</a></p>
          {advisor.officeLocation && <p className="text-slate-500">Office: {advisor.officeLocation}</p>}
        </div>
      ) : (
        <p className="text-sm text-slate-500">No advisor has been assigned to you yet.</p>
      )}
      {notes.length > 0 && (
        <ul className="mt-3 space-y-2">
          {notes.map((n) => (
            <li key={n.id} className="rounded border border-slate-200 dark:border-slate-800 p-2 text-sm">
              <p className="text-xs text-slate-500 mb-1">{n.authorName} · {new Date(n.createdAtUtc).toLocaleDateString()}</p>
              <p className="whitespace-pre-wrap">{n.text}</p>
            </li>
          ))}
        </ul>
      )}
    </Card>
  );
};
