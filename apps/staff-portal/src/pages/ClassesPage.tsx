import React, { useEffect, useMemo, useState } from "react";
import { Card, Button, Input, Select, Checkbox, Badge, Modal, useToast } from "@sms/ui";
import {
  useSchoolYears,
  useGradeLevels,
  useClassGroups,
  useClassGroup,
  useUnplacedPupils,
  useClassTeachers,
  useClassActions,
  gradeName,
  getApiErrorMessage,
  parseScheduleDays,
  toScheduleDays,
  scheduleText,
  SCHOOL_DAYS,
  type SchoolDay,
  type GradeLevelDto,
  type SubjectClassDto,
  type ClassGroupSummaryDto,
} from "@sms/api-client";
import { DataTable, dateOnly } from "../components/bits";

const GRADES = Array.from({ length: 15 }, (_, i) => i - 2); // KG 1 (-2) to Grade 12
const toApiTime = (t: string) => (t.length === 5 ? `${t}:00` : t);
const shortTime = (t?: string) => (t ?? "").slice(0, 5);

/** Runs an action and reports the outcome; returns whether it worked. */
const useRun = () => {
  const { toast } = useToast();
  return async (action: () => Promise<unknown>, success: string) => {
    try {
      await action();
      toast.success(success);
      return true;
    } catch (e) {
      toast.error(getApiErrorMessage(e));
      return false;
    }
  };
};

/** Registrar (K-12): the school year, each grade's subjects, the classes, placing pupils and the timetable. */
export const ClassesPage: React.FC = () => {
  const [openClassId, setOpenClassId] = useState<string>();
  return (
    <div className="space-y-6">
      <SchoolYearCard />
      <GradesCard />
      <ClassListCard onOpen={setOpenClassId} />
      {openClassId && <ClassDetailModal classId={openClassId} onClose={() => setOpenClassId(undefined)} />}
    </div>
  );
};

// ---------- School year ----------

const SchoolYearCard: React.FC = () => {
  const years = useSchoolYears();
  const actions = useClassActions();
  const run = useRun();
  const [showForm, setShowForm] = useState(false);
  const [form, setForm] = useState({ name: "", firstStart: "", firstEnd: "", secondStart: "", secondEnd: "", makeCurrent: true });

  const submit = async () => {
    const ok = await run(
      () => actions.setUpYear.mutateAsync({
        name: form.name.trim(),
        firstSemesterStart: form.firstStart,
        firstSemesterEnd: form.firstEnd,
        secondSemesterStart: form.secondStart,
        secondSemesterEnd: form.secondEnd,
        makeCurrent: form.makeCurrent,
      }),
      `School year ${form.name.trim()} set up with two semesters.`
    );
    if (ok) setShowForm(false);
  };
  const complete = form.name.trim() && form.firstStart && form.firstEnd && form.secondStart && form.secondEnd;

  return (
    <Card
      title="School years"
      subtitle="Each year has a first and a second semester; one semester is current for the whole school"
      action={<Button size="sm" variant="outline" onClick={() => setShowForm((v) => !v)}>{showForm ? "Cancel" : "New school year"}</Button>}
    >
      {showForm && (
        <div className="mb-4 grid grid-cols-1 md:grid-cols-3 gap-3 rounded-lg border border-slate-200 p-3 dark:border-slate-700">
          <Input label="Name" placeholder="2027/28" value={form.name} maxLength={50} onChange={(e) => setForm({ ...form, name: e.target.value })} />
          <Input label="First semester starts" type="date" value={form.firstStart} onChange={(e) => setForm({ ...form, firstStart: e.target.value })} />
          <Input label="First semester ends" type="date" value={form.firstEnd} onChange={(e) => setForm({ ...form, firstEnd: e.target.value })} />
          <div className="hidden md:block" />
          <Input label="Second semester starts" type="date" value={form.secondStart} onChange={(e) => setForm({ ...form, secondStart: e.target.value })} />
          <Input label="Second semester ends" type="date" value={form.secondEnd} onChange={(e) => setForm({ ...form, secondEnd: e.target.value })} />
          <Checkbox
            label="Make it the current year now"
            description="Leave off when setting up next year in advance."
            checked={form.makeCurrent}
            onChange={(e) => setForm({ ...form, makeCurrent: e.target.checked })}
          />
          <div className="md:col-span-3 flex justify-end">
            <Button variant="primary" disabled={!complete} isLoading={actions.setUpYear.isPending} onClick={submit}>Set up school year</Button>
          </div>
        </div>
      )}
      <DataTable
        rows={years.data?.flatMap((y) => y.semesters.map((s) => ({ year: y, semester: s })))}
        loading={years.isLoading}
        error={years.isError}
        rowKey={(r) => r.semester.id}
        empty="No school year yet. Set one up to start creating classes."
        columns={[
          { header: "Year", cell: (r) => <span className="font-medium">{r.year.name}</span> },
          { header: "Semester", cell: (r) => r.semester.name },
          { header: "Dates", cell: (r) => `${dateOnly(r.semester.startDate)} – ${dateOnly(r.semester.endDate)}` },
          {
            header: "",
            cell: (r) =>
              r.semester.isCurrent ? (
                <Badge variant="success">Current</Badge>
              ) : (
                <Button size="sm" variant="ghost" isLoading={actions.makeCurrent.isPending}
                  onClick={() => window.confirm(`Make "${r.semester.name}" the current semester for the whole school?`) &&
                    run(() => actions.makeCurrent.mutateAsync(r.semester.id), `${r.semester.name} is now the current semester.`)}>
                  Make current
                </Button>
              ),
          },
        ]}
      />
    </Card>
  );
};

// ---------- Grades and subjects ----------

const GradesCard: React.FC = () => {
  const grades = useGradeLevels();
  const actions = useClassActions();
  const run = useRun();
  const [range, setRange] = useState({ lowest: -2, highest: 12 });
  const [openGrade, setOpenGrade] = useState<string>();

  const setUp = () =>
    run(() => actions.setUpGrades.mutateAsync({ lowestGrade: range.lowest, highestGrade: range.highest }),
      `Grades ${gradeName(range.lowest)} to ${gradeName(range.highest)} are set up.`);

  return (
    <Card title="Grades and subjects" subtitle="Every class of a grade takes the grade's subjects">
      <div className="mb-4 flex flex-wrap items-end gap-3">
        <Select label="Lowest grade taught" value={range.lowest} onChange={(e) => setRange({ ...range, lowest: Number(e.target.value) })}>
          {GRADES.map((g) => <option key={g} value={g}>{gradeName(g)}</option>)}
        </Select>
        <Select label="Highest grade taught" value={range.highest} onChange={(e) => setRange({ ...range, highest: Number(e.target.value) })}>
          {GRADES.map((g) => <option key={g} value={g}>{gradeName(g)}</option>)}
        </Select>
        <Button variant="outline" disabled={range.lowest > range.highest} isLoading={actions.setUpGrades.isPending} onClick={setUp}>
          Add missing grades
        </Button>
      </div>
      <DataTable
        rows={grades.data}
        loading={grades.isLoading}
        error={grades.isError}
        rowKey={(g) => g.programId}
        empty="No grades yet. Choose the grades the school teaches and add them."
        columns={[
          { header: "Grade", cell: (g) => <span className="font-medium">{g.name}</span> },
          { header: "Stage", cell: (g) => g.stage },
          { header: "Pupils", cell: (g) => g.pupilCount },
          { header: "Classes this year", cell: (g) => g.classCount },
          { header: "Subjects", cell: (g) => g.subjects.length },
          {
            header: "",
            cell: (g) => (
              <Button size="sm" variant="ghost" onClick={() => setOpenGrade(openGrade === g.programId ? undefined : g.programId)}>
                {openGrade === g.programId ? "Close" : "Subjects"}
              </Button>
            ),
          },
        ]}
      />
      {openGrade && grades.data?.find((g) => g.programId === openGrade) && (
        <GradeSubjects grade={grades.data.find((g) => g.programId === openGrade)!} />
      )}
    </Card>
  );
};

const GradeSubjects: React.FC<{ grade: GradeLevelDto }> = ({ grade }) => {
  const actions = useClassActions();
  const run = useRun();
  const [form, setForm] = useState({ code: "", title: "", periods: 4 });

  const add = async () => {
    const ok = await run(
      () => actions.addSubject.mutateAsync({ programId: grade.programId, code: form.code.trim(), title: form.title.trim(), periodsPerWeek: form.periods }),
      `${form.title.trim()} added to ${grade.name}. Classes already running take it too.`
    );
    if (ok) setForm({ code: "", title: "", periods: 4 });
  };

  return (
    <div className="mt-4 rounded-lg border border-slate-200 p-3 dark:border-slate-700">
      <h4 className="mb-2 text-sm font-semibold">{grade.name} subjects</h4>
      <DataTable
        rows={grade.subjects}
        rowKey={(s) => s.id}
        empty="No subjects yet."
        columns={[
          { header: "Code", cell: (s) => <span className="font-mono text-xs">{s.code}</span> },
          { header: "Subject", cell: (s) => s.title },
          {
            header: "Periods a week",
            cell: (s) => (
              <Select aria-label={`Periods a week for ${s.title}`} value={s.periodsPerWeek}
                onChange={(e) => run(() => actions.updateSubject.mutateAsync({ id: s.id, title: s.title, periodsPerWeek: Number(e.target.value) }), `${s.title} updated.`)}>
                {Array.from({ length: 15 }, (_, i) => i + 1).map((n) => <option key={n} value={n}>{n}</option>)}
              </Select>
            ),
          },
          {
            header: "",
            cell: (s) => (
              <Button size="sm" variant="ghost"
                onClick={() => window.confirm(`Remove ${s.title} from ${grade.name}? This only works while no pupil has taken it.`) &&
                  run(() => actions.removeSubject.mutateAsync(s.id), `${s.title} removed.`)}>
                Remove
              </Button>
            ),
          },
        ]}
      />
      <div className="mt-3 flex flex-wrap items-end gap-3">
        <Input label="Code" placeholder="MATH" maxLength={8} value={form.code} onChange={(e) => setForm({ ...form, code: e.target.value.toUpperCase() })} />
        <Input label="Subject" placeholder="Mathematics" maxLength={150} value={form.title} onChange={(e) => setForm({ ...form, title: e.target.value })} />
        <Select label="Periods a week" value={form.periods} onChange={(e) => setForm({ ...form, periods: Number(e.target.value) })}>
          {Array.from({ length: 15 }, (_, i) => i + 1).map((n) => <option key={n} value={n}>{n}</option>)}
        </Select>
        <Button variant="primary" disabled={!/^[A-Z0-9]{2,8}$/.test(form.code) || !form.title.trim()} isLoading={actions.addSubject.isPending} onClick={add}>
          Add subject
        </Button>
      </div>
    </div>
  );
};

// ---------- Classes ----------

const ClassListCard: React.FC<{ onOpen: (id: string) => void }> = ({ onOpen }) => {
  const years = useSchoolYears();
  const grades = useGradeLevels();
  const teachers = useClassTeachers();
  const actions = useClassActions();
  const run = useRun();
  const currentYearId = useMemo(
    () => years.data?.find((y) => y.semesters.some((s) => s.isCurrent))?.id ?? years.data?.find((y) => y.isActive)?.id ?? years.data?.[0]?.id,
    [years.data]
  );
  const [yearId, setYearId] = useState<string>();
  useEffect(() => { if (!yearId && currentYearId) setYearId(currentYearId); }, [currentYearId, yearId]);
  const classes = useClassGroups(yearId, !!yearId);

  const [showForm, setShowForm] = useState(false);
  const [form, setForm] = useState({ programId: "", name: "A", room: "", capacity: 40, homeroom: "" });
  const create = async () => {
    if (!yearId) return;
    const grade = grades.data?.find((g) => g.programId === form.programId);
    const ok = await run(
      () => actions.createClass.mutateAsync({
        yearId, programId: form.programId, name: form.name.trim(), roomNumber: form.room.trim(), capacity: form.capacity,
        homeroomTeacherUserId: form.homeroom || null,
      }),
      `${grade?.name ?? "Class"} ${form.name.trim().toUpperCase()} created, with a subject class for each of its subjects.`
    );
    if (ok) { setShowForm(false); setForm({ ...form, name: "", room: "" }); }
  };

  return (
    <Card
      title="Classes"
      subtitle="A class has a homeroom teacher and a room; placing a pupil enrols them in all its subjects"
      action={
        <div className="flex items-center gap-2">
          <Select aria-label="School year" value={yearId ?? ""} onChange={(e) => setYearId(e.target.value)}>
            {years.data?.map((y) => <option key={y.id} value={y.id}>{y.name}</option>)}
          </Select>
          <Button size="sm" variant="outline" disabled={!yearId || !grades.data?.length} onClick={() => setShowForm((v) => !v)}>
            {showForm ? "Cancel" : "New class"}
          </Button>
        </div>
      }
    >
      {showForm && (
        <div className="mb-4 grid grid-cols-1 md:grid-cols-5 gap-3 rounded-lg border border-slate-200 p-3 dark:border-slate-700">
          <Select label="Grade" value={form.programId} onChange={(e) => setForm({ ...form, programId: e.target.value })}>
            <option value="">Choose…</option>
            {grades.data?.map((g) => <option key={g.programId} value={g.programId}>{g.name}</option>)}
          </Select>
          <Input label="Class name" placeholder="A" maxLength={6} value={form.name} onChange={(e) => setForm({ ...form, name: e.target.value.toUpperCase() })} />
          <Input label="Room" placeholder="Room 7A" maxLength={50} value={form.room} onChange={(e) => setForm({ ...form, room: e.target.value })} />
          <Input label="Class size" type="number" min={1} max={120} value={String(form.capacity)} onChange={(e) => setForm({ ...form, capacity: Number(e.target.value) })} />
          <Select label="Homeroom teacher" value={form.homeroom} onChange={(e) => setForm({ ...form, homeroom: e.target.value })}>
            <option value="">Not yet</option>
            {teachers.data?.map((t) => (
              <option key={t.userId} value={t.userId} disabled={!!t.homeroomOf}>{t.name}{t.homeroomOf ? ` (${t.homeroomOf})` : ""}</option>
            ))}
          </Select>
          <div className="md:col-span-5 flex justify-end">
            <Button variant="primary" disabled={!form.programId || !/^[A-Z0-9]{1,6}$/.test(form.name) || !(form.capacity >= 1 && form.capacity <= 120)}
              isLoading={actions.createClass.isPending} onClick={create}>
              Create class
            </Button>
          </div>
        </div>
      )}
      <DataTable<ClassGroupSummaryDto>
        rows={classes.data}
        loading={classes.isLoading || years.isLoading}
        error={classes.isError}
        rowKey={(c) => c.id}
        empty={yearId ? "No classes for this year yet." : "Set up a school year first."}
        columns={[
          { header: "Class", cell: (c) => <span className="font-medium">{c.displayName}</span> },
          { header: "Homeroom teacher", cell: (c) => c.homeroomTeacherName ?? <Badge variant="warning">Not assigned</Badge> },
          { header: "Room", cell: (c) => c.roomNumber || "—" },
          { header: "Pupils", cell: (c) => `${c.pupilCount} / ${c.capacity}` },
          { header: "", cell: (c) => <Button size="sm" variant="ghost" onClick={() => onOpen(c.id)}>Open</Button> },
        ]}
      />
    </Card>
  );
};

const ClassDetailModal: React.FC<{ classId: string; onClose: () => void }> = ({ classId, onClose }) => {
  const detail = useClassGroup(classId);
  const teachers = useClassTeachers();
  const actions = useClassActions();
  const run = useRun();
  const cls = detail.data?.class;
  const [edit, setEdit] = useState<{ room: string; capacity: number; homeroom: string }>();
  useEffect(() => {
    if (cls) setEdit({ room: cls.roomNumber, capacity: cls.capacity, homeroom: cls.homeroomTeacherUserId ?? "" });
  }, [cls?.id, cls?.roomNumber, cls?.capacity, cls?.homeroomTeacherUserId]); // eslint-disable-line react-hooks/exhaustive-deps
  const [placing, setPlacing] = useState(false);
  const siblings = useClassGroups(cls?.yearId, !!cls).data?.filter((c) => c.programId === cls?.programId && c.id !== cls?.id) ?? [];

  const move = (studentId: string, name: string, targetId: string) => {
    const target = siblings.find((c) => c.id === targetId);
    if (!target || !window.confirm(`Move ${name} from ${cls?.displayName} to ${target.displayName}? Their marks so far go with them.`)) return;
    run(() => actions.placePupils.mutateAsync({ classId: target.id, studentIds: [studentId] }), `${name} moved to ${target.displayName}.`);
  };

  const saveClass = () =>
    edit && cls &&
    run(() => actions.updateClass.mutateAsync({ id: cls.id, roomNumber: edit.room.trim(), capacity: edit.capacity, homeroomTeacherUserId: edit.homeroom || null }),
      `${cls.displayName} updated.`);

  const remove = (studentId: string, name: string) => {
    const reason = window.prompt(`Why is ${name} leaving ${cls?.displayName}? (for example "Left the school")`);
    if (!reason?.trim()) return;
    run(() => actions.removePupil.mutateAsync({ classId, studentId, reason: reason.trim() }), `${name} removed from ${cls?.displayName}.`);
  };

  const deleteClass = async () => {
    if (!cls || !window.confirm(`Delete ${cls.displayName}? This only works while it has never had pupils.`)) return;
    if (await run(() => actions.deleteClass.mutateAsync(cls.id), `${cls.displayName} deleted.`)) onClose();
  };

  return (
    <Modal isOpen onClose={onClose} title={cls?.displayName ?? "Class"} size="xl"
      footer={<div className="flex w-full justify-between"><Button variant="danger" size="sm" onClick={deleteClass}>Delete class</Button><Button variant="secondary" onClick={onClose}>Close</Button></div>}>
      {detail.isLoading || !cls || !edit ? (
        <p className="text-sm text-slate-500">{detail.isError ? getApiErrorMessage(detail.error) : "Loading…"}</p>
      ) : (
        <div className="space-y-6">
          <div className="grid grid-cols-1 md:grid-cols-4 gap-3 items-end">
            <Input label="Room" value={edit.room} maxLength={50} onChange={(e) => setEdit({ ...edit, room: e.target.value })} />
            <Input label="Class size" type="number" min={1} max={120} value={String(edit.capacity)} onChange={(e) => setEdit({ ...edit, capacity: Number(e.target.value) })} />
            <Select label="Homeroom teacher" value={edit.homeroom} onChange={(e) => setEdit({ ...edit, homeroom: e.target.value })}>
              <option value="">Not yet</option>
              {teachers.data?.map((t) => (
                <option key={t.userId} value={t.userId} disabled={!!t.homeroomOf && t.userId !== cls.homeroomTeacherUserId}>
                  {t.name}{t.homeroomOf && t.userId !== cls.homeroomTeacherUserId ? ` (${t.homeroomOf})` : ""}
                </option>
              ))}
            </Select>
            <Button variant="primary" isLoading={actions.updateClass.isPending} onClick={saveClass}>Save class</Button>
          </div>

          <section>
            <div className="mb-2 flex items-center justify-between">
              <h4 className="text-sm font-semibold">Pupils ({detail.data!.pupils.length} / {cls.capacity})</h4>
              <Button size="sm" variant="outline" onClick={() => setPlacing((v) => !v)}>{placing ? "Done" : "Place pupils"}</Button>
            </div>
            {placing && <PlacePupils classId={classId} className={cls.displayName} />}
            <DataTable
              rows={detail.data!.pupils}
              rowKey={(p) => p.studentId}
              empty="No pupils in this class yet."
              columns={[
                { header: "Student ID", cell: (p) => <span className="font-mono text-xs">{p.studentIdNumber}</span> },
                { header: "Name", cell: (p) => p.name },
                { header: "In the class since", cell: (p) => dateOnly(p.joinedOn) },
                {
                  header: "",
                  cell: (p) => (
                    <div className="flex items-center justify-end gap-2">
                      {siblings.length > 0 && (
                        <Select aria-label={`Move ${p.name} to another class`} value="" onChange={(e) => move(p.studentId, p.name, e.target.value)}>
                          <option value="">Move to…</option>
                          {siblings.map((c) => <option key={c.id} value={c.id}>{c.displayName}</option>)}
                        </Select>
                      )}
                      <Button size="sm" variant="ghost" onClick={() => remove(p.studentId, p.name)}>Remove</Button>
                    </div>
                  ),
                },
              ]}
            />
          </section>

          <section>
            <h4 className="mb-1 text-sm font-semibold">Subjects and timetable</h4>
            <p className="mb-2 text-xs text-slate-500">
              The teacher and periods apply to every semester of the year that has not ended. A teacher, a room or the class cannot be in two places at once.
            </p>
            <div className="space-y-3">
              {detail.data!.subjects.length === 0 && <p className="text-sm text-slate-500">This grade has no subjects yet. Add them under Grades and subjects.</p>}
              {detail.data!.subjects.map((s) => <SubjectClassRow key={s.courseId} classId={classId} subject={s} />)}
            </div>
          </section>
        </div>
      )}
    </Modal>
  );
};

const PlacePupils: React.FC<{ classId: string; className: string }> = ({ classId, className }) => {
  const unplaced = useUnplacedPupils(classId);
  const actions = useClassActions();
  const run = useRun();
  const [picked, setPicked] = useState<string[]>([]);
  const toggle = (id: string) => setPicked((p) => (p.includes(id) ? p.filter((x) => x !== id) : [...p, id]));

  const place = async () => {
    const ok = await run(() => actions.placePupils.mutateAsync({ classId, studentIds: picked }), `${picked.length} pupil(s) placed in ${className}.`);
    if (ok) setPicked([]);
  };

  return (
    <div className="mb-3 rounded-lg border border-slate-200 p-3 dark:border-slate-700">
      <p className="mb-2 text-xs text-slate-500">
        Pupils of this grade who are not in a class this year. To move a pupil who is already in a class, use "Move to" in their class's pupil list.
      </p>
      {unplaced.isLoading && <p className="text-sm text-slate-500">Loading…</p>}
      {unplaced.data?.length === 0 && <p className="text-sm text-slate-500">Every pupil of this grade is in a class.</p>}
      <div className="grid grid-cols-1 md:grid-cols-2 gap-1">
        {unplaced.data?.map((p) => (
          <Checkbox key={p.studentId} label={`${p.name} (${p.studentIdNumber})`} checked={picked.includes(p.studentId)} onChange={() => toggle(p.studentId)} />
        ))}
      </div>
      <div className="mt-2 flex justify-end">
        <Button size="sm" variant="primary" disabled={picked.length === 0} isLoading={actions.placePupils.isPending} onClick={place}>
          Place {picked.length || ""} in {className}
        </Button>
      </div>
    </div>
  );
};

const SubjectClassRow: React.FC<{ classId: string; subject: SubjectClassDto }> = ({ classId, subject }) => {
  const teachers = useClassTeachers();
  const actions = useClassActions();
  const run = useRun();
  const initial = () => ({
    teacher: subject.teacherUserId ?? "",
    days: parseScheduleDays(subject.scheduleDays),
    start: shortTime(subject.startTime),
    end: shortTime(subject.endTime),
  });
  const [form, setForm] = useState(initial);
  useEffect(() => setForm(initial()), [subject.teacherUserId, subject.scheduleDays, subject.startTime, subject.endTime]); // eslint-disable-line react-hooks/exhaustive-deps
  const toggleDay = (d: SchoolDay) => setForm((f) => ({ ...f, days: f.days.includes(d) ? f.days.filter((x) => x !== d) : [...f.days, d] }));

  const save = () =>
    run(() => actions.updateSubjectClass.mutateAsync({
      classId, courseId: subject.courseId, teacherUserId: form.teacher || null,
      scheduleDays: toScheduleDays(form.days), startTime: toApiTime(form.start), endTime: toApiTime(form.end),
    }), `${subject.title} saved.`);

  return (
    <div className="rounded-lg border border-slate-200 p-3 dark:border-slate-700">
      <div className="mb-2 flex flex-wrap items-center justify-between gap-2">
        <div>
          <span className="font-medium">{subject.title}</span>{" "}
          <span className="text-xs text-slate-500">{subject.code} · {subject.periodsPerWeek} periods a week · {scheduleText(subject.scheduleDays, subject.startTime, subject.endTime)}</span>
        </div>
        {!subject.teacherUserId && <Badge variant="warning">No teacher</Badge>}
      </div>
      <div className="flex flex-wrap items-end gap-3">
        <Select label="Teacher" value={form.teacher} onChange={(e) => setForm({ ...form, teacher: e.target.value })}>
          <option value="">Not yet</option>
          {teachers.data?.map((t) => <option key={t.userId} value={t.userId}>{t.name}</option>)}
        </Select>
        <fieldset className="flex flex-wrap gap-2">
          <legend className="mb-1 text-xs font-medium text-slate-600 dark:text-slate-300">Days</legend>
          {SCHOOL_DAYS.map((d) => (
            <Checkbox key={d} label={d.slice(0, 3)} checked={form.days.includes(d)} onChange={() => toggleDay(d)} />
          ))}
        </fieldset>
        <Input label="From" type="time" value={form.start} onChange={(e) => setForm({ ...form, start: e.target.value })} disabled={form.days.length === 0} />
        <Input label="To" type="time" value={form.end} onChange={(e) => setForm({ ...form, end: e.target.value })} disabled={form.days.length === 0} />
        <Button size="sm" variant="primary" disabled={form.days.length > 0 && !(form.start && form.end && form.end > form.start)}
          isLoading={actions.updateSubjectClass.isPending} onClick={save}>
          Save
        </Button>
      </div>
    </div>
  );
};
