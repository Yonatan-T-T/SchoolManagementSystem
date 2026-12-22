import React, {
  createContext,
  useContext,
  useState,
  useMemo,
  useEffect,
  useCallback,
  ReactNode,
} from "react";

// ==========================================
// 1. IN-MEMORY ACCESS TOKEN STORE (NO LOCALSTORAGE)
// ==========================================
let inMemoryAccessToken: string | null = null;
const tokenListeners = new Set<(token: string | null) => void>();

export const getAccessToken = (): string | null => {
  if (inMemoryAccessToken) return inMemoryAccessToken;
  if (typeof window !== "undefined") {
    const winToken = (window as unknown as { __SMS_ACCESS_TOKEN__?: string | null }).__SMS_ACCESS_TOKEN__;
    if (winToken) return winToken;
  }
  return null;
};

export const setAccessToken = (token: string | null): void => {
  inMemoryAccessToken = token;
  if (typeof window !== "undefined") {
    (window as unknown as { __SMS_ACCESS_TOKEN__?: string | null }).__SMS_ACCESS_TOKEN__ = token;
  }
  tokenListeners.forEach((listener) => listener(token));
};

export const clearAccessToken = (): void => {
  setAccessToken(null);
};

export const subscribeAccessToken = (listener: (token: string | null) => void): (() => void) => {
  tokenListeners.add(listener);
  return () => {
    tokenListeners.delete(listener);
  };
};

// ==========================================
// SINGLE-FLIGHT TOKEN REFRESH
// ==========================================
// The refresh token rotates on every use, and the API treats a token presented twice as stolen. So at most one
// refresh may be in flight per browser: callers in this tab share one promise (keyed on window, so @sms/api-client
// shares it too), and a Web Lock queues other tabs behind it until the new cookie is in place.
export type RefreshPayload = { accessToken?: string; expiresInMinutes?: number; user?: unknown };

export class RefreshFailedError extends Error {
  constructor(public readonly status: number) {
    super(`Session refresh failed (${status}).`);
  }
}

export const refreshAccessTokenOnce = (url: string): Promise<RefreshPayload> => {
  const w = window as unknown as { __SMS_REFRESH__?: Promise<RefreshPayload> };
  if (w.__SMS_REFRESH__) return w.__SMS_REFRESH__;

  const run = async (): Promise<RefreshPayload> => {
    const res = await fetch(url, {
      method: "POST",
      credentials: "include",
      headers: { "Content-Type": "application/json" },
      signal: AbortSignal.timeout(10000),
    });
    if (!res.ok) throw new RefreshFailedError(res.status);
    return (await res.json()) as RefreshPayload;
  };

  // `await` flattens the lock's result (the DOM typings declare it as a nested promise).
  const exclusive = async (): Promise<RefreshPayload> =>
    typeof navigator !== "undefined" && navigator.locks ? await navigator.locks.request("sms-refresh-token", run) : run();
  const promise = exclusive().finally(() => {
    w.__SMS_REFRESH__ = undefined;
  });
  w.__SMS_REFRESH__ = promise;
  return promise;
};

// ==========================================
// 2. ROLES, SESSIONS & GRANULAR PERMISSIONS
// ==========================================
export type RoleName =
  | "Student"
  | "Teacher"
  | "Registrar"
  | "Secretary"
  | "Cashier"
  | "FinanceOfficer"
  | "DepartmentHead"
  | "Dean"
  | "AcademicVP"
  | "FinanceDirector"
  | "Guardian"
  | "SuperAdmin";

export interface UserSession {
  userId: string;
  /** Absent for pupils and guardians who sign in with a student ID or phone number. */
  email?: string;
  firstName: string;
  lastName: string;
  fullName: string;
  roles: RoleName[];
  /** Student.Id of the linked student record (students only). */
  studentId?: string;
  studentIdNumber?: string;
  hasActiveFinancialHold?: boolean;
  hasActiveAcademicHold?: boolean;
  /** Role requires MFA but no authenticator is enrolled yet: privileged endpoints return 403 until it is. */
  mfaEnrollmentRequired?: boolean;
  departmentName?: string;
  programName?: string;
}

export type Permission =
  // Academic & Registration Permissions
  | "academics:register_courses"
  | "academics:drop_courses"
  | "academics:view_transcript"
  | "academics:manage_catalog"
  | "academics:admit_student"
  | "academics:configure_calendar"
  | "admin:configure_calendar"
  // Grading & Assessment
  | "grades:submit"
  | "grades:approve_change"
  | "grades:lock"
  // Finance & Cashiering
  | "finance:record_payment"
  | "finance:verify_transfer"
  | "finance:approve_waiver"
  | "finance:reverse_payment"
  | "finance:configure_tariff"
  | "finance:view_aging"
  // Staff & Administrative
  | "leave:apply"
  | "leave:approve_chair"
  | "leave:approve_dean"
  | "admin:manage_users";

const ROLE_PERMISSIONS: Record<RoleName, Permission[]> = {
  Student: [
    "academics:register_courses",
    "academics:drop_courses",
    "academics:view_transcript",
  ],
  Teacher: ["grades:submit", "leave:apply"],
  Registrar: [
    "grades:approve_change",
    "grades:lock",
    "admin:configure_calendar",
    "academics:view_transcript",
    "academics:manage_catalog",
    "academics:admit_student",
  ],
  Secretary: [
    "academics:view_transcript",
    "academics:admit_student",
  ],
  Cashier: [
    "finance:record_payment",
    "finance:verify_transfer",
  ],
  FinanceOfficer: [
    "finance:verify_transfer",
    "finance:view_aging",
  ],
  DepartmentHead: [
    "leave:approve_chair",
    "grades:approve_change",
  ],
  Dean: [
    "leave:approve_dean",
    "grades:approve_change",
    "finance:approve_waiver",
  ],
  AcademicVP: [
    "leave:approve_dean",
    "grades:approve_change",
  ],
  Guardian: [],
  FinanceDirector: [
    "finance:approve_waiver",
    "finance:reverse_payment",
    "finance:configure_tariff",
    "finance:view_aging",
  ],
  SuperAdmin: [
    "academics:register_courses",
    "academics:drop_courses",
    "academics:view_transcript",
    "academics:manage_catalog",
    "academics:admit_student",
    "academics:configure_calendar",
    "grades:submit",
    "grades:approve_change",
    "grades:lock",
    "finance:record_payment",
    "finance:verify_transfer",
    "finance:approve_waiver",
    "finance:reverse_payment",
    "finance:configure_tariff",
    "finance:view_aging",
    "leave:apply",
    "leave:approve_chair",
    "leave:approve_dean",
    "admin:manage_users",
  ],
};

// ==========================================
// 3. AUTH CONTEXT & PROVIDER
// ==========================================
export interface AuthContextType {
  user: UserSession | null;
  accessToken: string | null;
  isAuthenticated: boolean;
  isLoading: boolean;
  login: (user: UserSession, token: string) => void;
  logout: () => Promise<void>;
  hasRole: (role: RoleName | RoleName[]) => boolean;
  hasPermission: (permission: Permission) => boolean;
  refreshSession: () => Promise<boolean>;
}

const AuthContext = createContext<AuthContextType | undefined>(undefined);

export interface AuthProviderProps {
  children: ReactNode;
  refreshEndpoint?: string;
  logoutEndpoint?: string;
}

export const AuthProvider: React.FC<AuthProviderProps> = ({
  children,
  refreshEndpoint = "/api/auth/refresh-token",
  logoutEndpoint = "/api/auth/logout",
}) => {
  const [user, setUser] = useState<UserSession | null>(null);
  const [accessToken, setLocalAccessToken] = useState<string | null>(() => getAccessToken());
  const [isLoading, setIsLoading] = useState<boolean>(true);

  // Sync state when in-memory token updates
  useEffect(() => {
    const unsubscribe = subscribeAccessToken((token) => {
      setLocalAccessToken(token);
    });
    return unsubscribe;
  }, []);

  const login = useCallback((session: UserSession, token: string) => {
    setUser(session);
    setAccessToken(token);
  }, []);

  const logout = useCallback(async () => {
    try {
      await fetch(logoutEndpoint, {
        method: "POST",
        credentials: "include",
      });
    } catch {
      // Ignored during network errors on logout
    } finally {
      setUser(null);
      clearAccessToken();
    }
  }, [logoutEndpoint]);

  const refreshSession = useCallback(async (): Promise<boolean> => {
    try {
      const data = (await refreshAccessTokenOnce(refreshEndpoint)) as {
        accessToken?: string;
        user?: {
          id: string; email?: string | null; firstName: string; lastName: string; fullName?: string; roles: string[];
          studentId?: string; mfaEnrollmentRequired?: boolean; studentIdNumber?: string;
          hasActiveFinancialHold?: boolean; hasActiveAcademicHold?: boolean;
        };
      };
      if (data && data.accessToken && data.user) {
        setAccessToken(data.accessToken);
        setUser({
          userId: data.user.id,
          email: data.user.email ?? undefined,
          firstName: data.user.firstName,
          lastName: data.user.lastName,
          fullName: data.user.fullName || `${data.user.firstName} ${data.user.lastName}`,
          roles: data.user.roles as RoleName[],
          studentId: data.user.studentId,
          mfaEnrollmentRequired: data.user.mfaEnrollmentRequired,
          studentIdNumber: data.user.studentIdNumber,
          hasActiveFinancialHold: data.user.hasActiveFinancialHold,
          hasActiveAcademicHold: data.user.hasActiveAcademicHold,
        });
        return true;
      }
      return false;
    } catch (err) {
      // Only a rejected session signs the user out; a network blip or timeout leaves them signed in.
      if (err instanceof RefreshFailedError && (err.status === 401 || err.status === 403)) {
        clearAccessToken();
        setUser(null);
      }
      return false;
    }
  }, [refreshEndpoint]);

  // Initial silent refresh on app startup
  useEffect(() => {
    let isMounted = true;

    refreshSession().finally(() => {
      if (isMounted) {
        setIsLoading(false);
      }
    });

    const handleUnauthorized = () => {
      setUser(null);
      clearAccessToken();
    };

    window.addEventListener("sms:auth-unauthorized", handleUnauthorized);

    return () => {
      isMounted = false;
      window.removeEventListener("sms:auth-unauthorized", handleUnauthorized);
    };
  }, [refreshSession]);

  const hasRole = useCallback(
    (roles: RoleName | RoleName[]) => {
      if (!user) return false;
      const requiredRoles = Array.isArray(roles) ? roles : [roles];
      return user.roles.some((r) => requiredRoles.includes(r));
    },
    [user]
  );

  const hasPermission = useCallback(
    (permission: Permission) => {
      if (!user) return false;

      // ABAC: Student permission override if active holds exist
      if (
        (permission === "academics:register_courses" || permission === "academics:drop_courses") &&
        (user.hasActiveFinancialHold || user.hasActiveAcademicHold)
      ) {
        return false;
      }

      if (permission === "academics:view_transcript" && user.hasActiveFinancialHold) {
        return false;
      }

      return user.roles.some((role) => ROLE_PERMISSIONS[role]?.includes(permission));
    },
    [user]
  );

  const value = useMemo(
    () => ({
      user,
      accessToken,
      isAuthenticated: !!user && !!accessToken,
      isLoading,
      login,
      logout,
      hasRole,
      hasPermission,
      refreshSession,
    }),
    [user, accessToken, isLoading, login, logout, hasRole, hasPermission, refreshSession]
  );

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
};

// ==========================================
// 4. AUTH HOOKS
// ==========================================
export const useAuth = (): AuthContextType => {
  const context = useContext(AuthContext);
  if (!context) {
    throw new Error("useAuth must be used within an AuthProvider");
  }
  return context;
};

export const usePermission = (permission: Permission): boolean => {
  const { hasPermission } = useAuth();
  return hasPermission(permission);
};

// ==========================================
// 5. ROUTE GUARDS & ACCESS GATES
// ==========================================
export interface ProtectedRouteProps {
  children: ReactNode;
  allowedRoles?: RoleName[];
  requiredPermission?: Permission;
  fallback?: ReactNode;
  loadingFallback?: ReactNode;
}

export const ProtectedRoute: React.FC<ProtectedRouteProps> = ({
  children,
  allowedRoles,
  requiredPermission,
  fallback = null,
  loadingFallback = (
    <div className="flex h-screen w-full items-center justify-center bg-slate-50">
      <div className="text-center space-y-3">
        <div className="inline-block h-8 w-8 animate-spin rounded-full border-4 border-indigo-600 border-t-transparent" />
        <p className="text-xs font-semibold uppercase tracking-wider text-slate-500">
          Verifying security session...
        </p>
      </div>
    </div>
  ),
}) => {
  const { isAuthenticated, isLoading, hasRole, hasPermission } = useAuth();

  if (isLoading) {
    return <>{loadingFallback}</>;
  }

  if (!isAuthenticated) {
    return fallback ? (
      <>{fallback}</>
    ) : (
      <div className="flex h-screen items-center justify-center bg-slate-50 p-6">
        <div className="max-w-md w-full rounded-xl border border-slate-200 bg-white p-6 shadow-sm text-center">
          <h3 className="text-base font-semibold text-slate-900">Authentication Required</h3>
          <p className="mt-1 text-xs text-slate-600">Please sign in to access this university resource.</p>
        </div>
      </div>
    );
  }

  if (allowedRoles && allowedRoles.length > 0 && !hasRole(allowedRoles)) {
    return fallback ? (
      <>{fallback}</>
    ) : (
      <div className="flex h-screen items-center justify-center bg-slate-50 p-6">
        <div className="max-w-md w-full rounded-xl border border-rose-200 bg-rose-50 p-6 shadow-sm text-center">
          <h3 className="text-base font-semibold text-rose-900">Access Denied</h3>
          <p className="mt-1 text-xs text-rose-700">
            You do not have the required role privileges to view this portal.
          </p>
        </div>
      </div>
    );
  }

  if (requiredPermission && !hasPermission(requiredPermission)) {
    return fallback ? (
      <>{fallback}</>
    ) : (
      <div className="flex h-screen items-center justify-center bg-slate-50 p-6">
        <div className="max-w-md w-full rounded-xl border border-amber-200 bg-amber-50 p-6 shadow-sm text-center">
          <h3 className="text-base font-semibold text-amber-900">Permission Restricted</h3>
          <p className="mt-1 text-xs text-amber-700">
            Your current account policy or academic/financial hold status denies access to this action.
          </p>
        </div>
      </div>
    );
  }

  return <>{children}</>;
};

export const PermissionGate: React.FC<{
  permission: Permission;
  fallback?: ReactNode;
  children: ReactNode;
}> = ({ permission, fallback = null, children }) => {
  const { hasPermission } = useAuth();
  return hasPermission(permission) ? <>{children}</> : <>{fallback}</>;
};

export const RoleGuard: React.FC<{
  roles: RoleName | RoleName[];
  fallback?: ReactNode;
  children: ReactNode;
}> = ({ roles, fallback = null, children }) => {
  const { hasRole } = useAuth();
  return hasRole(roles) ? <>{children}</> : <>{fallback}</>;
};
