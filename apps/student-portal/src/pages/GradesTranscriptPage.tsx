import React, { useState } from "react";
import {
  Card,
  Badge,
  Button,
  Modal,
  TranscriptPrintLayout,
  ResponsiveDataView,
  useToast,
} from "@sms/ui";
import { ShieldCheck, AlertTriangle, Award, BookOpen } from "lucide-react";
import { useOfficialTranscript, getApiErrorMessage } from "@sms/api-client";
import type { StudentProfile, AcademicGrade } from "../types/student";

interface GradesTranscriptPageProps {
  student: StudentProfile;
  grades: AcademicGrade[];
  /** K-12 school: marks only (no GPA, credits, standing, letter grades or transcript); report cards come later. */
  isK12?: boolean;
}

export const GradesTranscriptPage: React.FC<GradesTranscriptPageProps> = ({
  student,
  grades,
  isK12 = false,
}) => {
  const { toast } = useToast();
  const [isTranscriptModalOpen, setIsTranscriptModalOpen] = useState(false);

  const handleOpenTranscript = () => {
    if (student.hasActiveFinancialHold) {
      toast.error("Official Transcript Locked: Financial clearance required due to outstanding tuition balance.");
      return;
    }
    setIsTranscriptModalOpen(true);
  };

  // The official transcript is issued by the server (signed, hold-checked); nothing here is computed locally.
  const transcriptQ = useOfficialTranscript("me", isTranscriptModalOpen);
  const transcript = transcriptQ.data;
  const transcriptSemesters = (transcript?.semesters ?? []).map((sem) => ({
    semesterName: sem.semesterName,
    termGpa: sem.semesterGpa,
    termCredits: sem.semesterCreditsEarned,
    courses: sem.courses.map((c) => ({
      courseCode: c.courseCode,
      courseTitle: c.courseTitle,
      credits: c.credits,
      letterGrade: c.letterGrade,
      gradePoints: c.gradePoints,
    })),
  }));

  return (
    <div className="space-y-6 animate-in fade-in duration-200">
      {/* GPA & Standing Summary Bar (university only) */}
      {!isK12 && (
      <div className="grid grid-cols-1 sm:grid-cols-3 gap-5">
        <div className="rounded-xl border border-slate-200 dark:border-slate-800 bg-white dark:bg-slate-900 p-5 shadow-sm">
          <div className="flex items-center justify-between">
            <span className="text-xs font-semibold text-slate-500 dark:text-slate-400">
              Cumulative GPA
            </span>
            <Award className="h-5 w-5 text-primary-500" />
          </div>
          <p className="mt-2 text-2xl sm:text-3xl font-semibold text-primary-600 dark:text-primary-400 tabular-nums">
            {student.cumulativeGpa.toFixed(2)} / 4.00
          </p>
          <p className="mt-1 text-xs text-slate-500 dark:text-slate-400">
            Academic standing: {student.academicStanding.replace(/([a-z])([A-Z])/g, "$1 $2")}
          </p>
        </div>

        <div className="rounded-xl border border-slate-200 dark:border-slate-800 bg-white dark:bg-slate-900 p-5 shadow-sm">
          <div className="flex items-center justify-between">
            <span className="text-xs font-semibold text-slate-500 dark:text-slate-400">
              Total Credits Earned
            </span>
            <BookOpen className="h-5 w-5 text-emerald-500" />
          </div>
          <p className="mt-2 text-2xl sm:text-3xl font-semibold text-slate-900 dark:text-white tabular-nums">
            {student.totalCreditsEarned} Credits
          </p>
          <p className="mt-1 text-xs text-slate-500 dark:text-slate-400">
            {Math.min(100, Math.round((student.totalCreditsEarned / 120) * 100))}% toward the 120-credit graduation requirement
          </p>
        </div>

        <div className="rounded-xl border border-slate-200 dark:border-slate-800 bg-white dark:bg-slate-900 p-5 shadow-sm">
          <div className="flex items-center justify-between">
            <span className="text-xs font-semibold text-slate-500 dark:text-slate-400">
              Academic Standing
            </span>
            <ShieldCheck className="h-5 w-5 text-sky-500" />
          </div>
          <p className="mt-2 text-xl font-bold text-emerald-700 dark:text-emerald-400">
            {student.academicStanding.replace(/([a-z])([A-Z])/g, "$1 $2")}
          </p>
          <p className="mt-1 text-xs text-slate-500 dark:text-slate-400">
            {student.hasActiveAcademicHold || student.hasActiveFinancialHold ? "A hold is active on your record" : "No holds on your record"}
          </p>
        </div>
      </div>
      )}

      {/* Gradebook Card */}
      <Card
        title={isK12 ? "Marks" : "Official Academic Record & Gradebook"}
        subtitle="Continuous Assessment (40%) + Final Examination (60%) = Term Score"
        action={
          isK12 ? undefined : (
          <Button
            variant={student.hasActiveFinancialHold ? "outline" : "primary"}
            size="sm"
            disabled={student.hasActiveFinancialHold}
            onClick={handleOpenTranscript}
          >
            <ShieldCheck className="mr-1.5 h-4 w-4" /> Issue Official Sealed Transcript
          </Button>
          )
        }
      >
        {student.hasActiveFinancialHold && !isK12 && (
          <div className="mb-4 rounded-xl border border-rose-300 bg-rose-50 p-4 flex items-center gap-3 dark:border-rose-900/60 dark:bg-rose-950/40">
            <AlertTriangle className="h-5 w-5 text-rose-600 dark:text-rose-400 flex-shrink-0" />
            <p className="text-xs text-rose-700 dark:text-rose-300">
              <strong className="font-semibold">Financial Clearance Hold: </strong> Official sealed transcript and diploma
              services are temporarily blocked until your overdue tuition balance is settled in the Bursar portal.
            </p>
          </div>
        )}

        <ResponsiveDataView
          data={grades as unknown as Record<string, unknown>[]}
          columns={[
            {
              header: isK12 ? "Code" : "Course Code",
              accessorKey: "courseCode",
              cell: (row) => (
                <span className="font-bold text-slate-900 dark:text-white">
                  {String(row.courseCode)}
                </span>
              ),
            },
            {
              header: isK12 ? "Subject" : "Course Title",
              accessorKey: "courseTitle",
              cell: (row) => (
                <span className="font-medium text-slate-800 dark:text-slate-200">
                  {String(row.courseTitle)}
                </span>
              ),
            },
            {
              header: "Continuous (40%)",
              accessorKey: "continuousScore",
              cell: (row) => (
                <span className="font-mono tabular-nums text-slate-700 dark:text-slate-300">
                  {Number(row.continuousScore).toFixed(1)}
                </span>
              ),
            },
            {
              header: "Exam (60%)",
              accessorKey: "examScore",
              cell: (row) => (
                <span className="font-mono tabular-nums text-slate-700 dark:text-slate-300">
                  {Number(row.examScore).toFixed(1)}
                </span>
              ),
            },
            {
              header: "Final Total",
              accessorKey: "finalScore",
              cell: (row) => (
                <span className="font-bold text-slate-900 dark:text-white font-mono tabular-nums">
                  {Number(row.finalScore).toFixed(1)}
                </span>
              ),
            },
            ...(isK12
              ? []
              : [
                  {
                    header: "Letter Grade",
                    accessorKey: "letterGrade",
                    cell: (row: Record<string, unknown>) => (
                      <Badge variant="success">{String(row.letterGrade)}</Badge>
                    ),
                  },
                  {
                    header: "Grade Points",
                    accessorKey: "gradePoints",
                    cell: (row: Record<string, unknown>) => (
                      <span className="font-semibold text-slate-800 dark:text-slate-200 font-mono tabular-nums">
                        {Number(row.gradePoints).toFixed(2)}
                      </span>
                    ),
                  },
                ]),
          ]}
          searchPlaceholder={isK12 ? "Search marks by subject..." : "Search grades by course code or title..."}
        />
      </Card>

      {/* Official Verifiable Transcript Modal */}
      {isTranscriptModalOpen && (
        <Modal
          isOpen={isTranscriptModalOpen}
          onClose={() => setIsTranscriptModalOpen(false)}
          title={`Official Academic Transcript: ${student.fullName}`}
          size="xl"
          footer={
            <Button variant="outline" size="sm" onClick={() => setIsTranscriptModalOpen(false)}>
              Close
            </Button>
          }
        >
          {transcriptQ.isLoading && <p className="text-sm text-slate-500">Issuing your official transcript…</p>}
          {transcriptQ.isError && (
            <p className="text-sm text-rose-600">{getApiErrorMessage(transcriptQ.error, "The transcript could not be issued.")}</p>
          )}
          {transcript && (
            <TranscriptPrintLayout
              studentName={transcript.fullName}
              studentIdNumber={transcript.studentIdNumber}
              programName={transcript.degreeTitle}
              facultyName={student.departmentName}
              admissionDate="—"
              cumulativeGpa={transcript.cumulativeGpa}
              totalCreditsEarned={transcript.totalCreditsEarned}
              academicStanding={transcript.standing}
              sha256Seal={transcript.cryptographicSignature}
              issuedDateUtc={transcript.issuedAtUtc}
              verificationCode={transcript.verificationCode}
              verificationUrl={`${window.location.origin}/?verify=${transcript.verificationCode}`}
              semesters={transcriptSemesters}
            />
          )}
        </Modal>
      )}
    </div>
  );
};
