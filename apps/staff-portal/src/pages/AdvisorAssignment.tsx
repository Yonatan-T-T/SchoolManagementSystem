import React, { useState } from "react";
import { Card, Button, Input, Select, useToast } from "@sms/ui";
import { useAdvisors, useProgramLookup, useAssignProgramAdvisorMutation, useAssignAdvisorMutation, useStudentLookup, getApiErrorMessage } from "@sms/api-client";

/** Bulk-assign an advisor to every student of a program who has none. Single students are assigned from the student list. */
export const AdvisorAssignment: React.FC = () => {
  const { toast } = useToast();
  const advisors = useAdvisors();
  const programs = useProgramLookup();
  const assign = useAssignProgramAdvisorMutation();
  const assignOne = useAssignAdvisorMutation();
  const [search, setSearch] = useState("");
  const [studentId, setStudentId] = useState("");
  const [oneAdvisor, setOneAdvisor] = useState("");
  const found = useStudentLookup(search);
  const [programId, setProgramId] = useState("");
  const [advisorUserId, setAdvisorUserId] = useState("");

  return (
    <Card title="Advisor assignment" subtitle="Assign one student, or give every unassigned student of a program the same advisor">
      <div className="grid sm:grid-cols-3 gap-3 items-end">
        <Select label="Program" value={programId} onChange={(e) => setProgramId(e.target.value)}>
          <option value="">Select…</option>
          {(programs.data ?? []).map((p) => <option key={p.id} value={p.id}>{p.code} — {p.name}</option>)}
        </Select>
        <Select label="Advisor" value={advisorUserId} onChange={(e) => setAdvisorUserId(e.target.value)}>
          <option value="">Select…</option>
          {(advisors.data ?? []).map((a) => (
            <option key={a.userId} value={a.userId}>{a.fullName} · {a.department} ({a.adviseeCount} advisees)</option>
          ))}
        </Select>
        <Button
          variant="primary"
          disabled={!programId || !advisorUserId || assign.isPending}
          onClick={async () => {
            try {
              const n = await assign.mutateAsync({ programId, advisorUserId });
              toast.success(`${n} student(s) assigned.`);
            } catch (e) {
              toast.error(getApiErrorMessage(e));
            }
          }}
        >
          Assign
        </Button>
      </div>

      <div className="grid sm:grid-cols-4 gap-3 items-end mt-5 pt-4 border-t border-slate-200 dark:border-slate-800">
        <Input label="Find student" placeholder="Name or number…" value={search} onChange={(e) => { setSearch(e.target.value); setStudentId(""); }} />
        <Select label="Student" value={studentId} onChange={(e) => setStudentId(e.target.value)}>
          <option value="">{search.trim().length < 2 ? "Type to search…" : "Select…"}</option>
          {(found.data ?? []).map((s) => <option key={s.studentId} value={s.studentId}>{s.fullName} ({s.studentIdNumber})</option>)}
        </Select>
        <Select label="Advisor" value={oneAdvisor} onChange={(e) => setOneAdvisor(e.target.value)}>
          <option value="">Select…</option>
          {(advisors.data ?? []).map((a) => <option key={a.userId} value={a.userId}>{a.fullName}</option>)}
        </Select>
        <Button
          variant="primary"
          disabled={!studentId || !oneAdvisor || assignOne.isPending}
          onClick={async () => {
            try {
              await assignOne.mutateAsync({ studentId, advisorUserId: oneAdvisor });
              toast.success("Advisor assigned.");
            } catch (e) {
              toast.error(getApiErrorMessage(e));
            }
          }}
        >
          Assign
        </Button>
      </div>
    </Card>
  );
};
