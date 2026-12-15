import React, { useState } from "react";
import { Card, Badge, Button, Modal, useToast } from "@sms/ui";
import { Upload, CheckCircle2, Clock, Download } from "lucide-react";
import {
  useStudentAssignments,
  useStudentAttendance,
  useCourseModules,
  useSubmitAssignmentFileMutation,
  getApiErrorMessage,
  openProtectedFile,
  type StudentAssignmentDto,
} from "@sms/api-client";
import type { CourseSection } from "../types/student";

// Mirrors the server's allow-list for assignment uploads (the server re-validates content).
const ALLOWED_EXTENSIONS = [".pdf", ".docx", ".pptx", ".xlsx", ".zip", ".txt"];
const MAX_BYTES = 25 * 1024 * 1024;

/** Instructions/feedback arrive as HTML; show them as plain text so nothing from the server is injected as markup. */
const htmlToText = (html?: string | null): string => {
  if (!html) return "";
  return new DOMParser().parseFromString(html, "text/html").body.textContent?.trim() ?? "";
};

const statusOf = (a: StudentAssignmentDto): "Pending" | "Submitted" | "Graded" =>
  a.score != null ? "Graded" : a.submittedAtUtc ? "Submitted" : "Pending";

const formatBytes = (n: number) => (n >= 1048576 ? `${(n / 1048576).toFixed(1)} MB` : `${Math.max(1, Math.round(n / 1024))} KB`);

const CourseModules: React.FC<{ section: CourseSection }> = ({ section }) => {
  const { toast } = useToast();
  const { data: modules, isLoading, isError } = useCourseModules(section.id);
  return (
    <Card title={`${section.courseCode}: ${section.courseTitle}`} subtitle="Course modules and materials">
      {isLoading && <p className="text-xs text-slate-500">Loading materials…</p>}
      {isError && <p className="text-xs text-rose-600">Could not load course materials.</p>}
      {modules && modules.length === 0 && <p className="text-xs text-slate-500">Your instructor has not published any materials yet.</p>}
      <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
        {(modules ?? []).map((m) => (
          <div key={m.moduleId} className="rounded-xl border border-slate-200 dark:border-slate-800 p-4 bg-slate-50/50 dark:bg-slate-900/50 space-y-2">
            <span className="text-xs font-bold text-primary-600 dark:text-primary-400">
              Module {m.orderIndex}
            </span>
            <h4 className="text-sm font-bold text-slate-900 dark:text-white">{m.title}</h4>
            {m.description && <p className="text-xs text-slate-600 dark:text-slate-400">{htmlToText(m.description)}</p>}
            <div className="pt-2 flex flex-wrap gap-2">
              {m.attachments.map((f) => (
                <button
                  key={f.attachmentId}
                  type="button"
                  onClick={() => openProtectedFile(f.fileUrl).catch((e) => toast.error(getApiErrorMessage(e)))}
                  className="inline-flex items-center rounded-lg border border-slate-300 dark:border-slate-700 px-3 py-1.5 text-xs font-medium hover:bg-slate-100 dark:hover:bg-slate-800"
                >
                  <Download className="mr-1.5 h-3.5 w-3.5" /> {f.fileName} ({formatBytes(f.fileSizeBytes)})
                </button>
              ))}
            </div>
          </div>
        ))}
      </div>
    </Card>
  );
};

interface CourseworkPageProps {
  enrolledSections: CourseSection[];
}

export const CourseworkPage: React.FC<CourseworkPageProps> = ({ enrolledSections }) => {
  const { toast } = useToast();
  const { data: assignments, isLoading, isError } = useStudentAssignments();
  const attendance = useStudentAttendance();
  const submitMutation = useSubmitAssignmentFileMutation();
  const [selected, setSelected] = useState<StudentAssignmentDto | null>(null);
  const [file, setFile] = useState<File | null>(null);

  const open = (a: StudentAssignmentDto) => {
    setSelected(a);
    setFile(null);
  };

  const handleFileChange = (e: React.ChangeEvent<HTMLInputElement>) => {
    const f = e.target.files?.[0];
    if (!f) return;
    const ext = "." + (f.name.split(".").pop() ?? "").toLowerCase();
    if (!ALLOWED_EXTENSIONS.includes(ext)) {
      toast.error(`Invalid file format. Allowed types: ${ALLOWED_EXTENSIONS.join(", ")}`);
      return;
    }
    if (f.size > MAX_BYTES) {
      toast.error("File size exceeds the 25 MB limit.");
      return;
    }
    setFile(f);
  };

  const submit = async () => {
    if (!file || !selected) return toast.error("Please select a file to submit.");
    try {
      await submitMutation.mutateAsync({ assignmentId: selected.assignmentId, file });
      toast.success(`Submitted ${file.name}.`);
      setSelected(null);
    } catch (err) {
      toast.error(`Submission failed: ${getApiErrorMessage(err)}`);
    }
  };

  return (
    <div className="space-y-6 animate-in fade-in duration-200">
      <Card title="Attendance" subtitle="Excused sessions are not counted against you; late counts as attended">
        {attendance.isLoading && <p className="text-xs text-slate-500">Loading…</p>}
        {attendance.data && attendance.data.length === 0 && <p className="text-xs text-slate-500">No enrolled courses.</p>}
        <div className="grid grid-cols-1 md:grid-cols-2 gap-3">
          {(attendance.data ?? []).map((a) => (
            <div key={a.courseSectionId} className="rounded-xl border border-slate-200 dark:border-slate-800 p-4">
              <div className="flex items-center justify-between">
                <span className="text-sm font-bold">{a.courseCode}</span>
                <Badge variant={a.attendancePercentage >= 85 ? "success" : a.attendancePercentage >= 75 ? "warning" : "danger"}>{a.attendancePercentage}%</Badge>
              </div>
              <p className="text-xs text-slate-500 mt-1">
                {a.sessionsRecorded} sessions · {a.present} present · {a.late} late · {a.absent} absent · {a.excused} excused
              </p>
            </div>
          ))}
        </div>
      </Card>

      {enrolledSections.map((s) => (
        <CourseModules key={s.id} section={s} />
      ))}

      <Card title="Coursework & Assignment Submissions" subtitle="Submit solutions before the deadline">
        {isLoading && <p className="text-xs text-slate-500">Loading assignments…</p>}
        {isError && <p className="text-xs text-rose-600">Could not load assignments.</p>}
        {assignments && assignments.length === 0 && <p className="text-xs text-slate-500">No assignments yet.</p>}
        <div className="space-y-4">
          {(assignments ?? []).map((a) => {
            const status = statusOf(a);
            const overdue = new Date(a.dueDateUtc).getTime() < Date.now();
            const canSubmit = status === "Pending" && (!overdue || a.allowLateSubmission);
            const feedback = htmlToText(a.feedbackHtml);
            return (
              <div key={a.assignmentId} className="rounded-2xl border border-slate-200 dark:border-slate-800 p-5 bg-white dark:bg-slate-900 shadow-sm space-y-3">
                <div className="flex flex-col sm:flex-row sm:items-start justify-between gap-2">
                  <div>
                    <div className="flex flex-wrap items-center gap-2">
                      <span className="font-bold text-slate-900 dark:text-white text-sm sm:text-base">{a.title}</span>
                      <Badge variant="neutral">{a.courseCode}</Badge>
                      <Badge variant="purple">{a.maxScore} Max Points</Badge>
                    </div>
                    <p className="text-xs text-slate-600 dark:text-slate-400 mt-1 max-w-2xl whitespace-pre-line">
                      {htmlToText(a.instructionsHtml)}
                    </p>
                  </div>
                  <Badge variant={status === "Graded" ? "success" : status === "Submitted" ? "info" : overdue ? "danger" : "warning"}>
                    {status === "Pending" && overdue ? "Overdue" : status}
                  </Badge>
                </div>

                <div className="flex flex-wrap items-center justify-between border-t border-slate-100 dark:border-slate-800 pt-3 gap-3">
                  <span className="flex items-center gap-1.5 text-xs text-slate-700 dark:text-slate-300 font-medium font-mono">
                    <Clock className="h-3.5 w-3.5 text-slate-500 dark:text-slate-400" />
                    Due: {new Date(a.dueDateUtc).toLocaleString()}
                  </span>
                  <div>
                    {canSubmit ? (
                      <Button size="sm" variant="primary" onClick={() => open(a)}>
                        <Upload className="h-3.5 w-3.5 mr-1.5" /> Submit Assignment
                      </Button>
                    ) : status === "Submitted" ? (
                      <div className="flex items-center gap-2 text-xs text-emerald-700 dark:text-emerald-400 font-medium">
                        <CheckCircle2 className="h-4 w-4" />
                        Submitted {a.submittedAtUtc ? new Date(a.submittedAtUtc).toLocaleString() : ""}
                      </div>
                    ) : status === "Graded" ? (
                      <div className="flex items-center gap-2">
                        <span className="text-xs text-slate-500">Grade:</span>
                        <span className="text-sm font-extrabold text-emerald-700 dark:text-emerald-400 font-mono tabular-nums">
                          {a.score} / {a.maxScore}
                        </span>
                      </div>
                    ) : (
                      <span className="text-xs text-slate-500">Submissions closed</span>
                    )}
                  </div>
                </div>

                {feedback && (
                  <div className="rounded-xl bg-emerald-50 border border-emerald-200 dark:border-emerald-800 dark:bg-emerald-950/40 p-3 text-xs text-emerald-900 dark:text-emerald-200">
                    <span className="font-bold">Faculty Feedback: </span>
                    {feedback}
                  </div>
                )}
              </div>
            );
          })}
        </div>
      </Card>

      <Modal
        isOpen={selected !== null}
        onClose={() => setSelected(null)}
        title={selected ? `Submit: ${selected.title}` : "Submit Assignment"}
        footer={
          <>
            <Button variant="outline" size="sm" onClick={() => setSelected(null)}>
              Cancel
            </Button>
            <Button variant="primary" size="sm" isLoading={submitMutation.isPending} disabled={!file} onClick={submit}>
              Upload & Confirm Submission
            </Button>
          </>
        }
      >
        <div className="space-y-4">
          <div className="rounded-xl border border-slate-200 dark:border-slate-800 bg-slate-50 dark:bg-slate-800/50 p-3 text-xs text-slate-600 dark:text-slate-400">
            <p className="font-semibold text-slate-800 dark:text-slate-200">Submission Guidelines:</p>
            <ul className="list-disc pl-5 mt-1 space-y-0.5">
              <li>Allowed file types: {ALLOWED_EXTENSIONS.join(", ")}</li>
              <li>Maximum file size: 25 MB</li>
              <li>The server checks the file's actual content type, not just its name</li>
            </ul>
          </div>
          <input
            type="file"
            onChange={handleFileChange}
            accept={ALLOWED_EXTENSIONS.join(",")}
            className="block w-full text-xs text-slate-500 file:mr-4 file:py-2.5 file:px-4 file:rounded-lg file:border-0 file:text-xs file:font-semibold file:bg-primary-50 file:text-primary-700 dark:file:bg-primary-950/60 dark:file:text-primary-300 hover:file:bg-primary-100 cursor-pointer min-h-[44px]"
          />
          {file && (
            <p className="text-xs text-emerald-700 dark:text-emerald-400 font-medium">
              Selected: {file.name} ({(file.size / 1024).toFixed(1)} KB)
            </p>
          )}
        </div>
      </Modal>
    </div>
  );
};
