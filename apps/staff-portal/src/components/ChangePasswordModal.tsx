import React, { useState } from "react";
import { Button, Input, Modal, useToast } from "@sms/ui";
import { useAuth } from "@sms/auth";
import { useChangePasswordMutation, getApiErrorMessage } from "@sms/api-client";

/** Changing the password signs every other device out; this one is signed out too so the new password is used at once. */
export const ChangePasswordModal: React.FC<{ isOpen: boolean; onClose: () => void }> = ({ isOpen, onClose }) => {
  const { toast } = useToast();
  const { logout } = useAuth();
  const change = useChangePasswordMutation();
  const [current, setCurrent] = useState("");
  const [next, setNext] = useState("");
  const [confirm, setConfirm] = useState("");
  const mismatch = confirm.length > 0 && confirm !== next;

  const submit = async () => {
    try {
      await change.mutateAsync({ currentPassword: current, newPassword: next });
      toast.success("Password changed. Please sign in again.");
      onClose();
      await logout();
    } catch (e) {
      toast.error(getApiErrorMessage(e));
    }
  };

  return (
    <Modal
      isOpen={isOpen}
      onClose={onClose}
      title="Change password"
      footer={
        <>
          <Button variant="outline" size="sm" onClick={onClose}>Cancel</Button>
          <Button variant="primary" size="sm" isLoading={change.isPending} disabled={!current || next.length < 12 || next !== confirm} onClick={submit}>Change password</Button>
        </>
      }
    >
      <div className="space-y-3">
        <Input label="Current password" type="password" autoComplete="current-password" value={current} onChange={(e) => setCurrent(e.target.value)} />
        <Input label="New password (min. 12 characters)" type="password" autoComplete="new-password" value={next} onChange={(e) => setNext(e.target.value)} />
        <Input label="Confirm new password" type="password" autoComplete="new-password" error={mismatch ? "Passwords do not match." : undefined} value={confirm} onChange={(e) => setConfirm(e.target.value)} />
      </div>
    </Modal>
  );
};
