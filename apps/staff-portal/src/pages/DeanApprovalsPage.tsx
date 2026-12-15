import React, { useState } from "react";
import { Card, Button, Badge, Textarea, Modal, useToast } from "@sms/ui";
import { useAuth } from "@sms/auth";
import { useExecutiveDashboard, useFacultyWorkload, usePendingLeaveApprovals, useReviewLeaveMutation, getApiErrorMessage } from "@sms/api-client";
import { DataTable, Metric, money, dateTime } from "../components/bits";

export const DeanApprovalsPage: React.FC = () => {
  const { toast } = useToast();
  const { user } = useAuth();
  const isDean = !!user?.roles.some((r) => r === "Dean" || r === "AcademicVP" || r === "SuperAdmin");
  const dash = useExecutiveDashboard();
  const workload = useFacultyWorkload();
  const [page, setPage] = useState(1);
  const pending = usePendingLeaveApprovals(isDean, page);
  const review = useReviewLeaveMutation();
  const [acting, setActing] = useState<{ id: string; approved: boolean } | null>(null);
  const [notes, setNotes] = useState("");

  const d = dash.data;
  const submit = async () => {
    if (!acting) return;
    try {
      await review.mutateAsync({ leaveRequestId: acting.id, tier: isDean ? "dean" : "chair", approved: acting.approved, notes: notes.trim() || undefined });
      toast.success(acting.approved ? "Approved." : "Rejected.");
      setActing(null);
      setNotes("");
    } catch (e) {
      toast.error(getApiErrorMessage(e));
    }
  };

  return (
    <div className="space-y-6">
      <div className="grid grid-cols-2 lg:grid-cols-4 gap-4">
        <Metric label="Students" value={d?.totalEnrolledStudents ?? "—"} />
        <Metric label="Faculty" value={d?.totalFacultyMembers ?? "—"} />
        <Metric label="Pass rate" value={`${(d?.overallPassRate ?? 0).toFixed(1)}%`} />
        <Metric label="Collection rate" value={`${(d?.overallCollectionRate ?? 0).toFixed(1)}%`} hint={`${money(d?.totalRevenueCollected)} of ${money(d?.totalRevenueBilled)}`} />
      </div>

      <Card title="Pending approvals" subtitle={isDean ? "Dean tier" : "Department chair tier"}>
        <DataTable
          loading={pending.isLoading}
          error={pending.isError}
          rows={pending.data?.items}
          paging={{ page, total: pending.data?.total ?? 0, onPage: setPage }}
          rowKey={(p) => p.itemId}
          empty="Nothing waiting for your approval."
          columns={[
            { header: "Type", cell: (p) => p.type },
            { header: "Requester", cell: (p) => p.requesterName },
            { header: "Details", cell: (p) => <span className="text-xs">{p.description}</span> },
            { header: "Stage", cell: (p) => <Badge variant="warning">{p.currentStage}</Badge> },
            { header: "Submitted", cell: (p) => dateTime(p.submittedAtUtc) },
            {
              header: "",
              cell: (p) => (
                <div className="flex gap-1.5">
                  <Button size="sm" variant="success" onClick={() => setActing({ id: p.itemId, approved: true })}>
                    Approve
                  </Button>
                  <Button size="sm" variant="danger" onClick={() => setActing({ id: p.itemId, approved: false })}>
                    Reject
                  </Button>
                </div>
              ),
            },
          ]}
        />
      </Card>

      <Card title="Grade anomalies" subtitle="Sections with unusual failure or high-grade rates">
        <DataTable
          loading={dash.isLoading}
          error={dash.isError}
          rows={d?.gradeAnomalies}
          rowKey={(g) => g.courseSectionId}
          empty="No anomalies detected."
          columns={[
            { header: "Section", cell: (g) => `${g.courseCode}-${g.sectionNumber}` },
            { header: "Instructor", cell: (g) => g.instructorName },
            { header: "Fail %", cell: (g) => g.failureRatePercentage.toFixed(1) },
            { header: "High-grade %", cell: (g) => g.highGradePercentage.toFixed(1) },
            { header: "Flag", cell: (g) => <span className="text-xs">{g.warningMessage}</span> },
          ]}
        />
      </Card>

      <Card title="Faculty workload">
        <DataTable
          loading={workload.isLoading}
          error={workload.isError}
          rows={workload.data}
          rowKey={(w) => w.facultyUserId}
          columns={[
            { header: "Faculty", cell: (w) => `${w.title} ${w.fullName}` },
            { header: "Department", cell: (w) => w.departmentName },
            { header: "Sections", cell: (w) => w.assignedSectionsCount },
            {
              header: "Credits",
              cell: (w) => (
                <span className="font-mono">
                  {w.assignedTeachingCredits}/{w.maxTeachingLoadCredits}
                </span>
              ),
            },
            { header: "", cell: (w) => (w.isOverloaded ? <Badge variant="danger">Overloaded</Badge> : null) },
          ]}
        />
      </Card>

      <Card title="Department performance">
        <DataTable
          rows={d?.departmentPerformance}
          rowKey={(x) => x.departmentId}
          columns={[
            { header: "Department", cell: (x) => x.departmentName },
            { header: "Students", cell: (x) => x.studentsCount },
            { header: "Faculty", cell: (x) => x.facultyCount },
            { header: "Avg GPA", cell: (x) => x.averageGpa.toFixed(2) },
            { header: "Pass rate", cell: (x) => `${x.passRatePercentage.toFixed(1)}%` },
          ]}
        />
      </Card>

      <Modal
        isOpen={acting !== null}
        onClose={() => setActing(null)}
        title={acting?.approved ? "Approve request" : "Reject request"}
        footer={
          <>
            <Button variant="outline" size="sm" onClick={() => setActing(null)}>
              Cancel
            </Button>
            <Button variant={acting?.approved ? "success" : "danger"} size="sm" isLoading={review.isPending} disabled={!acting?.approved && notes.trim().length < 5} onClick={submit}>
              Confirm
            </Button>
          </>
        }
      >
        <Textarea label={acting?.approved ? "Notes (optional)" : "Reason (required)"} value={notes} onChange={(e) => setNotes(e.target.value)} />
      </Modal>
    </div>
  );
};
