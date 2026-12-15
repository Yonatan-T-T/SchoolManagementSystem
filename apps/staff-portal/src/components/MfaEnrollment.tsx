import React, { useEffect, useRef, useState } from "react";
import { Button, Card, Input, useToast } from "@sms/ui";
import { useAuth } from "@sms/auth";
import { useStartMfaEnrollmentMutation, useConfirmMfaEnrollmentMutation, getApiErrorMessage, type MfaSetupDto } from "@sms/api-client";

/** Blocks the portal until a privileged user enrols an authenticator app (the API refuses their other calls until then). */
export const MfaEnrollment: React.FC = () => {
  const { refreshSession, logout } = useAuth();
  const { toast } = useToast();
  const start = useStartMfaEnrollmentMutation();
  const confirm = useConfirmMfaEnrollmentMutation();
  const [setup, setSetup] = useState<MfaSetupDto | null>(null);
  const [code, setCode] = useState("");

  const started = useRef(false);
  useEffect(() => {
    if (started.current) return; // StrictMode runs effects twice in dev; one secret per visit
    started.current = true;
    start.mutateAsync().then(setSetup).catch((e) => toast.error(getApiErrorMessage(e)));
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  const submit = async () => {
    if (!setup) return;
    try {
      await confirm.mutateAsync({ secret: setup.secret, code: code.trim() });
      toast.success("Two-factor authentication is on.");
      await refreshSession();
    } catch (e) {
      toast.error(getApiErrorMessage(e, "That code was not accepted."));
    }
  };

  return (
    <div className="min-h-screen flex items-center justify-center px-4">
      <div className="w-full max-w-lg">
        <Card title="Set up two-factor authentication" subtitle="Your role requires an authenticator app before you can use this portal.">
          <div className="space-y-4 text-sm text-slate-700 dark:text-slate-300">
            <ol className="list-decimal pl-5 space-y-1">
              <li>Open an authenticator app (Microsoft Authenticator, Google Authenticator, 1Password…).</li>
              <li>Add an account using the key below (or paste the setup link into an app that accepts it).</li>
              <li>Enter the 6-digit code it shows.</li>
            </ol>
            {setup ? (
              <div className="rounded-lg bg-slate-50 dark:bg-slate-800 p-3 space-y-2">
                <p className="text-xs text-slate-500">Manual entry key</p>
                <p className="font-mono text-base break-all select-all">{setup.manualEntryKey}</p>
                <p className="text-xs text-slate-500">Setup link</p>
                <p className="font-mono text-xs break-all select-all">{setup.qrCodeUri}</p>
              </div>
            ) : (
              <p className="text-slate-500">Generating your key…</p>
            )}
            <Input label="6-digit code" inputMode="numeric" maxLength={6} value={code} onChange={(e) => setCode(e.target.value)} />
            <div className="flex justify-between">
              <Button variant="outline" size="sm" onClick={() => void logout()}>Sign out</Button>
              <Button variant="primary" isLoading={confirm.isPending} disabled={!setup || code.trim().length !== 6} onClick={submit}>
                Turn on two-factor
              </Button>
            </div>
          </div>
        </Card>
      </div>
    </div>
  );
};
