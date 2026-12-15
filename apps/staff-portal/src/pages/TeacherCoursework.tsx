import React, { useState } from "react";
import { Card, Badge, Button, Input, Modal, Select, Textarea, useToast } from "@sms/ui";
import {
  useSectionAssignments,
  useAssignmentSubmissions,
  useGradeSubmissionMutation,
  useSectionExams,
  useExamResults,
  useCreateExamMutation,
  usePublishExamMutation,
  useGradeExamAnswerMutation,
  openProtectedFile,
  getApiErrorMessage,
  type NewExamQuestion,
} from "@sms/api-client";
import { DataTable } from "../components/bits";

type DraftQuestion = { text: string; type: NewExamQuestion["questionType"]; points: string; options: string[]; correct: number };
const blankQuestion = (): DraftQuestion => ({ text: "", type: "MultipleChoice", points: "1", options: ["", ""], correct: 0 });

/** Assignments (review submissions, grade them) and exams (create, publish, grade written answers) for one section. */
export const TeacherCoursework: React.FC<{ facultyUserId: string; sectionId: string }> = ({ facultyUserId, sectionId }) => {
  const { toast } = useToast();
  const run = async (fn: () => Promise<unknown>, ok: string) => {
    try {
      await fn();
      toast.success(ok);
    } catch (e) {
      toast.error(getApiErrorMessage(e));
    }
  };

  // ---- assignments ----
  const assignments = useSectionAssignments(facultyUserId, sectionId);
  const [reviewId, setReviewId] = useState<string>();
  const subs = useAssignmentSubmissions(facultyUserId, reviewId);
  const gradeSub = useGradeSubmissionMutation(facultyUserId);
  const [scores, setScores] = useState<Record<string, { score: string; feedback: string }>>({});
  const reviewing = assignments.data?.find((a) => a.assignmentId === reviewId);

  // ---- exams ----
  const exams = useSectionExams(facultyUserId, sectionId);
  const createExam = useCreateExamMutation(facultyUserId);
  const publish = usePublishExamMutation(facultyUserId);
  const [resultsId, setResultsId] = useState<string>();
  const results = useExamResults(facultyUserId, resultsId);
  const gradeAnswer = useGradeExamAnswerMutation(facultyUserId);
  const [marks, setMarks] = useState<Record<string, string>>({});
  const [open, setOpen] = useState(false);
  const [title, setTitle] = useState("");
  const [duration, setDuration] = useState("60");
  const [starts, setStarts] = useState("");
  const [ends, setEnds] = useState("");
  const [passMarks, setPassMarks] = useState("");
  const [questions, setQuestions] = useState<DraftQuestion[]>([blankQuestion()]);
  const patchQ = (i: number, p: Partial<DraftQuestion>) => setQuestions((qs) => qs.map((q, j) => (j === i ? { ...q, ...p } : q)));

  const total = questions.reduce((n, q) => n + (Number(q.points) || 0), 0);
  const questionsValid = questions.every((q) => {
    if (!q.text.trim() || !(Number(q.points) > 0)) return false;
    if (q.type === "MultipleChoice") return q.options.length >= 2 && q.options.every((o) => o.trim());
    return true;
  });
  const canCreate = title.trim() && starts && ends && new Date(ends) > new Date(starts) && Number(duration) > 0 && questionsValid && Number(passMarks) >= 0 && Number(passMarks) <= total;

  const submitExam = () =>
    run(async () => {
      const qs: NewExamQuestion[] = questions.map((q, i) => ({
        questionNumber: i + 1,
        questionTextHtml: q.text.trim(),
        questionType: q.type,
        points: Number(q.points),
        options:
          q.type === "MultipleChoice"
            ? q.options.map((o, k) => ({ optionTextHtml: o.trim(), isCorrect: k === q.correct, displayOrder: k + 1 }))
            : q.type === "TrueFalse"
              ? [{ optionTextHtml: "True", isCorrect: q.correct === 0, displayOrder: 1 }, { optionTextHtml: "False", isCorrect: q.correct === 1, displayOrder: 2 }]
              : [],
      }));
      await createExam.mutateAsync({
        courseSectionId: sectionId, title: title.trim(), descriptionHtml: "", durationMinutes: Number(duration),
        startWindowUtc: new Date(starts).toISOString(), endWindowUtc: new Date(ends).toISOString(),
        totalMarks: total, passMarks: Number(passMarks) || 0, randomizeQuestions: true, questions: qs,
      });
      setOpen(false); setTitle(""); setStarts(""); setEnds(""); setPassMarks(""); setQuestions([blankQuestion()]);
    }, "Exam created. Publish it when it is ready.");

  return (
    <>
      <Card title="Assignments" subtitle="Review what students submitted and grade it. Students are notified.">
        <DataTable
          loading={assignments.isLoading}
          error={assignments.isError}
          rows={assignments.data}
          rowKey={(a) => a.assignmentId}
          empty="No assignments yet."
          columns={[
            { header: "Title", cell: (a) => a.title },
            { header: "Due", cell: (a) => new Date(a.dueDateUtc).toLocaleString() },
            { header: "Submissions", cell: (a) => a.submissions },
            { header: "To grade", cell: (a) => (a.ungraded > 0 ? <Badge variant="warning">{a.ungraded}</Badge> : <span className="text-slate-500 dark:text-slate-400">0</span>) },
            { header: "", cell: (a) => <Button size="sm" variant="outline" onClick={() => setReviewId(a.assignmentId)}>Review</Button> },
          ]}
        />
      </Card>

      <Card title="Exams" action={<Button size="sm" variant="primary" onClick={() => setOpen(true)}>New exam</Button>} subtitle="Multiple-choice and true/false answers are scored automatically; written answers wait for you.">
        <DataTable
          loading={exams.isLoading}
          error={exams.isError}
          rows={exams.data}
          rowKey={(e) => e.examId}
          empty="No exams yet."
          columns={[
            { header: "Title", cell: (e) => e.title },
            { header: "Window", cell: (e) => `${new Date(e.startWindowUtc).toLocaleString()} – ${new Date(e.endWindowUtc).toLocaleString()}` },
            { header: "Marks", cell: (e) => `${e.totalMarks} (${e.questionCount} q)` },
            { header: "Sat", cell: (e) => e.sittings },
            { header: "To grade", cell: (e) => (e.awaitingGrading > 0 ? <Badge variant="warning">{e.awaitingGrading}</Badge> : <span className="text-slate-500 dark:text-slate-400">0</span>) },
            { header: "Status", cell: (e) => <Badge variant={e.isPublished ? "success" : "neutral"}>{e.isPublished ? "Published" : "Draft"}</Badge> },
            {
              header: "",
              cell: (e) => (
                <div className="flex gap-1">
                  <Button size="sm" variant="outline" disabled={e.sittings === 0} onClick={() => setResultsId(e.examId)}>Results</Button>
                  <Button size="sm" variant="outline" disabled={publish.isPending || (e.isPublished && e.sittings > 0)}
                    onClick={() => run(() => publish.mutateAsync({ examId: e.examId, publish: !e.isPublished }), e.isPublished ? "Exam unpublished." : "Exam published; students were notified.")}>
                    {e.isPublished ? "Unpublish" : "Publish"}
                  </Button>
                </div>
              ),
            },
          ]}
        />
      </Card>

      <Modal size="xl" isOpen={!!reviewId} onClose={() => setReviewId(undefined)} title={`Submissions — ${reviewing?.title ?? ""}`}>
        <DataTable
          loading={subs.isLoading}
          error={subs.isError}
          rows={subs.data}
          rowKey={(s) => s.submissionId}
          empty="Nothing submitted yet."
          columns={[
            { header: "Student", cell: (s) => `${s.studentName} (${s.studentIdNumber})` },
            { header: "File", cell: (s) => <button className="text-primary-600 underline" onClick={() => void openProtectedFile(s.fileUrl).catch((e) => toast.error(getApiErrorMessage(e)))}>{s.originalFileName}</button> },
            {
              header: `Score / ${reviewing?.maxScore ?? ""}`,
              cell: (s) => (
                <input
                  className="w-20 rounded border border-slate-300 dark:border-slate-700 bg-transparent px-2 py-1 font-mono"
                  value={scores[s.submissionId]?.score ?? (s.score ?? "").toString()}
                  onChange={(e) => setScores((p) => ({ ...p, [s.submissionId]: { score: e.target.value, feedback: p[s.submissionId]?.feedback ?? s.feedbackHtml ?? "" } }))}
                />
              ),
            },
            {
              header: "Feedback",
              cell: (s) => (
                <input
                  className="w-48 rounded border border-slate-300 dark:border-slate-700 bg-transparent px-2 py-1"
                  value={scores[s.submissionId]?.feedback ?? s.feedbackHtml ?? ""}
                  onChange={(e) => setScores((p) => ({ ...p, [s.submissionId]: { score: p[s.submissionId]?.score ?? (s.score ?? "").toString(), feedback: e.target.value } }))}
                />
              ),
            },
            {
              header: "",
              cell: (s) => {
                const e = scores[s.submissionId];
                const n = Number(e?.score);
                return (
                  <Button size="sm" variant="primary" disabled={!e || e.score === "" || !Number.isFinite(n) || n < 0 || n > (reviewing?.maxScore ?? 0)} isLoading={gradeSub.isPending}
                    onClick={() => run(async () => { await gradeSub.mutateAsync({ submissionId: s.submissionId, score: n, feedback: e!.feedback }); assignments.refetch(); }, "Graded.")}>
                    Grade
                  </Button>
                );
              },
            },
          ]}
        />
      </Modal>

      <Modal size="xl" isOpen={!!resultsId} onClose={() => setResultsId(undefined)} title={`Results — ${results.data?.title ?? ""}`}>
        <div className="space-y-4">
          {results.data?.sittings.map((s) => (
            <div key={s.sittingId} className="rounded border border-slate-200 dark:border-slate-800 p-3">
              <div className="flex items-center justify-between">
                <div className="font-medium">{s.studentName} <span className="text-xs text-slate-500">{s.studentIdNumber}</span></div>
                {s.status === "InProgress" ? (
                  <Badge variant="warning">Still sitting</Badge>
                ) : (
                  <Badge variant={s.score >= (results.data?.passMarks ?? 0) ? "success" : "danger"}>{s.score} / {s.totalMarks}</Badge>
                )}
              </div>
              {s.status !== "InProgress" && s.answers.filter((a) => a.questionType !== "MultipleChoice" && a.questionType !== "TrueFalse").map((a) => (
                <div key={a.answerId} className="mt-3 space-y-1 text-sm">
                  <div className="text-slate-500">Q{a.questionNumber}. {a.questionText}</div>
                  <div className="whitespace-pre-wrap rounded bg-slate-50 dark:bg-slate-900 p-2">{a.response || <em>No answer</em>}</div>
                  <div className="flex items-center gap-2">
                    <input
                      className="w-20 rounded border border-slate-300 dark:border-slate-700 bg-transparent px-2 py-1 font-mono"
                      value={marks[a.answerId] ?? String(a.pointsAwarded)}
                      onChange={(e) => setMarks((p) => ({ ...p, [a.answerId]: e.target.value }))}
                    />
                    <span className="text-xs text-slate-500">/ {a.maxPoints}</span>
                    <Button size="sm" variant="outline" isLoading={gradeAnswer.isPending}
                      disabled={marks[a.answerId] === undefined || !(Number(marks[a.answerId]) >= 0) || Number(marks[a.answerId]) > a.maxPoints}
                      onClick={() => run(() => gradeAnswer.mutateAsync({ answerId: a.answerId, points: Number(marks[a.answerId]) }), "Score saved.")}>
                      Save
                    </Button>
                    {a.needsGrading && <Badge variant="warning">Ungraded</Badge>}
                  </div>
                </div>
              ))}
            </div>
          ))}
        </div>
      </Modal>

      <Modal
        size="lg"
        isOpen={open}
        onClose={() => setOpen(false)}
        title="New exam"
        footer={
          <>
            <Button variant="outline" size="sm" onClick={() => setOpen(false)}>Cancel</Button>
            <Button variant="primary" size="sm" isLoading={createExam.isPending} disabled={!canCreate} onClick={submitExam}>Create (total {total} marks)</Button>
          </>
        }
      >
        <div className="space-y-3">
          <Input label="Title" value={title} onChange={(e) => setTitle(e.target.value)} />
          <div className="grid grid-cols-2 gap-2">
            <Input label="Opens" type="datetime-local" value={starts} onChange={(e) => setStarts(e.target.value)} />
            <Input label="Closes" type="datetime-local" value={ends} onChange={(e) => setEnds(e.target.value)} />
            <Input label="Minutes allowed" inputMode="numeric" value={duration} onChange={(e) => setDuration(e.target.value)} />
            <Input label={`Pass mark (max ${total})`} inputMode="decimal" value={passMarks} onChange={(e) => setPassMarks(e.target.value)} />
          </div>
          {questions.map((q, i) => (
            <div key={i} className="space-y-2 rounded border border-slate-200 dark:border-slate-800 p-3">
              <div className="flex items-center justify-between text-sm font-medium">
                Question {i + 1}
                {questions.length > 1 && <Button size="sm" variant="outline" onClick={() => setQuestions((qs) => qs.filter((_, j) => j !== i))}>Remove</Button>}
              </div>
              <Textarea label="Question" value={q.text} onChange={(e) => patchQ(i, { text: e.target.value })} />
              <div className="grid grid-cols-2 gap-2">
                <Select label="Type" value={q.type} onChange={(e) => patchQ(i, { type: e.target.value as DraftQuestion["type"], correct: 0 })}>
                  <option value="MultipleChoice">Multiple choice</option>
                  <option value="TrueFalse">True / false</option>
                  <option value="ShortAnswer">Short answer (graded by you)</option>
                  <option value="SubjectiveEssay">Essay (graded by you)</option>
                </Select>
                <Input label="Points" inputMode="decimal" value={q.points} onChange={(e) => patchQ(i, { points: e.target.value })} />
              </div>
              {q.type === "MultipleChoice" && (
                <div className="space-y-1">
                  {q.options.map((o, k) => (
                    <div key={k} className="flex items-center gap-2">
                      <input type="radio" name={`correct-${i}`} checked={q.correct === k} onChange={() => patchQ(i, { correct: k })} title="Correct answer" />
                      <input className="flex-1 rounded border border-slate-300 dark:border-slate-700 bg-transparent px-2 py-1" placeholder={`Option ${k + 1}`} value={o}
                        onChange={(e) => patchQ(i, { options: q.options.map((x, m) => (m === k ? e.target.value : x)) })} />
                    </div>
                  ))}
                  <Button size="sm" variant="outline" onClick={() => patchQ(i, { options: [...q.options, ""] })}>Add option</Button>
                </div>
              )}
              {q.type === "TrueFalse" && (
                <Select label="Correct answer" value={String(q.correct)} onChange={(e) => patchQ(i, { correct: Number(e.target.value) })}>
                  <option value="0">True</option>
                  <option value="1">False</option>
                </Select>
              )}
            </div>
          ))}
          <Button size="sm" variant="outline" onClick={() => setQuestions((qs) => [...qs, blankQuestion()])}>Add question</Button>
        </div>
      </Modal>
    </>
  );
};
