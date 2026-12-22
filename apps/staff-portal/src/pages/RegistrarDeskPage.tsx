import React, { useState } from "react";
import { Card, Button, Input, Modal, Select, Textarea, Badge, useToast } from "@sms/ui";
import {
  useInstitution,
  useRegistrarStudentsPage,
  useRegistrarStudentTranscript,
  useSetAcademicStandingMutation,
  useApplyAcademicHoldMutation,
  useGradeChangeRequests,
  useReviewGradeChangeMutation,
  useSemesters,
  useAcademicHolds,
  useReleaseAcademicHoldMutation,
  useProgramLookup,
  useAdmitStudentMutation,
  usePublishGradesMutation,
  getApiErrorMessage,
  type StudentSummaryDto,
  type AcademicStanding,
} from "@sms/api-client";
import { DataTable, dateTime, standingBadge } from "../components/bits";
import { GraduationDesk } from "./GraduationDesk";
import { AdmissionsDesk } from "./AdmissionsDesk";
import { AdvisorAssignment } from "./AdvisorAssignment";
import { TransferCreditDesk } from "./TransferCreditDesk";
import { DocumentRevoke } from "./DocumentRevoke";
import { SchoolSignInPanel } from "./SchoolSignInPanel";

const STANDINGS: AcademicStanding[] = ["GoodStanding", "AcademicProbation", "Suspended", "Dismissed"];

export const RegistrarDeskPage: React.FC = () => {
  const { toast } = useToast();
  const institution = useInstitution();
  const { words } = institution;
  const [search, setSearch] = useState("");
  const [q, setQ] = useState("");
  const [page, setPage] = useState(1);
  const PAGE_SIZE = 25;
  const students = useRegistrarStudentsPage({ search: q || undefined }, page, PAGE_SIZE);
  const totalPages = Math.max(1, Math.ceil((students.data?.total ?? 0) / PAGE_SIZE));
  type Row = NonNullable<typeof students.data>["items"][number];
  const [changePage, setChangePage] = useState(1);
  const changes = useGradeChangeRequests(changePage);
  const semesters = useSemesters();
  const review = useReviewGradeChangeMutation();
  const setStanding = useSetAcademicStandingMutation();
  const applyHold = useApplyAcademicHoldMutation();
  const publish = usePublishGradesMutation();
  const release = useReleaseAcademicHoldMutation();
  const [holdsFor, setHoldsFor] = useState<StudentSummaryDto | null>(null);
  const holds = useAcademicHolds(holdsFor?.studentId);

  const programs = useProgramLookup();
  const admit = useAdmitStudentMutation();
  const [admitting, setAdmitting] = useState(false);
  const [aFirst, setAFirst] = useState("");
  const [aLast, setALast] = useState("");
  const [aEmail, setAEmail] = useState("");
  const [aProgram, setAProgram] = useState("");
  const [aDate, setADate] = useState(() => new Date().toISOString().slice(0, 10));

  const [target, setTarget] = useState<StudentSummaryDto | null>(null);
  const [mode, setMode] = useState<"standing" | "hold" | null>(null);
  const [standing, setStandingValue] = useState<AcademicStanding>("GoodStanding");
  const [reason, setReason] = useState("");
  const [transcriptFor, setTranscriptFor] = useState<string>();
  const transcript = useRegistrarStudentTranscript(transcriptFor);
  const [semesterId, setSemesterId] = useState("");
  const [reviewNote, setReviewNote] = useState<Record<string, string>>({});

  const run = async (fn: () => Promise<unknown>, ok: string) => {
    try {
      await fn();
      toast.success(ok);
    } catch (e) {
      toast.error(getApiErrorMessage(e));
    }
  };
  const admittedMessage = (typed: string) =>
    typed.trim()
      ? `${words.student} admitted. They were emailed a link to set their password.`
      : `${words.student} admitted. Print their sign-in slip under Sign-in and guardians once they are placed in a class.`;
  const close = () => {
    setMode(null);
    setTarget(null);
    setReason("");
  };

  return (
    <div className="space-y-6">
      <Card
        title={`${words.student} records`}
        subtitle="Search by name, number or email"
        action={
          <Button variant="primary" size="sm" onClick={() => setAdmitting(true)}>
            Admit {words.student.toLowerCase()}
          </Button>
        }
      >
        <form
          className="flex gap-2 mb-4"
          onSubmit={(e) => {
            e.preventDefault();
            setQ(search.trim());
            setPage(1);
          }}
        >
          <div className="flex-1">
            <Input placeholder={`Search ${words.students.toLowerCase()}…`} value={search} onChange={(e) => setSearch(e.target.value)} />
          </div>
          <Button type="submit" variant="outline">
            Search
          </Button>
        </form>
        <DataTable
          loading={students.isLoading}
          error={students.isError}
          rows={students.data?.items}
          rowKey={(s) => s.studentId}
          empty={`No ${words.students.toLowerCase()} match.`}
          columns={[
            {
              header: words.student,
              cell: (s) => (
                <>
                  <span className="font-medium">{s.fullName}</span>
                  <br />
                  <span className="text-xs text-slate-500">{s.studentIdNumber}</span>
                </>
              ),
            },
            { header: words.program, cell: (s) => s.programName },
            // GPA and academic standing are university measures; K-12 results come with report cards.
            ...(institution.isK12
              ? []
              : [
                  { header: "GPA", cell: (s: Row) => <span className="font-mono">{s.cumulativeGpa.toFixed(2)}</span> },
                  { header: "Standing", cell: (s: Row) => standingBadge(s.academicStanding) },
                ]),
            {
              header: "Holds",
              cell: (s) => (
                <span className="space-x-1">
                  {s.hasActiveFinancialHold && <Badge variant="danger">Financial</Badge>}
                  {s.hasActiveAcademicHold && <Badge variant="warning">Academic</Badge>}
                  {!s.hasActiveFinancialHold && !s.hasActiveAcademicHold && "—"}
                </span>
              ),
            },
            {
              header: "",
              cell: (s) => (
                <div className="flex flex-wrap gap-1.5">
                  {institution.has("Transcript") && (
                    <Button size="sm" variant="outline" onClick={() => setTranscriptFor(s.studentId)}>
                      Transcript
                    </Button>
                  )}
                  {institution.has("AcademicStanding") && (
                    <Button
                      size="sm"
                      variant="outline"
                      onClick={() => {
                        setTarget(s);
                        setMode("standing");
                        setStandingValue(s.academicStanding);
                      }}
                    >
                      Standing
                    </Button>
                  )}
                  <Button
                    size="sm"
                    variant="outline"
                    onClick={() => {
                      setTarget(s);
                      setMode("hold");
                    }}
                  >
                    Place hold
                  </Button>
                  {s.hasActiveAcademicHold && (
                    <Button size="sm" variant="outline" onClick={() => setHoldsFor(s)}>
                      Release hold
                    </Button>
                  )}
                </div>
              ),
            },
          ]}
        />
        <div className="flex items-center justify-between pt-3 text-xs text-slate-600 dark:text-slate-400">
          <span>{students.data?.total ?? 0} {(students.data?.total === 1 ? words.student : words.students).toLowerCase()}</span>
          <div className="flex items-center gap-2">
            <Button size="sm" variant="outline" disabled={page <= 1} onClick={() => setPage((p) => p - 1)}>Previous</Button>
            <span>Page {page} of {totalPages}</span>
            <Button size="sm" variant="outline" disabled={page >= totalPages} onClick={() => setPage((p) => p + 1)}>Next</Button>
          </div>
        </div>
      </Card>

      <Card
        title={institution.isK12 ? "Mark change requests" : "Grade change requests"}
        subtitle={institution.isK12 ? "Asked for by teachers after marks were submitted. Approving applies the new marks; an approved report card follows." : "Requested by instructors after grades were locked"}
      >
        <DataTable
          loading={changes.isLoading}
          error={changes.isError}
          rows={changes.data?.items}
          paging={{ page: changePage, total: changes.data?.total ?? 0, onPage: setChangePage }}
          rowKey={(c) => c.requestId}
          empty="No pending requests."
          columns={[
            { header: "Student", cell: (c) => `${c.studentName} (${c.studentIdNumber})` },
            { header: "Course", cell: (c) => `${c.courseCode}-${c.sectionNumber}` },
            {
              header: "Change",
              cell: (c) => (
                <span className="font-mono">
                  {institution.isK12 ? `${c.oldGrade} → ${c.newGrade}` : `${c.oldScore} (${c.oldGrade}) → ${c.newScore} (${c.newGrade})`}
                </span>
              ),
            },
            { header: "By", cell: (c) => c.instructorName },
            { header: "Justification", cell: (c) => <span className="text-xs">{c.justification}</span> },
            {
              header: "Note",
              cell: (c) => (
                <input
                  className="w-40 rounded border border-slate-300 dark:border-slate-700 bg-transparent px-2 py-1 text-xs"
                  value={reviewNote[c.requestId] ?? ""}
                  onChange={(e) => setReviewNote((p) => ({ ...p, [c.requestId]: e.target.value }))}
                />
              ),
            },
            {
              header: "",
              cell: (c) => (
                <div className="flex gap-1.5">
                  <Button
                    size="sm"
                    variant="success"
                    onClick={() => run(() => review.mutateAsync({ requestId: c.requestId, approved: true, notes: reviewNote[c.requestId] }), "Approved.")}
                  >
                    Approve
                  </Button>
                  <Button
                    size="sm"
                    variant="danger"
                    onClick={() => run(() => review.mutateAsync({ requestId: c.requestId, approved: false, notes: reviewNote[c.requestId] }), "Rejected.")}
                  >
                    Reject
                  </Button>
                </div>
              ),
            },
          ]}
        />
      </Card>

      {/* A school's results are posted by the principal's approval (Results), not published by semester. */}
      {institution.has("LetterGrades") && (
      <Card title="Publish semester grades" subtitle="Makes submitted grades visible to students">
        <div className="flex flex-wrap items-end gap-3">
          <div className="min-w-64">
            <Select label="Semester" value={semesterId} onChange={(e) => setSemesterId(e.target.value)}>
              <option value="">Select…</option>
              {(semesters.data ?? []).map((s) => (
                <option key={s.semesterId} value={s.semesterId}>
                  {s.name}
                  {s.isCurrent ? " (current)" : ""}
                </option>
              ))}
            </Select>
          </div>
          <Button
            variant="primary"
            disabled={!semesterId}
            isLoading={publish.isPending}
            onClick={() =>
              window.confirm("Publish all submitted grades for this semester?") &&
              run(async () => {
                const n = await publish.mutateAsync(semesterId);
                toast.info(`${n} grade records published.`);
              }, "Grades published.")
            }
          >
            Publish grades
          </Button>
        </div>
      </Card>
      )}

      <Modal
        isOpen={mode !== null}
        onClose={close}
        title={mode === "standing" ? `Academic standing — ${target?.fullName}` : `Academic hold — ${target?.fullName}`}
        footer={
          <>
            <Button variant="outline" size="sm" onClick={close}>
              Cancel
            </Button>
            <Button
              variant="primary"
              size="sm"
              disabled={reason.trim().length < 5}
              isLoading={setStanding.isPending || applyHold.isPending}
              onClick={() =>
                run(
                  async () => {
                    if (mode === "standing") await setStanding.mutateAsync({ studentId: target!.studentId, standing, reason: reason.trim() });
                    else await applyHold.mutateAsync({ studentId: target!.studentId, reason: reason.trim() });
                    close();
                  },
                  mode === "standing" ? "Standing updated." : "Hold placed."
                )
              }
            >
              Confirm
            </Button>
          </>
        }
      >
        <div className="space-y-3">
          {mode === "standing" && (
            <Select label="Standing" value={standing} onChange={(e) => setStandingValue(e.target.value as AcademicStanding)}>
              {STANDINGS.map((s) => (
                <option key={s} value={s}>
                  {s}
                </option>
              ))}
            </Select>
          )}
          <Textarea label="Reason (recorded in the audit log)" value={reason} onChange={(e) => setReason(e.target.value)} />
        </div>
      </Modal>

      <Modal
        isOpen={holdsFor !== null}
        onClose={() => setHoldsFor(null)}
        title={`Academic holds — ${holdsFor?.fullName ?? ""}`}
        footer={<Button variant="outline" size="sm" onClick={() => setHoldsFor(null)}>Close</Button>}
      >
        {holds.isLoading && <p className="text-sm text-slate-500">Loading…</p>}
        {holds.data && holds.data.length === 0 && <p className="text-sm text-slate-500">No active holds.</p>}
        <ul className="space-y-3">
          {(holds.data ?? []).map((h) => (
            <li key={h.id} className="flex items-start justify-between gap-3 rounded-lg border border-slate-200 dark:border-slate-800 p-3">
              <div>
                <p className="text-sm">{h.reason}</p>
                <p className="text-xs text-slate-500">Placed {dateTime(h.placedAtUtc)}</p>
              </div>
              <Button size="sm" variant="success" isLoading={release.isPending} onClick={() => run(() => release.mutateAsync(h.id), "Hold released.")}>
                Release
              </Button>
            </li>
          ))}
        </ul>
      </Modal>

      <Modal
        isOpen={admitting}
        onClose={() => setAdmitting(false)}
        title={`Admit ${words.student.toLowerCase()}`}
        footer={
          <>
            <Button variant="outline" size="sm" onClick={() => setAdmitting(false)}>Cancel</Button>
            <Button
              variant="primary"
              size="sm"
              isLoading={admit.isPending}
              // A school pupil may have no email: they sign in with their student ID and a sign-in slip from the office.
              disabled={!aFirst.trim() || !aLast.trim() || (institution.isK12 ? !!aEmail.trim() && !aEmail.includes("@") : !aEmail.includes("@")) || !aProgram}
              onClick={() =>
                run(async () => {
                  const email = aEmail.trim();
                  await admit.mutateAsync({ firstName: aFirst.trim(), lastName: aLast.trim(), email: email || null, programId: aProgram, admissionDate: aDate });
                  setAdmitting(false);
                  setAFirst(""); setALast(""); setAEmail(""); setAProgram("");
                }, admittedMessage(aEmail))
              }
            >
              Admit
            </Button>
          </>
        }
      >
        <div className="space-y-3">
          <div className="grid grid-cols-2 gap-2">
            <Input label="First name" value={aFirst} onChange={(e) => setAFirst(e.target.value)} />
            <Input label="Last name" value={aLast} onChange={(e) => setALast(e.target.value)} />
          </div>
          <Input label={institution.isK12 ? "Email (optional)" : "Email"} type="email" value={aEmail} onChange={(e) => setAEmail(e.target.value)} />
          {institution.isK12 && (
            <p className="text-xs text-slate-500">
              Pupils without an email sign in with their student ID. Print their sign-in slip under Sign-in and guardians once they are placed in a class.
            </p>
          )}
          <Select label={words.program} value={aProgram} onChange={(e) => setAProgram(e.target.value)}>
            <option value="">Select…</option>
            {(programs.data ?? []).map((p) => (<option key={p.id} value={p.id}>{p.name}</option>))}
          </Select>
          <Input label="Admission date" type="date" value={aDate} onChange={(e) => setADate(e.target.value)} />
        </div>
      </Modal>

      <Modal
        isOpen={!!transcriptFor}
        onClose={() => setTranscriptFor(undefined)}
        title="Official transcript"
        size="xl"
        footer={
          <Button variant="outline" size="sm" onClick={() => setTranscriptFor(undefined)}>
            Close
          </Button>
        }
      >
        {transcript.isLoading && <p className="text-sm text-slate-500">Loading…</p>}
        {transcript.isError && <p className="text-sm text-rose-600">{getApiErrorMessage(transcript.error)}</p>}
        {transcript.data && (
          <div className="space-y-4 text-sm">
            <p>
              <strong>{transcript.data.fullName}</strong> · {transcript.data.studentIdNumber} · {transcript.data.degreeTitle}
            </p>
            <p>
              CGPA <strong className="font-mono">{transcript.data.cumulativeGpa.toFixed(2)}</strong> · {transcript.data.totalCreditsEarned} credits · {transcript.data.standing}
            </p>
            {transcript.data.semesters.map((s) => (
              <div key={s.semesterId}>
                <p className="font-semibold">
                  {s.semesterName} — GPA {s.semesterGpa.toFixed(2)}
                </p>
                <ul className="text-xs text-slate-600 dark:text-slate-400">
                  {s.courses.map((c) => (
                    <li key={c.courseCode}>
                      {c.courseCode} {c.courseTitle} · {c.credits} cr · {c.letterGrade}
                    </li>
                  ))}
                </ul>
              </div>
            ))}
            <p className="text-xs text-slate-500 break-all">
              Issued {dateTime(transcript.data.issuedAtUtc)} · code {transcript.data.verificationCode}
            </p>
          </div>
        )}
      </Modal>
      {institution.has("SchoolSignIn") && <SchoolSignInPanel />}
      <DocumentRevoke />
      {institution.has("TransferCredit") && <TransferCreditDesk />}
      {institution.has("Advising") && <AdvisorAssignment />}
      <AdmissionsDesk />
      {institution.has("DegreeAudit") && <GraduationDesk />}
    </div>
  );
};
