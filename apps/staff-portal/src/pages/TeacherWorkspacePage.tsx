import React, { useState } from "react";
import { Card, Badge, Button, Input, Modal, Select, Textarea, useToast } from "@sms/ui";
import {
  useFacultyDashboard,
  useSectionGradebook,
  useUpdateGradeMutation,
  useSubmitSectionGradesMutation,
  useRequestGradeChangeMutation,
  useCreateAnnouncementMutation,
  useCreateAssignmentMutation,
  useUploadMaterialFileMutation,
  useFacultyLeaveRequests,
  useApplyForLeaveMutation,
  type LeaveType,
  useAttendanceSheet,
  useSaveAttendanceMutation,
  type AttendanceStatus,
  getApiErrorMessage,
  type StudentGradeEntryDto,
  useInstitution,
} from "@sms/api-client";
import { DataTable, Metric, dateOnly } from "../components/bits";
import { TeacherCoursework } from "./TeacherCoursework";
import { HomeroomRegister } from "./HomeroomRegister";
import { SchoolMarksheet } from "./SchoolMarksheet";
import { HomeroomResults } from "./SchoolResultsPanels";

export const TeacherWorkspacePage: React.FC<{ facultyUserId: string }> = ({ facultyUserId }) => {
  const { toast } = useToast();
  const institution = useInstitution();
  const dash = useFacultyDashboard(facultyUserId);
  const [sectionId, setSectionId] = useState<string>();
  // A school enters marks per assessment (SchoolMarksheet); the 40/60 gradebook is the university's.
  const letterGrades = institution.has("LetterGrades");
  const schoolMarks = institution.has("ReportCards");
  const gradebook = useSectionGradebook(facultyUserId, letterGrades ? sectionId : undefined);
  const leave = useFacultyLeaveRequests(facultyUserId);
  const applyLeave = useApplyForLeaveMutation(facultyUserId);
  const [leaveOpen, setLeaveOpen] = useState(false);
  const [leaveType, setLeaveType] = useState<LeaveType>("Annual");
  const [leaveFrom, setLeaveFrom] = useState("");
  const [leaveTo, setLeaveTo] = useState("");
  const [leaveReason, setLeaveReason] = useState("");
  const updateGrade = useUpdateGradeMutation(facultyUserId);
  const submitGrades = useSubmitSectionGradesMutation(facultyUserId);
  const requestChange = useRequestGradeChangeMutation(facultyUserId);
  const announce = useCreateAnnouncementMutation(facultyUserId);
  const createAssignment = useCreateAssignmentMutation(facultyUserId);
  const upload = useUploadMaterialFileMutation(facultyUserId);
  const [attDate, setAttDate] = useState(() => new Date().toISOString().slice(0, 10));
  const sheet = useAttendanceSheet(facultyUserId, sectionId, attDate);
  const saveAttendance = useSaveAttendanceMutation(facultyUserId);
  const [attMarks, setAttMarks] = useState<Record<string, AttendanceStatus>>({});

  const [edits, setEdits] = useState<Record<string, { ca: string; exam: string }>>({});
  const [changeFor, setChangeFor] = useState<StudentGradeEntryDto | null>(null);
  const [changeCa, setChangeCa] = useState("");
  const [changeExam, setChangeExam] = useState("");
  const [justification, setJustification] = useState("");
  const [annTitle, setAnnTitle] = useState("");
  const [annBody, setAnnBody] = useState("");
  const [asgTitle, setAsgTitle] = useState("");
  const [asgBody, setAsgBody] = useState("");
  const [asgMax, setAsgMax] = useState("100");
  const [asgDue, setAsgDue] = useState("");
  const [matTitle, setMatTitle] = useState("");
  const [matFile, setMatFile] = useState<File | null>(null);

  const sections = dash.data?.assignedSections ?? [];
  const active = sections.find((s) => s.courseSectionId === sectionId);
  const locked = gradebook.data?.isGradesLocked ?? false;
  const run = async (fn: () => Promise<unknown>, ok: string) => {
    try {
      await fn();
      toast.success(ok);
    } catch (e) {
      toast.error(getApiErrorMessage(e));
    }
  };

  const saveRow = (r: StudentGradeEntryDto) => {
    const e = edits[r.gradeRecordId];
    if (!e) return;
    const ca = Number(e.ca), ex = Number(e.exam);
    if (!Number.isFinite(ca) || !Number.isFinite(ex)) return toast.error("Scores must be numbers.");
    void run(async () => {
      await updateGrade.mutateAsync({ gradeRecordId: r.gradeRecordId, continuousScore: ca, examScore: ex });
      setEdits(({ [r.gradeRecordId]: _drop, ...rest }) => rest);
    }, `Saved ${r.studentName}.`);
  };

  return (
    <div className="space-y-6">
      <div className="grid grid-cols-2 lg:grid-cols-4 gap-4">
        <Metric label="Sections" value={dash.data?.assignedSectionsCount ?? "—"} />
        <Metric label="Students" value={dash.data?.totalStudentsCount ?? "—"} />
        <Metric label="Assignments to grade" value={dash.data?.pendingAssignmentsToGradeCount ?? "—"} />
        <Metric label="Department" value={<span className="text-base">{dash.data?.departmentName ?? "—"}</span>} />
      </div>

      {institution.has("Classes") && <HomeroomRegister />}
      {schoolMarks && <HomeroomResults />}

      <Card title={schoolMarks ? "My subject classes" : "My sections"} subtitle={schoolMarks ? "Pick a subject class to enter its marks, take attendance and manage its content" : "Pick a section to manage its gradebook and course content"}>
        <DataTable
          loading={dash.isLoading}
          error={dash.isError}
          rows={sections}
          rowKey={(s) => s.courseSectionId}
          empty="You have no assigned sections."
          columns={[
            { header: "Course", cell: (s) => `${s.courseCode}-${s.sectionNumber} ${s.courseTitle}` },
            { header: "Schedule", cell: (s) => `${s.scheduleDays} ${s.startTime}–${s.endTime}` },
            { header: "Room", cell: (s) => s.roomNumber || "TBA" },
            { header: "Enrolled", cell: (s) => `${s.enrolledStudentsCount}/${s.maxCapacity}` },
            {
              header: "",
              cell: (s) => (
                <Button size="sm" variant={s.courseSectionId === sectionId ? "primary" : "outline"} onClick={() => setSectionId(s.courseSectionId)}>
                  Open
                </Button>
              ),
            },
          ]}
        />
      </Card>

      {sectionId && schoolMarks && <SchoolMarksheet sectionId={sectionId} />}

      {sectionId && letterGrades && (
        <Card
          title={`Gradebook — ${active?.courseCode ?? ""}-${active?.sectionNumber ?? ""}`}
          subtitle={locked ? "Grades were submitted to the registrar and are locked. Use a change request." : "Edit scores, then submit to the registrar when final."}
          action={
            <Button
              variant="primary"
              size="sm"
              disabled={locked || gradebook.isLoading}
              isLoading={submitGrades.isPending}
              onClick={() => window.confirm("Submit final grades to the registrar? You cannot edit them afterwards.") && run(() => submitGrades.mutateAsync(sectionId), "Grades submitted to the registrar.")}
            >
              Submit grades
            </Button>
          }
        >
          <DataTable
            loading={gradebook.isLoading}
            error={gradebook.isError}
            rows={gradebook.data?.students}
            rowKey={(r) => r.gradeRecordId}
            empty="No students are enrolled in this section."
            columns={[
              { header: "Student", cell: (r) => <><span className="font-medium">{r.studentName}</span> <span className="text-xs text-slate-500">{r.studentIdNumber}</span></> },
              {
                header: "Continuous",
                cell: (r) => (
                  <input
                    className="w-20 rounded border border-slate-300 dark:border-slate-700 bg-transparent px-2 py-1 font-mono"
                    disabled={r.isLocked}
                    value={edits[r.gradeRecordId]?.ca ?? String(r.continuousAssessmentScore)}
                    onChange={(e) => setEdits((p) => ({ ...p, [r.gradeRecordId]: { ca: e.target.value, exam: p[r.gradeRecordId]?.exam ?? String(r.examScore) } }))}
                  />
                ),
              },
              {
                header: "Exam",
                cell: (r) => (
                  <input
                    className="w-20 rounded border border-slate-300 dark:border-slate-700 bg-transparent px-2 py-1 font-mono"
                    disabled={r.isLocked}
                    value={edits[r.gradeRecordId]?.exam ?? String(r.examScore)}
                    onChange={(e) => setEdits((p) => ({ ...p, [r.gradeRecordId]: { exam: e.target.value, ca: p[r.gradeRecordId]?.ca ?? String(r.continuousAssessmentScore) } }))}
                  />
                ),
              },
              { header: "Final", cell: (r) => <span className="font-mono">{r.finalScore}</span> },
              { header: "Grade", cell: (r) => <Badge variant="neutral">{r.finalLetterGrade}</Badge> },
              {
                header: "",
                cell: (r) =>
                  r.isLocked ? (
                    <Button size="sm" variant="outline" onClick={() => { setChangeFor(r); setChangeCa(String(r.continuousAssessmentScore)); setChangeExam(String(r.examScore)); setJustification(""); }}>
                      Request change
                    </Button>
                  ) : (
                    <Button size="sm" variant="outline" disabled={!edits[r.gradeRecordId]} onClick={() => saveRow(r)}>Save</Button>
                  ),
              },
            ]}
          />
        </Card>
      )}

      {sectionId && (
        <Card
          title="Attendance"
          subtitle={sheet.data && !sheet.data.isScheduledDay ? "This section does not normally meet on the chosen day." : institution.isK12 ? "Mark each pupil, then save. Absences notify the pupil and their guardians." : "Mark each student, then save. Absences notify the student."}
          action={
            <div className="flex items-center gap-2">
              <input type="date" max={new Date().toISOString().slice(0, 10)} value={attDate} onChange={(e) => { setAttDate(e.target.value); setAttMarks({}); }} className="rounded border border-slate-300 dark:border-slate-700 bg-transparent px-2 py-1 text-sm" />
              <Button
                variant="primary" size="sm" isLoading={saveAttendance.isPending} disabled={Object.keys(attMarks).length === 0}
                onClick={() => run(async () => { await saveAttendance.mutateAsync({ courseSectionId: sectionId, date: attDate, marks: Object.entries(attMarks).map(([studentId, status]) => ({ studentId, status })) }); setAttMarks({}); }, "Attendance saved.")}
              >Save</Button>
            </div>
          }
        >
          <DataTable
            loading={sheet.isLoading}
            error={sheet.isError}
            rows={sheet.data?.roster}
            rowKey={(r) => r.studentId}
            empty="No enrolled students."
            columns={[
              { header: "Student", cell: (r) => `${r.studentName} (${r.studentIdNumber})` },
              {
                header: "Status",
                cell: (r) => (
                  <div className="flex gap-1">
                    {(["Present", "Late", "Absent", "Excused"] as AttendanceStatus[]).map((st) => {
                      const current = attMarks[r.studentId] ?? r.status;
                      return (
                        <Button key={st} size="sm" variant={current === st ? (st === "Absent" ? "danger" : "primary") : "outline"} onClick={() => setAttMarks((p) => ({ ...p, [r.studentId]: st }))}>{st}</Button>
                      );
                    })}
                  </div>
                ),
              },
            ]}
          />
        </Card>
      )}

      {sectionId && (
        <div className="grid grid-cols-1 lg:grid-cols-3 gap-6">
          <Card title="Announcement">
            <div className="space-y-3">
              <Input label="Title" value={annTitle} onChange={(e) => setAnnTitle(e.target.value)} />
              <Textarea label="Message" value={annBody} onChange={(e) => setAnnBody(e.target.value)} />
              <Button
                variant="primary" size="sm" isLoading={announce.isPending} disabled={!annTitle.trim() || !annBody.trim()}
                onClick={() => run(async () => { await announce.mutateAsync({ courseSectionId: sectionId, title: annTitle.trim(), contentHtml: annBody.trim(), isPinned: false }); setAnnTitle(""); setAnnBody(""); }, "Announcement posted.")}
              >Post</Button>
            </div>
          </Card>
          <Card title="New assignment">
            <div className="space-y-3">
              <Input label="Title" value={asgTitle} onChange={(e) => setAsgTitle(e.target.value)} />
              <Textarea label="Instructions" value={asgBody} onChange={(e) => setAsgBody(e.target.value)} />
              <div className="grid grid-cols-2 gap-2">
                <Input label="Max score" inputMode="decimal" value={asgMax} onChange={(e) => setAsgMax(e.target.value)} />
                <Input label="Due" type="datetime-local" value={asgDue} onChange={(e) => setAsgDue(e.target.value)} />
              </div>
              <Button
                variant="primary" size="sm" isLoading={createAssignment.isPending}
                disabled={!asgTitle.trim() || !asgDue || !(Number(asgMax) > 0)}
                onClick={() => run(async () => { await createAssignment.mutateAsync({ courseSectionId: sectionId, title: asgTitle.trim(), descriptionHtml: asgBody.trim(), maxScore: Number(asgMax), deadlineUtc: new Date(asgDue).toISOString() }); setAsgTitle(""); setAsgBody(""); setAsgDue(""); }, "Assignment created.")}
              >Create</Button>
            </div>
          </Card>
          <Card title="Upload material">
            <div className="space-y-3">
              <Input label="Title" value={matTitle} onChange={(e) => setMatTitle(e.target.value)} />
              <input type="file" onChange={(e) => setMatFile(e.target.files?.[0] ?? null)} className="block w-full text-xs" />
              <Button
                variant="primary" size="sm" isLoading={upload.isPending} disabled={!matFile || !matTitle.trim()}
                onClick={() => run(async () => { await upload.mutateAsync({ courseSectionId: sectionId, file: matFile!, title: matTitle.trim() }); setMatTitle(""); setMatFile(null); }, "Material uploaded.")}
              >Upload</Button>
            </div>
          </Card>
        </div>
      )}

      {sectionId && <TeacherCoursework facultyUserId={facultyUserId} sectionId={sectionId} />}

      <Card title="My leave requests" action={<Button size="sm" variant="primary" onClick={() => setLeaveOpen(true)}>Request leave</Button>}>
        <DataTable
          loading={leave.isLoading}
          error={leave.isError}
          rows={leave.data}
          rowKey={(l) => l.id}
          empty="No leave requests."
          columns={[
            { header: "Type", cell: (l) => l.leaveType },
            { header: "From", cell: (l) => dateOnly(l.startDate) },
            { header: "To", cell: (l) => dateOnly(l.endDate) },
            { header: "Status", cell: (l) => <Badge variant={l.status === "Approved" ? "success" : l.status === "Rejected" ? "danger" : "warning"}>{l.status}</Badge> },
          ]}
        />
      </Card>

      <Modal
        isOpen={leaveOpen}
        onClose={() => setLeaveOpen(false)}
        title="Request leave"
        footer={
          <>
            <Button variant="outline" size="sm" onClick={() => setLeaveOpen(false)}>Cancel</Button>
            <Button
              variant="primary" size="sm" isLoading={applyLeave.isPending}
              disabled={!leaveFrom || !leaveTo || leaveTo < leaveFrom || leaveReason.trim().length < 5}
              onClick={() => run(async () => { await applyLeave.mutateAsync({ leaveType, startDate: leaveFrom, endDate: leaveTo, reason: leaveReason.trim() }); setLeaveOpen(false); setLeaveFrom(""); setLeaveTo(""); setLeaveReason(""); }, `Leave request sent to your ${institution.isK12 ? "vice principal" : "department chair"}.`)}
            >Submit</Button>
          </>
        }
      >
        <div className="space-y-3">
          <Select label="Type" value={leaveType} onChange={(e) => setLeaveType(e.target.value as LeaveType)}>
            {(["Annual", "Sick", "AcademicConference", "Maternity", "Unpaid"] as LeaveType[]).map((t) => (<option key={t} value={t}>{t}</option>))}
          </Select>
          <div className="grid grid-cols-2 gap-2">
            <Input label="From" type="date" value={leaveFrom} onChange={(e) => setLeaveFrom(e.target.value)} />
            <Input label="To" type="date" value={leaveTo} onChange={(e) => setLeaveTo(e.target.value)} />
          </div>
          <Textarea label="Reason" value={leaveReason} onChange={(e) => setLeaveReason(e.target.value)} />
        </div>
      </Modal>

      <Modal
        isOpen={changeFor !== null}
        onClose={() => setChangeFor(null)}
        title={`Grade change request — ${changeFor?.studentName ?? ""}`}
        footer={
          <>
            <Button variant="outline" size="sm" onClick={() => setChangeFor(null)}>Cancel</Button>
            <Button
              variant="primary" size="sm" isLoading={requestChange.isPending} disabled={justification.trim().length < 10}
              onClick={() => run(async () => { await requestChange.mutateAsync({ gradeRecordId: changeFor!.gradeRecordId, proposedContinuousScore: Number(changeCa), proposedExamScore: Number(changeExam), justification: justification.trim() }); setChangeFor(null); }, "Change request sent to the registrar.")}
            >Send request</Button>
          </>
        }
      >
        <div className="space-y-3">
          <div className="grid grid-cols-2 gap-2">
            <Input label="Continuous" inputMode="decimal" value={changeCa} onChange={(e) => setChangeCa(e.target.value)} />
            <Input label="Exam" inputMode="decimal" value={changeExam} onChange={(e) => setChangeExam(e.target.value)} />
          </div>
          <Textarea label="Justification (min. 10 characters)" value={justification} onChange={(e) => setJustification(e.target.value)} />
        </div>
      </Modal>
    </div>
  );
};
