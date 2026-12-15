import React, { useEffect } from "react";
import { Badge, Button } from "@sms/ui";
import { PAGE_SIZE } from "@sms/api-client";

export const money = (n: number | undefined | null, currency = "USD") =>
  new Intl.NumberFormat(undefined, { style: "currency", currency }).format(n ?? 0);

export const dateTime = (iso?: string | null) => (iso ? new Date(iso).toLocaleString() : "—");
export const dateOnly = (iso?: string | null) => (iso ? new Date(iso).toLocaleDateString() : "—");

/** Strips markup so server-provided HTML is shown as plain text. */
export const htmlToText = (html?: string | null) =>
  html ? (new DOMParser().parseFromString(html, "text/html").body.textContent?.trim() ?? "") : "";

export interface Column<T> {
  header: string;
  cell: (row: T) => React.ReactNode;
  className?: string;
}

export function DataTable<T>({
  columns,
  rows,
  rowKey,
  empty = "Nothing to show.",
  loading,
  error,
  paging,
}: {
  columns: Column<T>[];
  rows: T[] | undefined;
  rowKey: (row: T) => string;
  empty?: string;
  loading?: boolean;
  error?: boolean;
  /** For server-paged lists: shows Previous/Next and the total under the table. */
  paging?: { page: number; total: number; onPage: (page: number) => void };
}) {
  const pages = paging ? Math.max(1, Math.ceil(paging.total / PAGE_SIZE)) : 1;
  // The last page can empty out (items approved or removed): step back instead of showing a blank page.
  useEffect(() => {
    if (paging && !loading && paging.page > pages) paging.onPage(pages);
  }, [paging?.page, pages, loading]); // eslint-disable-line react-hooks/exhaustive-deps

  if (loading) return <p className="text-sm text-slate-500 py-4">Loading…</p>;
  if (error) return <p className="text-sm text-rose-600 py-4">Could not load this data.</p>;
  if (!rows || rows.length === 0) return <p className="text-sm text-slate-500 py-4">{empty}</p>;
  return (
    <div>
    <div className="overflow-x-auto">
      <table className="w-full text-sm">
        <thead>
          <tr className="text-left text-xs text-slate-500 border-b border-slate-200 dark:border-slate-800">
            {columns.map((c) => (
              <th key={c.header} className={`py-2 pr-4 font-semibold ${c.className ?? ""}`}>{c.header}</th>
            ))}
          </tr>
        </thead>
        <tbody className="divide-y divide-slate-100 dark:divide-slate-800">
          {rows.map((r) => (
            <tr key={rowKey(r)} className="align-middle">
              {columns.map((c) => (
                <td key={c.header} className={`py-2.5 pr-4 text-slate-800 dark:text-slate-200 ${c.className ?? ""}`}>{c.cell(r)}</td>
              ))}
            </tr>
          ))}
        </tbody>
      </table>
    </div>
    {paging && paging.total > PAGE_SIZE && (
      <div className="flex items-center justify-between pt-3 text-xs text-slate-600 dark:text-slate-400">
        <span>{paging.total} in total</span>
        <div className="flex items-center gap-2">
          <Button size="sm" variant="outline" disabled={paging.page <= 1} onClick={() => paging.onPage(paging.page - 1)}>Previous</Button>
          <span>Page {paging.page} of {pages}</span>
          <Button size="sm" variant="outline" disabled={paging.page >= pages} onClick={() => paging.onPage(paging.page + 1)}>Next</Button>
        </div>
      </div>
    )}
    </div>
  );
}

export const Metric: React.FC<{ label: string; value: React.ReactNode; hint?: string }> = ({ label, value, hint }) => (
  <div className="rounded-2xl border border-slate-200/80 dark:border-slate-800 bg-white dark:bg-slate-900 p-4 shadow-card">
    <p className="text-xs font-semibold text-slate-500">{label}</p>
    <p className="mt-1 text-2xl font-semibold tabular-nums text-slate-900 dark:text-white">{value}</p>
    {hint && <p className="text-xs text-slate-500 mt-0.5">{hint}</p>}
  </div>
);

export const standingBadge = (s: string) => (
  <Badge variant={s === "GoodStanding" ? "success" : s === "AcademicProbation" ? "warning" : "danger"}>{s.replace(/([a-z])([A-Z])/g, "$1 $2")}</Badge>
);
