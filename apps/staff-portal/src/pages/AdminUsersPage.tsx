import React, { useState } from "react";
import { Card, Badge, Button, Input, Modal, Select, useToast } from "@sms/ui";
import {
  useAdminUsers,
  useAdminDepartments,
  useCreateStaffUserMutation,
  useSetUserRolesMutation,
  useUserAdminActionMutation,
  getApiErrorMessage,
  type AdminUserDto,
  type StaffRoleName,
  useInstitution,
} from "@sms/api-client";
import { DataTable, dateTime } from "../components/bits";

const ROLES: StaffRoleName[] = ["Teacher", "Registrar", "Secretary", "Cashier", "FinanceOfficer", "FinanceDirector", "DepartmentHead", "Dean", "AcademicVP", "SuperAdmin"];
const NEEDS_DEPT: StaffRoleName[] = ["Teacher", "DepartmentHead", "Dean"];

const RolePicker: React.FC<{ value: StaffRoleName[]; onChange: (v: StaffRoleName[]) => void }> = ({ value, onChange }) => {
  const institution = useInstitution();
  return (
  <div className="flex flex-wrap gap-2">
    {ROLES.map((r) => {
      const on = value.includes(r);
      return (
        <label key={r} className={`cursor-pointer rounded-lg border px-2.5 py-1 text-xs ${on ? "border-primary-600 bg-primary-50 text-primary-800 dark:bg-primary-950 dark:text-primary-200" : "border-slate-300 dark:border-slate-700"}`}>
          <input type="checkbox" className="sr-only" checked={on} onChange={() => onChange(on ? value.filter((x) => x !== r) : [...value, r])} />
          {institution.roleLabel(r)}
        </label>
      );
    })}
  </div>
  );
};

export const AdminUsersPage: React.FC = () => {
  const { toast } = useToast();
  const institution = useInstitution();
  const [search, setSearch] = useState("");
  const [q, setQ] = useState("");
  const [page, setPage] = useState(1);
  const users = useAdminUsers(q, page);
  const departments = useAdminDepartments();
  const create = useCreateStaffUserMutation();
  const setRoles = useSetUserRolesMutation();
  const act = useUserAdminActionMutation();

  const [creating, setCreating] = useState(false);
  const [email, setEmail] = useState("");
  const [first, setFirst] = useState("");
  const [last, setLast] = useState("");
  const [roles, setNewRoles] = useState<StaffRoleName[]>([]);
  const [deptId, setDeptId] = useState("");
  const [editing, setEditing] = useState<AdminUserDto | null>(null);
  const [editRoles, setEditRoles] = useState<StaffRoleName[]>([]);

  const run = async (fn: () => Promise<unknown>, ok: string) => {
    try {
      await fn();
      toast.success(ok);
    } catch (e) {
      toast.error(getApiErrorMessage(e));
    }
  };

  const needsDept = roles.some((r) => NEEDS_DEPT.includes(r));
  const canCreate = email.includes("@") && first.trim() && last.trim() && roles.length > 0 && (!needsDept || deptId);

  return (
    <div className="space-y-6">
      <Card
        title="Staff accounts"
        subtitle="New people get an email to set their own password. Privileged roles must enrol two-factor on first sign-in."
        action={<Button variant="primary" size="sm" onClick={() => setCreating(true)}>Add staff member</Button>}
      >
        <form className="flex gap-2 mb-4" onSubmit={(e) => { e.preventDefault(); setQ(search.trim()); setPage(1); }}>
          <div className="flex-1"><Input placeholder="Search by name or email…" value={search} onChange={(e) => setSearch(e.target.value)} /></div>
          <Button type="submit" variant="outline">Search</Button>
        </form>
        <DataTable
          loading={users.isLoading}
          error={users.isError}
          rows={users.data?.items}
          paging={{ page, total: users.data?.total ?? 0, onPage: setPage }}
          rowKey={(u) => u.id}
          columns={[
            { header: "Person", cell: (u) => (<><span className="font-medium">{u.fullName}</span><br /><span className="text-xs text-slate-500">{u.email ?? u.username ?? "No email"}</span></>) },
            { header: "Roles", cell: (u) => <span className="space-x-1">{u.roles.map((r) => <Badge key={r} variant="neutral">{institution.roleLabel(r)}</Badge>)}</span> },
            { header: "Status", cell: (u) => (
              <span className="space-x-1">
                <Badge variant={u.isActive ? "success" : "danger"}>{u.isActive ? "Active" : "Deactivated"}</Badge>
                {u.isLockedOut && <Badge variant="warning">Locked</Badge>}
                {u.isMfaEnabled && <Badge variant="info">2FA</Badge>}
              </span>
            ) },
            { header: "Last sign-in", cell: (u) => dateTime(u.lastLoginAtUtc) },
            {
              header: "",
              cell: (u) => (
                <div className="flex flex-wrap gap-1.5">
                  {!u.roles.includes("Student") && (
                    <Button size="sm" variant="outline" onClick={() => { setEditing(u); setEditRoles(u.roles as StaffRoleName[]); }}>Roles</Button>
                  )}
                  {u.isLockedOut && <Button size="sm" variant="outline" onClick={() => run(() => act.mutateAsync({ userId: u.id, action: "unlock" }), "Unlocked.")}>Unlock</Button>}
                  {u.isMfaEnabled && (
                    <Button size="sm" variant="outline" onClick={() => window.confirm(`Remove ${u.fullName}'s authenticator? They must enrol a new one at next sign-in.`) && run(() => act.mutateAsync({ userId: u.id, action: "reset-mfa" }), "Two-factor reset.")}>Reset 2FA</Button>
                  )}
                  {u.isActive ? (
                    <Button size="sm" variant="danger" onClick={() => window.confirm(`Deactivate ${u.fullName}? They are signed out everywhere.`) && run(() => act.mutateAsync({ userId: u.id, action: "deactivate" }), "Deactivated.")}>Deactivate</Button>
                  ) : (
                    <Button size="sm" variant="outline" onClick={() => run(() => act.mutateAsync({ userId: u.id, action: "activate" }), "Reactivated.")}>Reactivate</Button>
                  )}
                </div>
              ),
            },
          ]}
        />
      </Card>

      <Modal
        isOpen={creating}
        onClose={() => setCreating(false)}
        title="Add staff member"
        footer={
          <>
            <Button variant="outline" size="sm" onClick={() => setCreating(false)}>Cancel</Button>
            <Button variant="primary" size="sm" disabled={!canCreate} isLoading={create.isPending}
              onClick={() => run(async () => {
                await create.mutateAsync({ email: email.trim(), firstName: first.trim(), lastName: last.trim(), roles, departmentId: needsDept ? deptId : undefined });
                setCreating(false); setEmail(""); setFirst(""); setLast(""); setNewRoles([]); setDeptId("");
              }, "Account created. A set-password link was emailed.")}>Create</Button>
          </>
        }
      >
        <div className="space-y-3">
          <Input label="Email" type="email" value={email} onChange={(e) => setEmail(e.target.value)} />
          <div className="grid grid-cols-2 gap-2">
            <Input label="First name" value={first} onChange={(e) => setFirst(e.target.value)} />
            <Input label="Last name" value={last} onChange={(e) => setLast(e.target.value)} />
          </div>
          <div><p className="text-xs font-semibold text-slate-600 mb-1.5">Roles</p><RolePicker value={roles} onChange={setNewRoles} /></div>
          {needsDept && (
            <Select label="Department" value={deptId} onChange={(e) => setDeptId(e.target.value)}>
              <option value="">Select…</option>
              {(departments.data ?? []).map((d) => (<option key={d.id} value={d.id}>{d.name}</option>))}
            </Select>
          )}
        </div>
      </Modal>

      <Modal
        isOpen={editing !== null}
        onClose={() => setEditing(null)}
        title={`Roles — ${editing?.fullName ?? ""}`}
        footer={
          <>
            <Button variant="outline" size="sm" onClick={() => setEditing(null)}>Cancel</Button>
            <Button variant="primary" size="sm" disabled={editRoles.length === 0} isLoading={setRoles.isPending}
              onClick={() => run(async () => { await setRoles.mutateAsync({ userId: editing!.id, roles: editRoles }); setEditing(null); }, "Roles updated. Their sessions were ended.")}>Save</Button>
          </>
        }
      >
        <RolePicker value={editRoles} onChange={setEditRoles} />
        <p className="text-xs text-slate-500 mt-3">Adding a teaching role to an existing account does not create a faculty profile.</p>
      </Modal>
    </div>
  );
};
