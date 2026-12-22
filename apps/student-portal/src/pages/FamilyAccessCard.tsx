import React, { useState } from "react";
import { Card, Button, Input, useToast } from "@sms/ui";
import { useMyGuardians, useInviteGuardianMutation, useRevokeGuardianMutation, getApiErrorMessage } from "@sms/api-client";

const EMPTY = { email: "", firstName: "", lastName: "", relationship: "" };

/** The student decides who may view their record: parents are invited here and can be removed at any time. */
export const FamilyAccessCard: React.FC = () => {
  const { toast } = useToast();
  const list = useMyGuardians();
  const invite = useInviteGuardianMutation();
  const revoke = useRevokeGuardianMutation();
  const [open, setOpen] = useState(false);
  const [f, setF] = useState(EMPTY);
  const set = (k: keyof typeof EMPTY) => (e: React.ChangeEvent<HTMLInputElement>) => setF((p) => ({ ...p, [k]: e.target.value }));

  return (
    <Card
      title="Family access"
      subtitle="People you allow to view your grades, attendance and balance (read-only)"
      action={<Button size="sm" variant="outline" onClick={() => setOpen((o) => !o)}>{open ? "Cancel" : "Invite"}</Button>}
    >
      {open && (
        <form
          className="space-y-3 mb-4"
          onSubmit={async (e) => {
            e.preventDefault();
            try {
              await invite.mutateAsync(f);
              toast.success("Invitation sent. They will get an email to set a password.");
              setF(EMPTY);
              setOpen(false);
            } catch (err) {
              toast.error(getApiErrorMessage(err));
            }
          }}
        >
          <div className="grid grid-cols-2 gap-3">
            <Input label="First name" required value={f.firstName} onChange={set("firstName")} />
            <Input label="Last name" required value={f.lastName} onChange={set("lastName")} />
          </div>
          <Input label="Email" type="email" required value={f.email} onChange={set("email")} />
          <Input label="Relationship (e.g. Mother)" required value={f.relationship} onChange={set("relationship")} />
          <Button type="submit" size="sm" variant="primary" disabled={invite.isPending}>Give access</Button>
        </form>
      )}
      {(list.data ?? []).length === 0 ? (
        <p className="text-sm text-slate-500">Nobody else can see your record.</p>
      ) : (
        <ul className="divide-y divide-slate-100 dark:divide-slate-800">
          {list.data!.map((g) => (
            <li key={g.linkId} className="py-2 flex items-center justify-between text-sm">
              <span>{g.fullName} <span className="text-slate-500">· {g.relationship} · {g.email ?? g.phoneSignIn}</span></span>
              <Button
                size="sm"
                variant="outline"
                onClick={async () => {
                  try {
                    await revoke.mutateAsync(g.linkId);
                    toast.success("Access removed.");
                  } catch (err) {
                    toast.error(getApiErrorMessage(err));
                  }
                }}
              >
                Remove
              </Button>
            </li>
          ))}
        </ul>
      )}
    </Card>
  );
};
