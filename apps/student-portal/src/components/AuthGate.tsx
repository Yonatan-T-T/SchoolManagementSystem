import React, { useState } from "react";
import { useAuth, type RoleName } from "@sms/auth";
import { useLoginMutation, useFirstSignInMutation, useForgotPasswordMutation, useResetPasswordMutation, getApiErrorMessage } from "@sms/api-client";
import { ApplyPage } from "./ApplyPage";
import { LoginForm, FirstSignInForm, type LoginFormValues, Button, Input } from "@sms/ui";

interface AuthGateProps {
  title: string;
  subtitle?: string;
  /** Roles allowed to use this portal; anyone else signs in but is told they have no access. */
  allowedRoles: RoleName[];
  children: React.ReactNode;
}

/** Renders the portal only for a signed-in user with an allowed role; otherwise the real sign-in form. */
export const AuthGate: React.FC<AuthGateProps> = ({ title, subtitle, allowedRoles, children }) => {
  const { user, isLoading, login, logout } = useAuth();
  const loginMutation = useLoginMutation();
  const [error, setError] = useState<string | null>(null);
  const [requiresMfa, setRequiresMfa] = useState(false);
  const forgot = useForgotPasswordMutation();
  const reset = useResetPasswordMutation();
  const [resetToken] = useState(() => new URLSearchParams(window.location.search).get("reset"));
  const [mode, setMode] = useState<"login" | "forgot" | "reset" | "apply">(resetToken ? "reset" : "login");
  const [email, setEmail] = useState("");
  const [newPassword, setNewPassword] = useState("");
  const [notice, setNotice] = useState<string | null>(null);
  // Signed in with the one-time password from a school sign-in slip: the person chooses their own password next.
  const [firstSignIn, setFirstSignIn] = useState<{ login: string; oneTimePassword: string } | null>(null);
  const firstSignInMutation = useFirstSignInMutation();
  const [loginNotice, setLoginNotice] = useState<string | null>(null);
  const [initialLogin, setInitialLogin] = useState<string | undefined>(undefined);

  const backToLogin = () => {
    // Drop the one-time token from the address bar once it has been used or abandoned.
    window.history.replaceState({}, "", window.location.pathname);
    setMode("login");
    setError(null);
  };

  const handleSubmit = async (values: LoginFormValues) => {
    setError(null);
    try {
      const res = await loginMutation.mutateAsync(values);
      if (res.requiresPasswordChange) {
        setFirstSignIn({ login: values.email, oneTimePassword: values.password });
        return;
      }
      if (res.requiresMfa) {
        setRequiresMfa(true);
        return;
      }
      login(
        {
          userId: res.user.id,
          email: res.user.email ?? undefined,
          firstName: res.user.firstName,
          lastName: res.user.lastName,
          fullName: res.user.fullName || `${res.user.firstName} ${res.user.lastName}`,
          roles: res.user.roles as RoleName[],
          studentId: res.user.studentId ?? undefined,
          mfaEnrollmentRequired: res.user.mfaEnrollmentRequired,
          studentIdNumber: res.user.studentIdNumber ?? undefined,
          hasActiveFinancialHold: res.user.hasActiveFinancialHold,
          hasActiveAcademicHold: res.user.hasActiveAcademicHold,
        },
        res.accessToken
      );
      setRequiresMfa(false);
    } catch (err) {
      setError(getApiErrorMessage(err, "Sign-in failed."));
    }
  };

  if (isLoading) {
    return (
      <div className="min-h-screen flex items-center justify-center text-sm text-slate-500" role="status">
        Loading…
      </div>
    );
  }

  if (!user && mode === "apply") return <ApplyPage onBack={() => setMode("login")} />;

  if (!user && mode !== "login") {
    return (
      <div className="min-h-screen flex items-center justify-center px-4">
        <form
          className="w-full max-w-sm space-y-4 rounded-xl border border-slate-200 dark:border-slate-800 bg-white dark:bg-slate-900 p-6 shadow-sm"
          onSubmit={async (e) => {
            e.preventDefault();
            setError(null);
            try {
              if (mode === "forgot") {
                const r = await forgot.mutateAsync(email.trim());
                setNotice(r.message);
              } else {
                const r = await reset.mutateAsync({ token: resetToken!, newPassword });
                setNotice(r.message);
                setNewPassword("");
                backToLogin();
              }
            } catch (err) {
              setError(getApiErrorMessage(err));
            }
          }}
        >
          <h1 className="text-lg font-bold">{mode === "forgot" ? "Reset your password" : "Choose a new password"}</h1>
          {notice && <p className="text-sm text-emerald-700 dark:text-emerald-400">{notice}</p>}
          {error && <p className="text-sm text-rose-600" role="alert">{error}</p>}
          {mode === "forgot" ? (
            <>
              <Input label="Email" type="email" autoComplete="email" value={email} onChange={(e) => setEmail(e.target.value)} required />
              <p className="text-xs text-slate-500 dark:text-slate-400">
                No email? Pupils and parents who sign in with a student ID or phone number: ask the school office for a new sign-in slip.
              </p>
            </>
          ) : (
            <Input label="New password (min. 12 characters)" type="password" autoComplete="new-password" minLength={12} value={newPassword} onChange={(e) => setNewPassword(e.target.value)} required />
          )}
          <div className="flex gap-2">
            <Button type="button" variant="outline" size="sm" onClick={() => { setNotice(null); backToLogin(); }}>Back</Button>
            <Button type="submit" variant="primary" size="sm" className="flex-1" disabled={forgot.isPending || reset.isPending}>
              {mode === "forgot" ? "Email me a link" : "Update password"}
            </Button>
          </div>
        </form>
      </div>
    );
  }

  if (!user && firstSignIn) {
    return (
      <FirstSignInForm
        error={error}
        busy={firstSignInMutation.isPending}
        onCancel={() => { setFirstSignIn(null); setError(null); }}
        onSubmit={async (newPassword) => {
          setError(null);
          try {
            const r = await firstSignInMutation.mutateAsync({ ...firstSignIn, newPassword });
            setInitialLogin(firstSignIn.login);
            setLoginNotice(r.message);
            setFirstSignIn(null);
          } catch (err) {
            setError(getApiErrorMessage(err, "Your password could not be saved."));
          }
        }}
      />
    );
  }

  if (!user) {
    return (
      <div>
      <LoginForm
        onForgotPassword={() => { setNotice(null); setError(null); setMode("forgot"); }}
        title={title}
        subtitle={subtitle}
        onSubmit={handleSubmit}
        error={error}
        notice={loginNotice}
        initialLogin={initialLogin}
        key={initialLogin ?? ""}
        requiresMfa={requiresMfa}
        busy={loginMutation.isPending}
        onCancelMfa={() => {
          setRequiresMfa(false);
          setError(null);
        }}
      />
      <p className="fixed bottom-6 inset-x-0 lg:left-[45.45%] text-center text-sm text-slate-600 dark:text-slate-300">
        New here?{" "}
        <button type="button" className="text-primary-600 hover:underline" onClick={() => setMode("apply")}>
          Apply for admission
        </button>
      </p>
      </div>
    );
  }

  if (!user.roles.some((r) => allowedRoles.includes(r))) {
    return (
      <div className="min-h-screen flex flex-col items-center justify-center gap-3 px-4 text-center">
        <p className="text-slate-700 dark:text-slate-200">Your account does not have access to this portal.</p>
        <Button variant="outline" size="sm" onClick={() => void logout()}>
          Sign out
        </Button>
      </div>
    );
  }

  return <>{children}</>;
};
