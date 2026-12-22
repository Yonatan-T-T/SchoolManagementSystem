import React, { useState } from "react";
import { Card, Button, Modal, ReportCardPrintLayout } from "@sms/ui";
import { useReportCards, useReportCard, getApiErrorMessage } from "@sms/api-client";

const num = (n?: number | null) => (n === null || n === undefined ? "—" : (Math.round(n * 100) / 100).toString());

/**
 * K-12: the pupil's approved report cards, one per semester, each printable and checkable with its code.
 * `childId` for a guardian's child; without it, the signed-in pupil's own.
 */
export const ReportCardsCard: React.FC<{ childId?: string; who?: "pupil" | "guardian" }> = ({ childId, who = "pupil" }) => {
  const list = useReportCards(childId ? { childId } : {});
  const [semesterId, setSemesterId] = useState<string>();
  const card = useReportCard(childId ? { childId } : {}, semesterId);
  const cards = list.data?.cards ?? [];

  return (
    <Card title="Report cards" subtitle="A report card appears here once the principal approves the class's results.">
      {list.isLoading && <p className="text-sm text-slate-500">Loading…</p>}
      {list.isError && <p className="text-sm text-rose-600">{getApiErrorMessage(list.error, "Report cards could not be loaded.")}</p>}
      {list.data?.isHeld && (
        <p className="mb-3 rounded-lg bg-amber-50 dark:bg-amber-950/40 p-3 text-sm text-amber-900 dark:text-amber-200">{list.data.heldMessage}</p>
      )}
      {list.data && cards.length === 0 && <p className="text-sm text-slate-500">{who === "guardian" ? "No report cards yet." : "You have no report cards yet."}</p>}
      <ul className="divide-y divide-slate-100 dark:divide-slate-800">
        {cards.map((c) => (
          <li key={c.semesterId} className="flex items-center justify-between gap-3 py-2 text-sm">
            <div>
              <p className="font-medium">{c.semesterName}</p>
              <p className="text-xs text-slate-500">{c.className}{c.average != null ? ` · Average ${num(c.average)}` : ""}</p>
            </div>
            <Button size="sm" variant="outline" disabled={list.data?.isHeld} onClick={() => setSemesterId(c.semesterId)}>View</Button>
          </li>
        ))}
      </ul>
      <Modal isOpen={!!semesterId} onClose={() => setSemesterId(undefined)} title="Report card" size="xl" footer={<Button size="sm" variant="outline" onClick={() => setSemesterId(undefined)}>Close</Button>}>
        {card.isLoading && <p className="text-sm text-slate-500">Loading…</p>}
        {card.isError && <p className="text-sm text-rose-600">{getApiErrorMessage(card.error, "The report card could not be loaded.")}</p>}
        {card.data && <ReportCardPrintLayout card={{ ...card.data, verificationUrl: `${window.location.origin}/?verify=${card.data.verificationCode}` }} />}
      </Modal>
    </Card>
  );
};
