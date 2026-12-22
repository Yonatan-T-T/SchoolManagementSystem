import React, { useEffect, useState } from "react";
import { Card, Badge, Button, Select, useToast } from "@sms/ui";
import { useHomeroomClasses, useDailyRegister, useSaveDailyRegisterMutation, getApiErrorMessage, type AttendanceStatus } from "@sms/api-client";
import { DataTable } from "../components/bits";

const STATUSES: AttendanceStatus[] = ["Present", "Late", "Absent", "Excused"];
/** Today in the school's own time zone, as yyyy-mm-dd. */
const localToday = () => new Date().toLocaleDateString("en-CA");

/** K-12 homeroom teacher: the class's daily register. Shown only to teachers who have a homeroom class. */
export const HomeroomRegister: React.FC = () => {
  const { toast } = useToast();
  const classes = useHomeroomClasses();
  const [classId, setClassId] = useState<string>();
  const [date, setDate] = useState(localToday);
  const [marks, setMarks] = useState<Record<string, AttendanceStatus>>({});
  const register = useDailyRegister(classId, date);
  const save = useSaveDailyRegisterMutation();

  useEffect(() => {
    if (!classId && classes.data?.length) setClassId(classes.data[0].id);
  }, [classes.data, classId]);

  if (!classes.data?.length) return null;
  const pupils = register.data?.pupils ?? [];
  const unmarked = pupils.filter((p) => !p.status && !marks[p.studentId]).length;

  const submit = async () => {
    if (!classId) return;
    try {
      await save.mutateAsync({ classId, date, marks: Object.entries(marks).map(([studentId, status]) => ({ studentId, status })) });
      setMarks({});
      toast.success("Register saved. Guardians of absent pupils have been told.");
    } catch (e) {
      toast.error(getApiErrorMessage(e));
    }
  };

  return (
    <Card
      title="Daily register"
      subtitle={register.data?.isWeekend ? "The chosen day is a weekend." : "Mark every pupil once a day. Absences notify the pupil and their guardians."}
      action={
        <div className="flex flex-wrap items-center gap-2">
          {classes.data.length > 1 && (
            <Select aria-label="Class" value={classId ?? ""} onChange={(e) => { setClassId(e.target.value); setMarks({}); }}>
              {classes.data.map((c) => <option key={c.id} value={c.id}>{c.displayName}</option>)}
            </Select>
          )}
          <input
            type="date" aria-label="Date" max={localToday()} value={date}
            onChange={(e) => { setDate(e.target.value); setMarks({}); }}
            className="rounded border border-slate-300 dark:border-slate-700 bg-transparent px-2 py-1 text-sm"
          />
          <Button size="sm" variant="outline" disabled={unmarked === 0}
            onClick={() => setMarks((m) => ({ ...Object.fromEntries(pupils.filter((p) => !p.status).map((p) => [p.studentId, "Present" as AttendanceStatus])), ...m }))}>
            Mark the rest present
          </Button>
          <Button size="sm" variant="primary" isLoading={save.isPending} disabled={Object.keys(marks).length === 0} onClick={submit}>Save</Button>
        </div>
      }
    >
      <div className="mb-3 flex flex-wrap gap-2 text-xs">
        {classes.data.map((c) => (
          <Badge key={c.id} variant={c.takenToday ? "success" : "warning"}>
            {c.displayName}: {c.takenToday ? "taken today" : "not taken today"}
          </Badge>
        ))}
      </div>
      <DataTable
        loading={register.isLoading}
        error={register.isError}
        rows={pupils}
        rowKey={(p) => p.studentId}
        empty="No pupils in this class on the chosen day."
        columns={[
          { header: "Pupil", cell: (p) => `${p.name} (${p.studentIdNumber})` },
          {
            header: "Status",
            cell: (p) => (
              <div className="flex flex-wrap gap-1">
                {STATUSES.map((st) => {
                  const current = marks[p.studentId] ?? p.status;
                  return (
                    <Button key={st} size="sm" variant={current === st ? (st === "Absent" ? "danger" : "primary") : "outline"}
                      onClick={() => setMarks((m) => ({ ...m, [p.studentId]: st }))}>
                      {st}
                    </Button>
                  );
                })}
              </div>
            ),
          },
        ]}
      />
      {unmarked > 0 && <p className="mt-2 text-xs text-slate-500">{unmarked} pupil(s) not marked yet.</p>}
    </Card>
  );
};
