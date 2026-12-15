import React, { useEffect, useState } from "react";
import { Card, Button, Select, useToast } from "@sms/ui";
import { useReportCatalog, useReportSemesters, useReport, downloadReportCsv, getApiErrorMessage } from "@sms/api-client";

export const ReportsPage: React.FC = () => {
  const { toast } = useToast();
  const catalog = useReportCatalog();
  const semesters = useReportSemesters();
  const [key, setKey] = useState("");
  const [semesterId, setSemesterId] = useState("");

  useEffect(() => {
    if (!key && catalog.data?.length) setKey(catalog.data[0].key);
  }, [catalog.data, key]);
  useEffect(() => {
    if (!semesterId && semesters.data?.length) setSemesterId((semesters.data.find((s) => s.isCurrent) ?? semesters.data[0]).id);
  }, [semesters.data, semesterId]);

  const info = catalog.data?.find((c) => c.key === key);
  const needs = info?.needsSemester ?? false;
  const report = useReport(key || undefined, needs ? semesterId || undefined : undefined);
  const t = report.data;

  return (
    <div className="space-y-6">
      <Card title="Reports" subtitle="Run a report on screen or download it as a spreadsheet (CSV)">
        <div className="grid sm:grid-cols-3 gap-3 items-end">
          <Select label="Report" value={key} onChange={(e) => setKey(e.target.value)}>
            {(catalog.data ?? []).map((c) => <option key={c.key} value={c.key}>{c.title}</option>)}
          </Select>
          {needs ? (
            <Select label="Semester" value={semesterId} onChange={(e) => setSemesterId(e.target.value)}>
              {(semesters.data ?? []).map((s) => <option key={s.id} value={s.id}>{s.name}{s.isCurrent ? " (current)" : ""}</option>)}
            </Select>
          ) : <div />}
          <Button
            variant="outline"
            disabled={!t}
            onClick={async () => {
              try {
                await downloadReportCsv(key, needs ? semesterId : undefined);
              } catch (e) {
                toast.error(getApiErrorMessage(e));
              }
            }}
          >
            Download CSV
          </Button>
        </div>
        {info && <p className="text-xs text-slate-500 mt-3">{info.description}</p>}
      </Card>

      <Card title={t?.title ?? "Results"}>
        {report.isLoading && <p className="text-sm text-slate-500">Running…</p>}
        {report.isError && <p className="text-sm text-rose-600">{getApiErrorMessage(report.error, "The report could not be run.")}</p>}
        {t && (t.rows.length === 0 ? (
          <p className="text-sm text-slate-500">No data for this report.</p>
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full text-sm">
              <thead>
                <tr className="text-left text-xs uppercase text-slate-500 border-b border-slate-200 dark:border-slate-800">
                  {t.columns.map((c) => <th key={c} className="py-2 pr-4 font-semibold">{c}</th>)}
                </tr>
              </thead>
              <tbody>
                {t.rows.map((row, i) => (
                  <tr key={i} className="border-b border-slate-100 dark:border-slate-800/60">
                    {row.map((cell, j) => <td key={j} className="py-1.5 pr-4 tabular-nums">{cell}</td>)}
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        ))}
      </Card>
    </div>
  );
};
