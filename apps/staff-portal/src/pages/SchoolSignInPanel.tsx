import React, { useMemo, useState } from "react";
import { createPortal } from "react-dom";
import { Card, Badge, Button, Input, Modal, Select, useToast, type BadgeVariant } from "@sms/ui";
import {
  useClassGroups,
  useClassAccounts,
  useSchoolAccountActions,
  getApiErrorMessage,
  type PupilAccountDto,
  type GuardianAccountDto,
  type SignInSlipDto,
} from "@sms/api-client";
import { DataTable } from "../components/bits";

// K-12 (phase E): the school office's sign-in tools. Pupils from the sign-in grade use their student ID; guardians their phone
// number or email. A sign-in slip carries a one-time password: the first sign-in, or a reset of a forgotten password.

const STATUS: Record<string, { label: string; variant: BadgeVariant }> = {
  NoOwnSignIn: { label: "Through guardian", variant: "neutral" },
  NoSignInYet: { label: "No slip yet", variant: "warning" },
  SlipIssued: { label: "Slip given", variant: "info" },
  SlipExpired: { label: "Slip expired", variant: "danger" },
  Active: { label: "Signed in", variant: "success" },
};
const statusBadge = (s: string) => {
  const v = STATUS[s] ?? { label: s, variant: "neutral" as BadgeVariant };
  return <Badge variant={v.variant}>{v.label}</Badge>;
};
const needsSlip = (s: string) => s === "NoSignInYet" || s === "SlipExpired";

const RELATIONSHIPS = ["Mother", "Father", "Guardian", "Grandparent", "Aunt", "Uncle", "Brother", "Sister", "Other"];

const day = (iso: string) => {
  const [y, m, d] = iso.split("-").map(Number);
  return new Date(y, m - 1, d).toLocaleDateString(undefined, { day: "numeric", month: "long", year: "numeric" });
};

const Slip: React.FC<{ slip: SignInSlipDto }> = ({ slip }) => (
  <div className="sms-slip rounded-lg border-2 border-dashed border-slate-400 bg-white p-4 text-slate-900">
    <p className="text-xs font-semibold uppercase tracking-wide text-slate-500">{slip.schoolName} · Sign-in slip</p>
    <p className="mt-1 text-lg font-semibold">{slip.fullName}</p>
    <p className="text-sm text-slate-600">{slip.role} · {slip.detail}</p>
    <dl className="mt-3 grid grid-cols-[auto_1fr] gap-x-3 gap-y-1 text-sm">
      <dt className="text-slate-500">Sign in with</dt>
      <dd className="font-mono font-semibold">{slip.signInNames.join("  or  ")}</dd>
      <dt className="text-slate-500">One-time password</dt>
      <dd className="font-mono text-xl font-bold tracking-widest">{slip.oneTimePassword}</dd>
      <dt className="text-slate-500">Use it before</dt>
      <dd>{day(slip.expiresOn)}</dd>
    </dl>
    <p className="mt-3 text-xs text-slate-600">
      At the first sign-in you choose your own password; this one then stops working. Keep this slip private. If you forget your password, ask the school office for a new slip.
    </p>
  </div>
);

/** Only the slips are printed: everything else on the page is hidden while printing. */
const PrintLayer: React.FC<{ slips: SignInSlipDto[] }> = ({ slips }) =>
  createPortal(
    <div className="sms-print-slips">
      <style>{`
        @media screen { .sms-print-slips { display: none; } }
        @media print {
          body > :not(.sms-print-slips) { display: none !important; }
          .sms-print-slips { display: grid; grid-template-columns: 1fr 1fr; gap: 12mm; padding: 8mm; }
          .sms-slip { break-inside: avoid; }
        }
      `}</style>
      {slips.map((s) => <Slip key={s.userId} slip={s} />)}
    </div>,
    document.body,
  );

const AddGuardianModal: React.FC<{
  pupil: PupilAccountDto | null;
  busy: boolean;
  onClose: () => void;
  onSave: (v: { firstName: string; lastName: string; relationship: string; phone: string; email: string }) => Promise<boolean>;
}> = ({ pupil, busy, onClose, onSave }) => {
  const [firstName, setFirstName] = useState("");
  const [lastName, setLastName] = useState("");
  const [relationship, setRelationship] = useState("Mother");
  const [phone, setPhone] = useState("");
  const [email, setEmail] = useState("");
  const reset = () => { setFirstName(""); setLastName(""); setRelationship("Mother"); setPhone(""); setEmail(""); };
  const valid = firstName.trim() && lastName.trim() && (phone.trim() || email.trim());
  return (
    <Modal
      isOpen={!!pupil}
      onClose={() => { reset(); onClose(); }}
      title={pupil ? `Add a parent or guardian for ${pupil.fullName}` : ""}
      footer={
        <>
          <Button size="sm" variant="outline" onClick={() => { reset(); onClose(); }}>Cancel</Button>
          <Button size="sm" variant="primary" disabled={!valid} isLoading={busy}
            onClick={async () => { if (await onSave({ firstName, lastName, relationship, phone, email })) reset(); }}>
            Add
          </Button>
        </>
      }
    >
      <div className="space-y-3">
        <div className="grid grid-cols-2 gap-2">
          <Input label="First name" value={firstName} onChange={(e) => setFirstName(e.target.value)} />
          <Input label="Last name" value={lastName} onChange={(e) => setLastName(e.target.value)} />
        </div>
        <Select label="Relationship" value={relationship} onChange={(e) => setRelationship(e.target.value)}>
          {RELATIONSHIPS.map((r) => <option key={r} value={r}>{r}</option>)}
        </Select>
        <Input label="Phone number" inputMode="tel" placeholder="0911 22 33 44" value={phone} onChange={(e) => setPhone(e.target.value)} />
        <Input label="Email (optional)" type="email" value={email} onChange={(e) => setEmail(e.target.value)} />
        <p className="text-xs text-slate-500">
          They sign in with this phone number or email. If the number already belongs to a brother&apos;s or sister&apos;s guardian, this pupil is added to that account and no new slip is needed.
        </p>
      </div>
    </Modal>
  );
};

export const SchoolSignInPanel: React.FC = () => {
  const { toast } = useToast();
  const classes = useClassGroups();
  const [classId, setClassId] = useState("");
  const accounts = useClassAccounts(classId || undefined);
  const actions = useSchoolAccountActions();
  const [addFor, setAddFor] = useState<PupilAccountDto | null>(null);
  const [confirm, setConfirm] = useState<{ ids: string[]; names: string[]; resets: number } | null>(null);
  const [slips, setSlips] = useState<SignInSlipDto[] | null>(null);
  const [removing, setRemoving] = useState<{ pupil: PupilAccountDto; guardian: GuardianAccountDto } | null>(null);

  const data = accounts.data;
  const waiting = useMemo(() => {
    if (!data) return [] as { id: string; name: string }[];
    const list: { id: string; name: string }[] = [];
    for (const p of data.pupils) {
      if (p.canSignIn && needsSlip(p.status)) list.push({ id: p.userId, name: p.fullName });
      for (const g of p.guardians) if (needsSlip(g.status) && !list.some((x) => x.id === g.userId)) list.push({ id: g.userId, name: g.fullName });
    }
    return list;
  }, [data]);

  const ask = (people: { id: string; name: string; status: string }[]) =>
    setConfirm({ ids: people.map((p) => p.id), names: people.map((p) => p.name), resets: people.filter((p) => p.status === "Active" || p.status === "SlipIssued").length });

  const issue = async () => {
    if (!confirm) return;
    try {
      const result = await actions.issueSlips.mutateAsync(confirm.ids);
      setConfirm(null);
      setSlips(result);
    } catch (e) {
      toast.error(getApiErrorMessage(e));
    }
  };

  return (
    <Card
      title="Sign-in and guardians"
      subtitle={data
        ? `Pupils from ${data.signInFromGrade} sign in with their student ID; younger pupils through a parent or guardian. Guardians sign in with their phone number or email.`
        : "Give pupils and guardians their sign-in slips, add guardians, and reset forgotten passwords."}
      action={waiting.length > 0 ? (
        <Button size="sm" variant="primary" onClick={() => ask(waiting.map((w) => ({ ...w, status: "NoSignInYet" })))}>
          Slips for everyone waiting ({waiting.length})
        </Button>
      ) : undefined}
    >
      <div className="mb-4 max-w-xs">
        <Select label="Class" value={classId} onChange={(e) => setClassId(e.target.value)}>
          <option value="">Choose a class…</option>
          {(classes.data ?? []).map((c) => <option key={c.id} value={c.id}>{c.displayName}</option>)}
        </Select>
      </div>
      {classId && (
        <DataTable
          loading={accounts.isLoading}
          error={accounts.isError}
          rows={data?.pupils}
          rowKey={(p) => p.studentId}
          empty="No pupils are placed in this class yet."
          columns={[
            {
              header: "Pupil",
              cell: (p) => (<><span className="font-medium">{p.fullName}</span><br /><span className="font-mono text-xs text-slate-500">{p.studentIdNumber}</span></>),
            },
            {
              header: "Own sign-in",
              cell: (p) => (
                <div className="flex flex-col items-start gap-1">
                  {statusBadge(p.status)}
                  {p.canSignIn && (
                    <Button size="sm" variant="ghost" onClick={() => ask([{ id: p.userId, name: p.fullName, status: p.status }])}>
                      {needsSlip(p.status) ? "Print slip" : "Reset password"}
                    </Button>
                  )}
                </div>
              ),
            },
            {
              header: "Parents and guardians",
              cell: (p) => (
                <div className="space-y-2">
                  {p.guardians.length === 0 && <span className="text-sm text-amber-700 dark:text-amber-400">None yet</span>}
                  {p.guardians.map((g) => (
                    <div key={g.linkId} className="flex flex-wrap items-center gap-2 text-sm">
                      <span className="font-medium">{g.fullName}</span>
                      <span className="text-slate-500">{g.relationship} · {g.phone ?? g.email}</span>
                      {statusBadge(g.status)}
                      <Button size="sm" variant="ghost" onClick={() => ask([{ id: g.userId, name: g.fullName, status: g.status }])}>
                        {needsSlip(g.status) ? "Print slip" : "Reset password"}
                      </Button>
                      <Button size="sm" variant="ghost" onClick={() => setRemoving({ pupil: p, guardian: g })}>Remove</Button>
                    </div>
                  ))}
                  <Button size="sm" variant="outline" onClick={() => setAddFor(p)}>Add guardian</Button>
                </div>
              ),
            },
          ]}
        />
      )}

      <AddGuardianModal
        pupil={addFor}
        busy={actions.addGuardian.isPending}
        onClose={() => setAddFor(null)}
        onSave={async (v) => {
          if (!addFor) return false;
          try {
            const r = await actions.addGuardian.mutateAsync({
              studentId: addFor.studentId, firstName: v.firstName.trim(), lastName: v.lastName.trim(), relationship: v.relationship,
              phone: v.phone.trim() || null, email: v.email.trim() || null,
            });
            setAddFor(null);
            if (r.slip) setSlips([r.slip]);
            else toast.success(`Added to the guardian's existing account. They see ${addFor.fullName} the next time they sign in.`);
            return true;
          } catch (e) {
            toast.error(getApiErrorMessage(e));
            return false;
          }
        }}
      />

      <Modal
        isOpen={!!confirm}
        onClose={() => setConfirm(null)}
        title={confirm && confirm.ids.length === 1 ? `Sign-in slip for ${confirm.names[0]}` : `Sign-in slips for ${confirm?.ids.length ?? 0} people`}
        footer={
          <>
            <Button size="sm" variant="outline" onClick={() => setConfirm(null)}>Cancel</Button>
            <Button size="sm" variant="primary" isLoading={actions.issueSlips.isPending} onClick={() => void issue()}>Make slips</Button>
          </>
        }
      >
        <div className="space-y-2 text-sm">
          {confirm && confirm.resets > 0 && (
            <p className="rounded-lg border border-amber-200 bg-amber-50 px-3 py-2 text-amber-800 dark:border-amber-900 dark:bg-amber-950/40 dark:text-amber-300">
              {confirm.resets === 1 && confirm.ids.length === 1 ? "This person already has" : `${confirm.resets} of them already have`} a password.
              A new slip replaces it and signs them out on every device. Do this only when they ask, for example because they forgot it.
            </p>
          )}
          {confirm && confirm.ids.length > 1 && <p className="text-slate-600 dark:text-slate-300">{confirm.names.join(", ")}</p>}
          <p className="text-slate-600 dark:text-slate-300">Each slip has a one-time password that works for 14 days. It is shown only once, so print the slips straight away.</p>
        </div>
      </Modal>

      <Modal
        isOpen={!!slips}
        onClose={() => setSlips(null)}
        title={slips && slips.length === 1 ? "Sign-in slip" : `${slips?.length ?? 0} sign-in slips`}
        size="xl"
        footer={
          <>
            <Button size="sm" variant="outline" onClick={() => setSlips(null)}>Done</Button>
            <Button size="sm" variant="primary" onClick={() => window.print()}>Print</Button>
          </>
        }
      >
        <p className="mb-3 text-sm text-slate-600 dark:text-slate-300">
          These passwords are shown only now and cannot be looked up later. Print the slips, or read them out to the person, before you close this window. If a slip is lost, make a new one.
        </p>
        <div className="grid gap-3 sm:grid-cols-2">{slips?.map((s) => <Slip key={s.userId} slip={s} />)}</div>
        {slips && <PrintLayer slips={slips} />}
      </Modal>

      <Modal
        isOpen={!!removing}
        onClose={() => setRemoving(null)}
        title="Remove guardian"
        footer={
          <>
            <Button size="sm" variant="outline" onClick={() => setRemoving(null)}>Cancel</Button>
            <Button size="sm" variant="danger" isLoading={actions.removeGuardian.isPending}
              onClick={async () => {
                if (!removing) return;
                try {
                  await actions.removeGuardian.mutateAsync({ studentId: removing.pupil.studentId, linkId: removing.guardian.linkId });
                  toast.success(`${removing.guardian.fullName} no longer sees ${removing.pupil.fullName}'s record.`);
                  setRemoving(null);
                } catch (e) {
                  toast.error(getApiErrorMessage(e));
                }
              }}>
              Remove
            </Button>
          </>
        }
      >
        {removing && (
          <p className="text-sm">
            {removing.guardian.fullName} will no longer see {removing.pupil.fullName}&apos;s marks, attendance or fees. Their account stays, along with any other children linked to it.
          </p>
        )}
      </Modal>
    </Card>
  );
};
