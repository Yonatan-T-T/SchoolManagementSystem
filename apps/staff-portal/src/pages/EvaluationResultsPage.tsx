import React from "react";
import { Card, Badge } from "@sms/ui";
import { useEvaluationResults } from "@sms/api-client";
import { useAuth } from "@sms/auth";
import { DataTable } from "../components/bits";

const OVERSIGHT = ["DepartmentHead", "Dean", "AcademicVP", "SuperAdmin"] as const;
const fmt = (n?: number | null) => (n == null ? "—" : n.toFixed(2));

export const EvaluationResultsPage: React.FC = () => {
  const { user } = useAuth();
  const oversight = !!user?.roles.some((r) => (OVERSIGHT as readonly string[]).includes(r));
  const results = useEvaluationResults(oversight);

  return (
    <div className="space-y-6">
      <Card
        title={oversight ? "Course evaluation results" : "My course evaluations"}
        subtitle="Anonymous. Scores and comments appear once at least 5 students have responded (scale 1–5)."
      >
        <DataTable
          loading={results.isLoading}
          error={results.isError}
          rows={results.data}
          rowKey={(s) => s.courseSectionId}
          empty="No sections."
          columns={[
            { header: "Course", cell: (s) => <span>{s.courseCode}-{s.sectionNumber}<div className="text-xs text-slate-500">{s.courseTitle} · {s.semesterName}</div></span> },
            ...(oversight ? [{ header: "Instructor", cell: (s: { instructorName: string }) => s.instructorName }] : []),
            { header: "Responses", cell: (s) => `${s.responses} / ${s.enrolled}` },
            { header: "Clarity", cell: (s) => fmt(s.clarity) },
            { header: "Organised", cell: (s) => fmt(s.organization) },
            { header: "Fair", cell: (s) => fmt(s.fairAssessment) },
            { header: "Support", cell: (s) => fmt(s.support) },
            { header: "Overall", cell: (s) => s.visible ? <Badge variant={s.overall! >= 4 ? "success" : s.overall! >= 3 ? "warning" : "danger"}>{fmt(s.overall)}</Badge> : <span className="text-xs text-slate-500 dark:text-slate-400">Too few responses</span> },
          ]}
        />
      </Card>
      {(results.data ?? []).filter((s) => s.visible && s.comments.length > 0).map((s) => (
        <Card key={s.courseSectionId} title={`Comments — ${s.courseCode}-${s.sectionNumber}`} subtitle={s.semesterName}>
          <ul className="space-y-2 text-sm">
            {s.comments.map((c, i) => <li key={i} className="rounded border border-slate-200 dark:border-slate-800 p-2 whitespace-pre-wrap">{c}</li>)}
          </ul>
        </Card>
      ))}
    </div>
  );
};
