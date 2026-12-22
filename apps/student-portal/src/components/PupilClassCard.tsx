import React from "react";
import { Card, Badge } from "@sms/ui";
import type { PupilClassStatusDto } from "@sms/api-client";

const day = (iso: string) => new Date(`${iso}T00:00:00`).toLocaleDateString(undefined, { weekday: "short", day: "numeric", month: "short" });

/** K-12: the pupil's class this year and the daily register totals. Used on the pupil dashboard and the guardian page. */
export const PupilClassCard: React.FC<{ status?: PupilClassStatusDto; loading?: boolean; who?: "pupil" | "guardian" }> = ({ status, loading, who = "pupil" }) => {
  if (loading) return <Card title="Class"><p className="text-sm text-slate-500">Loading…</p></Card>;
  if (!status) return null;
  const c = status.class;
  if (!status.isPlaced || !c) {
    return (
      <Card title="Class">
        <p className="text-sm text-slate-500">
          {who === "pupil" ? "You have not been placed in a class yet." : "This pupil has not been placed in a class yet."} The school office places pupils at the start of the year.
        </p>
      </Card>
    );
  }
  const a = c.attendance;
  return (
    <Card title={c.displayName} subtitle={`${c.yearName}${c.roomNumber ? ` · ${c.roomNumber}` : ""}`}>
      <div className="grid grid-cols-2 md:grid-cols-4 gap-4 text-sm">
        <div>
          <p className="text-xs text-slate-500">Homeroom teacher</p>
          <p className="font-medium">{c.homeroomTeacherName ?? "Not assigned yet"}</p>
        </div>
        <div>
          <p className="text-xs text-slate-500">Attendance this year</p>
          <p className="font-medium">{a.daysRecorded === 0 ? "No days recorded yet" : `${a.attendancePercentage}%`}</p>
        </div>
        <div>
          <p className="text-xs text-slate-500">Days absent</p>
          <p className="font-medium">{a.absent}{a.excused ? ` (+${a.excused} excused)` : ""}</p>
        </div>
        <div>
          <p className="text-xs text-slate-500">Days late</p>
          <p className="font-medium">{a.late}</p>
        </div>
      </div>
      {a.recentAbsences.length > 0 && (
        <div className="mt-3 flex flex-wrap items-center gap-2 text-xs">
          <span className="text-slate-500">Recent absences:</span>
          {a.recentAbsences.map((d) => <Badge key={d} variant="danger">{day(d)}</Badge>)}
        </div>
      )}
    </Card>
  );
};
