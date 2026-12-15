import React, { useState } from "react";
import { Card, Button, Input } from "@sms/ui";
import { useStudentLookup, useVerificationLetter, getApiErrorMessage } from "@sms/api-client";
import { DataTable, dateTime } from "../components/bits";

export const SecretaryDeskPage: React.FC = () => {
  const [search, setSearch] = useState("");
  const [q, setQ] = useState("");
  const [studentId, setStudentId] = useState<string>();
  const students = useStudentLookup(q);
  const letter = useVerificationLetter(studentId);
  const l = letter.data;

  return (
    <div className="space-y-6">
      <Card title="Enrollment verification letters" subtitle="Find a student, then issue a letter with a verifiable reference">
        <form
          className="flex gap-2 mb-4"
          onSubmit={(e) => {
            e.preventDefault();
            setQ(search.trim());
          }}
        >
          <div className="flex-1">
            <Input placeholder="Name or student number (min. 2 characters)" value={search} onChange={(e) => setSearch(e.target.value)} />
          </div>
          <Button type="submit" variant="outline">
            Search
          </Button>
        </form>
        <DataTable
          loading={students.isLoading}
          error={students.isError}
          rows={students.data}
          rowKey={(s) => s.studentId}
          columns={[
            { header: "Student", cell: (s) => `${s.fullName} (${s.studentIdNumber})` },
            { header: "Program", cell: (s) => s.programName },
            {
              header: "",
              cell: (s) => (
                <Button size="sm" variant="outline" onClick={() => setStudentId(s.studentId)}>
                  Issue letter
                </Button>
              ),
            },
          ]}
        />
      </Card>

      {studentId && (
        <Card
          title="Verification letter"
          action={
            <Button size="sm" variant="outline" disabled={!l} onClick={() => window.print()}>
              Print
            </Button>
          }
        >
          {letter.isLoading && <p className="text-sm text-slate-500">Issuing…</p>}
          {letter.isError && <p className="text-sm text-rose-600">{getApiErrorMessage(letter.error)}</p>}
          {l && (
            <div className="max-w-2xl space-y-3 text-sm leading-relaxed">
              <p className="text-xs text-slate-500">
                Reference {l.referenceNumber} · issued {dateTime(l.issuedAtUtc)}
              </p>
              <p>
                This certifies that <strong>{l.studentFullName}</strong> (ID {l.studentIdNumber}) is enrolled in the <strong>{l.programName}</strong> ({l.degreeType}) programme for{" "}
                <strong>{l.currentSemesterName}</strong>, in <strong>{l.standing}</strong>, with a cumulative GPA of <strong>{l.cumulativeGpa.toFixed(2)}</strong> and {l.totalCreditsEarned} credits earned.
              </p>
              <p className="text-xs text-slate-500 break-all">
                Verify at {l.verificationUrl}
                <br />
                Seal {l.securityStampHash}
              </p>
            </div>
          )}
        </Card>
      )}
    </div>
  );
};
