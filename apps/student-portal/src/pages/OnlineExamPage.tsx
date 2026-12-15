import React, { useState, useMemo } from "react";
import { Card, Badge, Button, ServerCountdownTimer, useToast } from "@sms/ui";
import { CheckCircle, Flag, Save, Clock, Maximize2, Minimize2, ArrowRight, ArrowLeft, RotateCcw, ShieldAlert } from "lucide-react";
import {
  useStudentExams,
  useStartExamMutation,
  useSubmitExamAnswerMutation,
  useFinishExamMutation,
  getApiErrorMessage,
  type ExamSittingDto,
  type StudentExamListItemDto,
} from "@sms/api-client";

interface OnlineExamPageProps {
  /** The signed-in student's Guid (exam routes do not accept "me"). */
  studentId: string;
}

const htmlToText = (html: string): string => new DOMParser().parseFromString(html, "text/html").body.textContent?.trim() ?? "";

const statusBadge = (s: string): "success" | "warning" | "info" | "neutral" =>
  s === "Open" ? "success" : s === "InProgress" ? "warning" : s === "Submitted" ? "info" : "neutral";

export const OnlineExamPage: React.FC<OnlineExamPageProps> = ({ studentId }) => {
  const { toast } = useToast();
  const examsQ = useStudentExams();
  const startMutation = useStartExamMutation(studentId);
  const answerMutation = useSubmitExamAnswerMutation(studentId);
  const finishMutation = useFinishExamMutation(studentId);

  const [sitting, setSitting] = useState<ExamSittingDto | null>(null);
  // Absolute deadline derived from the server's remainingSeconds, so a wrong device clock cannot extend or cut the exam.
  const [deadlineIso, setDeadlineIso] = useState<string>("");
  const [qIndex, setQIndex] = useState(0);
  const [answers, setAnswers] = useState<Record<string, string>>({});
  const [flagged, setFlagged] = useState<Record<string, boolean>>({});
  const [savedAt, setSavedAt] = useState("");
  const [isFullscreen, setIsFullscreen] = useState(false);
  const [confirming, setConfirming] = useState(false);
  const [finalScore, setFinalScore] = useState<number | null>(null);
  const [finished, setFinished] = useState(false);

  const questions = sitting?.questions ?? [];
  const currentQ = questions[qIndex];
  const answeredCount = useMemo(() => Object.values(answers).filter((v) => v !== "").length, [answers]);

  const start = async (exam: StudentExamListItemDto) => {
    try {
      const s = await startMutation.mutateAsync(exam.examId);
      setSitting(s);
      setDeadlineIso(new Date(Date.now() + s.remainingSeconds * 1000).toISOString());
      setAnswers(Object.fromEntries(s.questions.map((q) => [q.questionId, q.currentStudentResponse ?? ""])));
      setFlagged({});
      setQIndex(0);
      setConfirming(false);
      setFinished(false);
      setFinalScore(null);
    } catch (err) {
      toast.error(`Could not start the exam: ${getApiErrorMessage(err)}`);
    }
  };

  const save = async (questionId: string, value: string, isOption: boolean) => {
    if (!sitting) return;
    setAnswers((p) => ({ ...p, [questionId]: value }));
    try {
      await answerMutation.mutateAsync({
        examSittingId: sitting.sittingId,
        questionId,
        selectedOptionId: isOption ? value : undefined,
        answerText: isOption ? undefined : value,
      });
      setSavedAt(new Date().toLocaleTimeString());
    } catch (err) {
      toast.error(`Answer not saved: ${getApiErrorMessage(err)}`);
    }
  };

  const finish = async () => {
    if (!sitting) return;
    try {
      const score = await finishMutation.mutateAsync(sitting.sittingId);
      setFinalScore(score);
    } catch (err) {
      // Past the server deadline the sitting is auto-submitted; either way the attempt is over.
      toast.info(getApiErrorMessage(err, "Exam closed."));
    } finally {
      setFinished(true);
      setConfirming(false);
      examsQ.refetch();
    }
  };

  const toggleFullscreen = () => {
    if (!document.fullscreenElement) document.documentElement.requestFullscreen().then(() => setIsFullscreen(true)).catch(() => {});
    else document.exitFullscreen().then(() => setIsFullscreen(false)).catch(() => {});
  };

  const leave = () => {
    setSitting(null);
    setFinished(false);
    if (document.fullscreenElement) document.exitFullscreen().catch(() => {});
    setIsFullscreen(false);
  };

  if (!sitting) {
    const exams = examsQ.data ?? [];
    return (
      <div className="space-y-6 animate-in fade-in duration-200">
        <Card title="Examination Hall" subtitle="The server enforces start windows and deadlines; your device clock has no effect.">
          {examsQ.isLoading && <p className="text-xs text-slate-500">Loading exams…</p>}
          {examsQ.isError && <p className="text-xs text-rose-600">Could not load exams.</p>}
          {!examsQ.isLoading && exams.length === 0 && <p className="text-xs text-slate-500">You have no scheduled exams.</p>}
          <div className="space-y-4">
            {exams.map((e) => (
              <div key={e.examId} className="rounded-2xl border border-slate-200 dark:border-slate-800 p-6 bg-white dark:bg-slate-900 shadow-sm flex flex-col md:flex-row md:items-center justify-between gap-4">
                <div className="space-y-2">
                  <div className="flex flex-wrap items-center gap-2">
                    <span className="font-bold text-slate-900 dark:text-white text-base">{e.courseCode}: {e.title}</span>
                    <Badge variant={statusBadge(e.status)}>{e.status.replace(/([a-z])([A-Z])/g, "$1 $2")}</Badge>
                    <Badge variant="purple">{e.durationMinutes} min</Badge>
                    <Badge variant="neutral">{e.totalMarks} marks</Badge>
                  </div>
                  <p className="text-xs text-slate-600 dark:text-slate-400">
                    Window: {new Date(e.startWindowUtc).toLocaleString()} – {new Date(e.endWindowUtc).toLocaleString()}
                  </p>
                  {e.status === "Submitted" && e.score != null && (
                    <p className="text-xs font-semibold text-emerald-700 dark:text-emerald-400">Score: {e.score} / {e.totalMarks}</p>
                  )}
                  {e.status === "Open" && (
                    <p className="flex items-center gap-2 text-xs text-amber-700 dark:text-amber-400 font-medium">
                      <ShieldAlert className="h-4 w-4" /> The timer starts when you launch and cannot be paused.
                    </p>
                  )}
                </div>
                {(e.status === "Open" || e.status === "InProgress") && (
                  <Button variant="primary" size="lg" isLoading={startMutation.isPending} onClick={() => start(e)}>
                    <Clock className="mr-2 h-4 w-4" />
                    {e.status === "InProgress" ? "Resume Exam" : "Launch Exam"}
                  </Button>
                )}
              </div>
            ))}
          </div>
        </Card>
      </div>
    );
  }

  return (
    <div className={`space-y-4 animate-in fade-in duration-150 ${isFullscreen ? "fixed inset-0 z-50 bg-slate-50 dark:bg-slate-950 p-6 overflow-y-auto" : ""}`}>
      <div className="rounded-2xl border border-slate-200 dark:border-slate-800 bg-white dark:bg-slate-900 p-4 sm:p-5 shadow-sm flex flex-col sm:flex-row sm:items-center justify-between gap-4">
        <div>
          <h2 className="text-base font-bold text-slate-900 dark:text-white">{sitting.courseCode}: {sitting.examTitle}</h2>
          <p className="text-xs text-slate-500 dark:text-slate-400 mt-0.5">
            {answeredCount} of {questions.length} answered • {Object.values(flagged).filter(Boolean).length} flagged
          </p>
        </div>
        <div className="flex flex-wrap items-center gap-3">
          {!finished && <ServerCountdownTimer serverDeadlineUtc={deadlineIso} onTimeExpired={finish} />}
          {savedAt && !finished && (
            <span className="inline-flex items-center gap-1.5 rounded-lg border border-slate-200 bg-slate-50 px-2.5 py-1 text-xs text-slate-600 dark:border-slate-700 dark:bg-slate-800 dark:text-slate-300 font-mono">
              <Save className="h-3.5 w-3.5 text-emerald-700" /> Saved {savedAt}
            </span>
          )}
          <Button variant="outline" size="sm" onClick={toggleFullscreen} title="Toggle fullscreen">
            {isFullscreen ? <Minimize2 className="h-4 w-4" /> : <Maximize2 className="h-4 w-4" />}
          </Button>
        </div>
      </div>

      {finished ? (
        <Card title="Exam Submitted">
          <div className="py-10 text-center space-y-4 max-w-md mx-auto">
            <CheckCircle className="mx-auto h-16 w-16 text-emerald-700" />
            <h3 className="text-xl font-bold text-slate-900 dark:text-white">Your exam has been submitted</h3>
            {finalScore != null ? (
              <p className="text-3xl font-semibold text-emerald-800 dark:text-emerald-300">{finalScore}</p>
            ) : (
              <p className="text-sm text-slate-600 dark:text-slate-400">Your answers were recorded. Written answers are graded by your instructor.</p>
            )}
            <Button variant="outline" onClick={leave}>
              <RotateCcw className="mr-1.5 h-4 w-4" /> Back to Exam Hall
            </Button>
          </div>
        </Card>
      ) : (
        currentQ && (
          <div className="grid grid-cols-1 lg:grid-cols-4 gap-6">
            <div className="lg:col-span-3 space-y-4">
              <Card
                title={
                  <div className="flex items-center justify-between w-full">
                    <span>Question {qIndex + 1} of {questions.length} <span className="text-xs font-normal text-slate-500">({currentQ.points} pts)</span></span>
                    <Button
                      variant={flagged[currentQ.questionId] ? "danger" : "outline"}
                      size="sm"
                      onClick={() => setFlagged((p) => ({ ...p, [currentQ.questionId]: !p[currentQ.questionId] }))}
                    >
                      <Flag className={`mr-1.5 h-3.5 w-3.5 ${flagged[currentQ.questionId] ? "fill-current" : ""}`} />
                      {flagged[currentQ.questionId] ? "Flagged" : "Flag"}
                    </Button>
                  </div>
                }
              >
                <div className="space-y-6">
                  <p className="text-base font-medium text-slate-900 dark:text-white leading-relaxed whitespace-pre-line">{htmlToText(currentQ.prompt)}</p>

                  {currentQ.options.length > 0 ? (
                    <div className="space-y-3">
                      {currentQ.options.map((o) => {
                        const selected = answers[currentQ.questionId] === o.optionId;
                        return (
                          <label
                            key={o.optionId}
                            className={`flex items-center gap-3.5 p-4 rounded-xl border transition-all cursor-pointer select-none min-h-[52px] ${
                              selected
                                ? "border-primary-600 bg-primary-50/80 text-primary-950 dark:border-primary-500 dark:bg-primary-950/50 dark:text-white font-medium"
                                : "border-slate-200 dark:border-slate-800 bg-white dark:bg-slate-900/60 hover:bg-slate-50 dark:hover:bg-slate-800 text-slate-800 dark:text-slate-200"
                            }`}
                          >
                            <input
                              type="radio"
                              name={`q-${currentQ.questionId}`}
                              checked={selected}
                              onChange={() => save(currentQ.questionId, o.optionId, true)}
                              className="h-5 w-5 text-primary-600"
                            />
                            <span className="text-sm leading-snug">{htmlToText(o.optionTextHtml)}</span>
                          </label>
                        );
                      })}
                    </div>
                  ) : (
                    <textarea
                      key={currentQ.questionId}
                      className="w-full min-h-[160px] rounded-xl border border-slate-300 dark:border-slate-700 bg-white dark:bg-slate-900 p-3 text-sm"
                      defaultValue={answers[currentQ.questionId] ?? ""}
                      placeholder="Type your answer…"
                      onBlur={(e) => e.target.value !== (answers[currentQ.questionId] ?? "") && save(currentQ.questionId, e.target.value, false)}
                    />
                  )}

                  <div className="flex items-center justify-between pt-4 border-t border-slate-100 dark:border-slate-800">
                    <Button variant="outline" disabled={qIndex === 0} onClick={() => setQIndex((i) => Math.max(0, i - 1))}>
                      <ArrowLeft className="mr-1.5 h-4 w-4" /> Previous
                    </Button>
                    {qIndex < questions.length - 1 ? (
                      <Button variant="primary" onClick={() => setQIndex((i) => Math.min(questions.length - 1, i + 1))}>
                        Next <ArrowRight className="ml-1.5 h-4 w-4" />
                      </Button>
                    ) : (
                      <Button variant="success" onClick={() => setConfirming(true)}>Review & Submit</Button>
                    )}
                  </div>
                </div>
              </Card>

              {confirming && (
                <div className="rounded-2xl border-2 border-emerald-300 bg-emerald-50/90 p-5 dark:border-emerald-800 dark:bg-emerald-950/60 space-y-3">
                  <h4 className="text-sm font-bold text-emerald-950 dark:text-emerald-200">Submit your examination?</h4>
                  <p className="text-xs text-emerald-900 dark:text-emerald-300">
                    You answered <strong>{answeredCount}</strong> of <strong>{questions.length}</strong> questions.
                    {questions.length - answeredCount > 0 && (
                      <span className="text-rose-700 dark:text-rose-400 font-semibold ml-1">{questions.length - answeredCount} unanswered.</span>
                    )}
                  </p>
                  <div className="flex justify-end gap-2">
                    <Button variant="outline" size="sm" onClick={() => setConfirming(false)}>Keep Reviewing</Button>
                    <Button variant="success" size="sm" isLoading={finishMutation.isPending} onClick={finish}>Confirm Final Submission</Button>
                  </div>
                </div>
              )}
            </div>

            <Card title="Question Navigator">
              <div className="grid grid-cols-4 sm:grid-cols-6 lg:grid-cols-3 gap-2.5">
                {questions.map((q, idx) => {
                  const answered = !!answers[q.questionId];
                  return (
                    <button
                      key={q.questionId}
                      onClick={() => setQIndex(idx)}
                      className={`relative flex items-center justify-center rounded-xl p-3 text-xs font-bold font-mono min-h-[44px] min-w-[44px] ${
                        idx === qIndex
                          ? "ring-2 ring-primary-600 bg-primary-600 text-white"
                          : flagged[q.questionId]
                          ? "border border-amber-300 bg-amber-50 text-amber-900"
                          : answered
                          ? "border border-emerald-300 bg-emerald-50 text-emerald-900"
                          : "border border-slate-200 dark:border-slate-800 bg-white dark:bg-slate-800 text-slate-700 dark:text-slate-300"
                      }`}
                    >
                      {idx + 1}
                    </button>
                  );
                })}
              </div>
            </Card>
          </div>
        )
      )}
    </div>
  );
};
