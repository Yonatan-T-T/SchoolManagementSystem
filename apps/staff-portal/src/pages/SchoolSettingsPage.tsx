import React, { useEffect, useState } from "react";
import { Card, Button, Input, Select, Checkbox, Badge, useToast } from "@sms/ui";
import {
  useInstitutionSettings,
  useUpdateInstitutionSettingsMutation,
  gradeName,
  getApiErrorMessage,
  type InstitutionMode,
  type UpdateInstitutionSettingsCommand,
} from "@sms/api-client";

const GRADES = Array.from({ length: 15 }, (_, i) => i - 2); // KG 1 (-2) to Grade 12

/** SuperAdmin: the school type (university or K-12) and the school-wide choices from the K-12 design. */
export const SchoolSettingsPage: React.FC = () => {
  const { toast } = useToast();
  const settings = useInstitutionSettings();
  const save = useUpdateInstitutionSettingsMutation();
  const [form, setForm] = useState<UpdateInstitutionSettingsCommand>();

  useEffect(() => {
    const s = settings.data;
    if (s && !form) {
      setForm({
        mode: s.mode,
        schoolName: s.schoolName,
        pupilSignInFromGrade: s.pupilSignInFromGrade,
        promotionPassMark: s.promotionPassMark,
        showClassRank: s.showClassRank,
        holdReportCardForUnpaidFees: s.holdReportCardForUnpaidFees,
        showEthiopianCalendar: s.showEthiopianCalendar,
      });
    }
  }, [settings.data, form]);

  if (settings.isLoading || !form) {
    return <Card title="School settings">{settings.isError ? <p className="text-sm text-red-600">{getApiErrorMessage(settings.error)}</p> : <p className="text-sm text-slate-500">Loading…</p>}</Card>;
  }

  const canChangeMode = settings.data?.canChangeMode ?? false;
  const isK12 = form.mode === "K12";
  const set = (patch: Partial<UpdateInstitutionSettingsCommand>) => setForm({ ...form, ...patch });
  const passMark = Number(form.promotionPassMark);

  const submit = async () => {
    if (form.mode !== settings.data?.mode &&
        !window.confirm(`Change the school type to ${form.mode === "K12" ? "K-12 school" : "university"}? This can only be done before any students are added.`)) {
      return;
    }
    try {
      await save.mutateAsync({ ...form, schoolName: form.schoolName?.trim() || null, promotionPassMark: passMark });
      toast.success("School settings saved.");
    } catch (e) {
      toast.error(getApiErrorMessage(e));
    }
  };

  return (
    <div className="space-y-6">
      <Card title="School type" subtitle="Chosen once, when the system is set up">
        <div className="space-y-3 max-w-xl">
          <Select
            label="This installation runs"
            value={form.mode}
            disabled={!canChangeMode}
            onChange={(e) => set({ mode: e.target.value as InstitutionMode })}
          >
            <option value="University">A university (programs, credits, GPA)</option>
            <option value="K12">A K-12 school (KG to Grade 12, report cards)</option>
          </Select>
          {canChangeMode ? (
            <p className="text-xs text-slate-500">No students have been added yet, so the school type can still be changed.</p>
          ) : (
            <p className="text-xs text-slate-500">
              <Badge variant="neutral">Locked</Badge> Students have been added, so the school type can no longer change: existing records would lose their meaning.
            </p>
          )}
          <Input
            label="School name"
            value={form.schoolName ?? ""}
            maxLength={150}
            onChange={(e) => set({ schoolName: e.target.value })}
            helperText="Shown in the portals and on printed documents."
          />
        </div>
      </Card>

      <Card title="K-12 options" subtitle={isK12 ? "How this school runs" : "Used only when the school type is K-12"}>
        <div className="grid grid-cols-1 md:grid-cols-2 gap-4 max-w-3xl">
          <Select
            label="Pupils get their own sign-in from"
            value={form.pupilSignInFromGrade}
            onChange={(e) => set({ pupilSignInFromGrade: Number(e.target.value) })}
            helperText="Younger pupils are reached through their parents or guardians."
          >
            {GRADES.map((g) => (
              <option key={g} value={g}>{gradeName(g)}</option>
            ))}
          </Select>
          <Input
            label="Pass mark for promotion (year average, out of 100)"
            inputMode="decimal"
            value={String(form.promotionPassMark)}
            onChange={(e) => set({ promotionPassMark: e.target.value as unknown as number })}
            error={Number.isFinite(passMark) && passMark >= 0 && passMark <= 100 ? undefined : "Enter a number from 0 to 100."}
            helperText="The principal approves every promotion, so exceptions are possible."
          />
          <Checkbox
            label="Show rank in class on report cards"
            checked={form.showClassRank}
            onChange={(e) => set({ showClassRank: e.target.checked })}
          />
          <Checkbox
            label="Hold back report cards while fees are unpaid"
            description="Off: an unpaid balance is only shown to the finance office and the family."
            checked={form.holdReportCardForUnpaidFees}
            onChange={(e) => set({ holdReportCardForUnpaidFees: e.target.checked })}
          />
          <Checkbox
            label="Print Ethiopian calendar dates"
            description="Report cards and documents show both calendars, for example Sene 30, 2018 E.C. / 7 July 2026."
            checked={form.showEthiopianCalendar}
            onChange={(e) => set({ showEthiopianCalendar: e.target.checked })}
          />
        </div>
      </Card>

      <div className="flex justify-end">
        <Button variant="primary" isLoading={save.isPending} disabled={!(passMark >= 0 && passMark <= 100)} onClick={submit}>
          Save settings
        </Button>
      </div>
    </div>
  );
};
