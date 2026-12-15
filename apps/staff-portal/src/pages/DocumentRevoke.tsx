import React, { useState } from "react";
import { Card, Button, Input, useToast } from "@sms/ui";
import { useRevokeDocumentMutation, getApiErrorMessage } from "@sms/api-client";

/** Withdraws an issued transcript or letter: its code then verifies as revoked. */
export const DocumentRevoke: React.FC = () => {
  const { toast } = useToast();
  const revoke = useRevokeDocumentMutation();
  const [code, setCode] = useState("");
  const [reason, setReason] = useState("");

  return (
    <Card title="Revoke an issued document" subtitle="Use when a transcript or letter was issued in error or obtained improperly">
      <div className="grid sm:grid-cols-3 gap-3 items-end">
        <Input label="Verification code" placeholder="TR-…" value={code} onChange={(e) => setCode(e.target.value)} />
        <Input label="Reason" value={reason} onChange={(e) => setReason(e.target.value)} />
        <Button
          variant="danger"
          disabled={!code.trim() || !reason.trim() || revoke.isPending}
          onClick={async () => {
            try {
              await revoke.mutateAsync({ code: code.trim(), reason: reason.trim() });
              toast.success("Document revoked.");
              setCode("");
              setReason("");
            } catch (e) {
              toast.error(getApiErrorMessage(e));
            }
          }}
        >
          Revoke
        </Button>
      </div>
    </Card>
  );
};
