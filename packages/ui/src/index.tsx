import React, { createContext, useContext, useState, useMemo, useEffect, useCallback } from "react";
import { clsx, type ClassValue } from "clsx";
import { QRCodeSVG } from "qrcode.react";
import { twMerge } from "tailwind-merge";
import {
  AlertTriangle,
  Clock,
  X,
  ChevronDown,
  ChevronUp,
  ChevronsUpDown,
  Search,
  CheckCircle2,
  AlertCircle,
  Info,
  Printer,
  ShieldCheck,
  QrCode,
  ArrowLeft,
  ArrowRight,
  Sun,
  Moon,
  Bell,
  Inbox,
  Sparkles,
  GraduationCap,
  Menu,
  LogOut,
  KeyRound,
  HelpCircle,
  BookOpen,
  Lightbulb,
  ChevronRight,
} from "lucide-react";


/** The institution's single currency. Amounts are shown as "ETB 1,234.50". */
export const CURRENCY = "ETB";
export const formatMoney = (amount: number | null | undefined, currency: string = CURRENCY): string =>
  new Intl.NumberFormat("en-US", { style: "currency", currency, currencyDisplay: "code" }).format(amount ?? 0);

export function cn(...inputs: ClassValue[]) {
  return twMerge(clsx(inputs));
}

// ==========================================
// 1. THEME PROVIDER & HOOK (LIGHT / DARK)
// ==========================================
export type Theme = "light" | "dark" | "system";

interface ThemeContextType {
  theme: Theme;
  setTheme: (theme: Theme) => void;
  isDark: boolean;
  toggleTheme: () => void;
}

const ThemeContext = createContext<ThemeContextType | undefined>(undefined);

export const ThemeProvider: React.FC<{ children: React.ReactNode; defaultTheme?: Theme }> = ({
  children,
  defaultTheme = "light",
}) => {
  const [theme, setThemeState] = useState<Theme>(() => {
    if (typeof window !== "undefined") {
      const stored = localStorage.getItem("sms_theme") as Theme | null;
      if (stored && (stored === "light" || stored === "dark" || stored === "system")) {
        return stored;
      }
    }
    return defaultTheme;
  });

  const [resolvedDark, setResolvedDark] = useState<boolean>(() => {
    if (typeof window !== "undefined") {
      if (theme === "dark") return true;
      if (theme === "light") return false;
      return window.matchMedia("(prefers-color-scheme: dark)").matches;
    }
    return false;
  });

  useEffect(() => {
    const root = document.documentElement;
    const mediaQuery = window.matchMedia("(prefers-color-scheme: dark)");

    const updateClass = () => {
      const isDark =
        theme === "dark" || (theme === "system" && mediaQuery.matches);
      setResolvedDark(isDark);
      if (isDark) {
        root.classList.add("dark");
      } else {
        root.classList.remove("dark");
      }
    };

    updateClass();
    localStorage.setItem("sms_theme", theme);

    const listener = () => {
      if (theme === "system") {
        updateClass();
      }
    };
    mediaQuery.addEventListener("change", listener);
    return () => mediaQuery.removeEventListener("change", listener);
  }, [theme]);

  const setTheme = useCallback((newTheme: Theme) => {
    setThemeState(newTheme);
  }, []);

  const toggleTheme = useCallback(() => {
    setThemeState((prev) => (prev === "dark" ? "light" : "dark"));
  }, []);

  return (
    <ThemeContext.Provider value={{ theme, setTheme, isDark: resolvedDark, toggleTheme }}>
      {children}
    </ThemeContext.Provider>
  );
};

export const useTheme = () => {
  const ctx = useContext(ThemeContext);
  if (!ctx) {
    // Graceful fallback if not wrapped in ThemeProvider
    return {
      theme: "light" as Theme,
      setTheme: () => {},
      isDark: false,
      toggleTheme: () => {},
    };
  }
  return ctx;
};

export const ThemeToggle: React.FC<{ className?: string }> = ({ className }) => {
  const { isDark, toggleTheme } = useTheme();

  return (
    <button
      type="button"
      onClick={toggleTheme}
      className={cn(
        "relative inline-flex h-9 w-9 items-center justify-center rounded-lg border border-slate-200 bg-white text-slate-700 shadow-sm transition hover:bg-slate-100 hover:text-slate-900 focus:outline-none focus-visible:ring-2 focus-visible:ring-primary-500 dark:border-slate-800 dark:bg-slate-900 dark:text-slate-300 dark:hover:bg-slate-800 dark:hover:text-white cursor-pointer touch-manipulation min-h-[44px] min-w-[44px] sm:min-h-[36px] sm:min-w-[36px]",
        className
      )}
      aria-label="Toggle light and dark mode"
      title={isDark ? "Switch to light mode" : "Switch to dark mode"}
    >
      {isDark ? <Sun className="h-4 w-4 text-amber-400" /> : <Moon className="h-4 w-4 text-slate-600" />}
    </button>
  );
};

// ==========================================
// 2. BUTTON PRIMITIVE (TOUCH-FRIENDLY & ACCESSIBLE)
// ==========================================
export interface ButtonProps extends React.ButtonHTMLAttributes<HTMLButtonElement> {
  variant?: "primary" | "secondary" | "danger" | "outline" | "ghost" | "success";
  size?: "sm" | "md" | "lg";
  isLoading?: boolean;
}

export const Button: React.FC<ButtonProps> = ({
  children,
  variant = "primary",
  size = "md",
  isLoading = false,
  className,
  disabled,
  ...props
}) => {
  const base =
    "inline-flex items-center justify-center font-medium rounded-lg transition-all duration-150 focus:outline-none focus-visible:ring-2 focus-visible:ring-offset-2 dark:focus-visible:ring-offset-slate-900 disabled:cursor-not-allowed disabled:shadow-none cursor-pointer touch-manipulation select-none active:scale-[0.98]";

  const variants = {
    primary:
      "bg-primary-600 text-white hover:bg-primary-700 focus-visible:ring-primary-500 dark:bg-primary-500 dark:hover:bg-primary-400 shadow-sm hover:shadow-md disabled:bg-slate-200 disabled:text-slate-500 disabled:hover:bg-slate-200 dark:disabled:bg-slate-800 dark:disabled:text-slate-500 dark:disabled:hover:bg-slate-800",
    secondary:
      "bg-slate-800 text-white hover:bg-slate-900 focus:ring-slate-700 dark:bg-slate-700 dark:hover:bg-slate-600 disabled:bg-slate-200 disabled:text-slate-500 disabled:hover:bg-slate-200 dark:disabled:bg-slate-800 dark:disabled:text-slate-500 dark:disabled:hover:bg-slate-800",
    danger:
      "bg-rose-600 text-white hover:bg-rose-700 focus:ring-rose-500 dark:bg-rose-600 dark:hover:bg-rose-500 disabled:bg-slate-200 disabled:text-slate-500 disabled:hover:bg-slate-200 dark:disabled:bg-slate-800 dark:disabled:text-slate-500 dark:disabled:hover:bg-slate-800",
    success:
      "bg-emerald-600 text-white hover:bg-emerald-700 focus:ring-emerald-500 dark:bg-emerald-600 dark:hover:bg-emerald-500 disabled:bg-slate-200 disabled:text-slate-500 disabled:hover:bg-slate-200 dark:disabled:bg-slate-800 dark:disabled:text-slate-500 dark:disabled:hover:bg-slate-800",
    outline:
      "border border-slate-300 text-slate-700 hover:bg-slate-50 focus-visible:ring-primary-500 bg-white shadow-sm dark:border-slate-700 dark:text-slate-200 dark:bg-slate-900 dark:hover:bg-slate-800 disabled:text-slate-400 disabled:bg-slate-50 disabled:border-slate-200 disabled:hover:bg-slate-50 dark:disabled:bg-slate-900 dark:disabled:text-slate-600 dark:disabled:border-slate-800",
    ghost:
      "text-slate-600 hover:bg-slate-100 hover:text-slate-900 dark:text-slate-300 dark:hover:bg-slate-800 dark:hover:text-white disabled:text-slate-400 dark:disabled:text-slate-600 disabled:hover:bg-transparent",
  };

  const sizes = {
    sm: "px-3 py-1.5 text-xs min-h-[36px] sm:min-h-0",
    md: "px-4 py-2 text-sm min-h-[44px] sm:min-h-[38px]",
    lg: "px-6 py-3 text-base min-h-[48px]",
  };

  return (
    <button
      className={cn(base, variants[variant], sizes[size], className)}
      disabled={disabled || isLoading}
      {...props}
    >
      {isLoading && (
        <span className="mr-2 inline-block h-4 w-4 animate-spin rounded-full border-2 border-current border-t-transparent" />
      )}
      {children}
    </button>
  );
};

// ==========================================
// 3. BADGE PRIMITIVE (SEMANTIC STATUS PILLS)
// ==========================================
export type BadgeVariant =
  | "success"
  | "warning"
  | "danger"
  | "info"
  | "neutral"
  | "purple"
  | "amber";

export const Badge: React.FC<{
  children: React.ReactNode;
  variant?: BadgeVariant;
  className?: string;
}> = ({ children, variant = "neutral", className }) => {
  const variants: Record<BadgeVariant, string> = {
    success:
      "bg-emerald-50 text-emerald-700 border-emerald-200 dark:bg-emerald-950/50 dark:text-emerald-300 dark:border-emerald-800",
    warning:
      "bg-amber-50 text-amber-700 border-amber-200 dark:bg-amber-950/50 dark:text-amber-300 dark:border-amber-800",
    danger:
      "bg-rose-50 text-rose-700 border-rose-200 dark:bg-rose-950/50 dark:text-rose-300 dark:border-rose-800",
    info:
      "bg-sky-50 text-sky-700 border-sky-200 dark:bg-sky-950/50 dark:text-sky-300 dark:border-sky-800",
    neutral:
      "bg-slate-100 text-slate-700 border-slate-200 dark:bg-slate-800 dark:text-slate-300 dark:border-slate-700",
    purple:
      "bg-purple-50 text-purple-700 border-purple-200 dark:bg-purple-950/50 dark:text-purple-300 dark:border-purple-800",
    amber:
      "bg-orange-50 text-orange-700 border-orange-200 dark:bg-orange-950/50 dark:text-orange-300 dark:border-orange-800",
  };

  return (
    <span
      className={cn(
        "inline-flex items-center rounded-md border px-2 py-0.5 text-xs font-medium tabular-nums whitespace-nowrap",
        variants[variant],
        className
      )}
    >
      {children}
    </span>
  );
};

// ==========================================
// 4. CARD & STAT CARD PRIMITIVES
// ==========================================
export const Card: React.FC<{
  title?: React.ReactNode;
  subtitle?: React.ReactNode;
  action?: React.ReactNode;
  children: React.ReactNode;
  className?: string;
}> = ({ title, subtitle, action, children, className }) => {
  return (
    <div
      className={cn(
        "rounded-2xl border border-slate-200/80 bg-white shadow-card overflow-hidden dark:border-slate-800 dark:bg-slate-900 transition-colors",
        className
      )}
    >
      {(title || action) && (
        <div className="flex flex-wrap items-center justify-between gap-3 border-b border-slate-100 px-5 py-4 dark:border-slate-800/80">
          <div>
            {title && (
              <h3 className="text-[15px] font-semibold tracking-tight text-slate-900 dark:text-white">
                {title}
              </h3>
            )}
            {subtitle && (
              <p className="mt-0.5 text-xs text-slate-500 dark:text-slate-400">
                {subtitle}
              </p>
            )}
          </div>
          {action && <div className="flex items-center gap-2">{action}</div>}
        </div>
      )}
      <div className="p-5 sm:p-6">{children}</div>
    </div>
  );
};

export const StatCard: React.FC<{
  label: string;
  value: string | number;
  subtext?: string;
  icon?: React.ReactNode;
  trend?: "up" | "down" | "neutral";
  className?: string;
}> = ({ label, value, subtext, icon, className }) => {
  return (
    <div
      className={cn(
        "rounded-2xl border border-slate-200/80 bg-white p-5 shadow-card dark:border-slate-800 dark:bg-slate-900 transition-colors",
        className
      )}
    >
      <div className="flex items-center justify-between">
        <span className="text-[13px] font-medium text-slate-500 dark:text-slate-400">
          {label}
        </span>
        {icon && (
          <div className="p-2 rounded-xl bg-primary-50 dark:bg-primary-950 text-primary-600 dark:text-primary-300">
            {icon}
          </div>
        )}
      </div>
      <div className="mt-2 flex items-baseline gap-2">
        <span className="text-2xl sm:text-3xl font-semibold tracking-tight text-slate-900 dark:text-white tabular-nums">
          {value}
        </span>
      </div>
      {subtext && (
        <p className="mt-1 text-xs text-slate-500 dark:text-slate-400">
          {subtext}
        </p>
      )}
    </div>
  );
};

// ==========================================
// 5. ANIMATED SKELETON LOADERS
// ==========================================
export const Skeleton: React.FC<{ className?: string }> = ({ className }) => {
  return (
    <div
      className={cn(
        "animate-pulse rounded-md bg-slate-200 dark:bg-slate-800",
        className
      )}
    />
  );
};

export const CardSkeleton: React.FC<{ rows?: number; className?: string }> = ({
  rows = 3,
  className,
}) => {
  return (
    <div
      className={cn(
        "rounded-xl border border-slate-200 bg-white p-5 shadow-sm dark:border-slate-800 dark:bg-slate-900 space-y-4",
        className
      )}
    >
      <div className="flex items-center justify-between">
        <Skeleton className="h-5 w-32" />
        <Skeleton className="h-4 w-16" />
      </div>
      <div className="space-y-2.5">
        {Array.from({ length: rows }).map((_, i) => (
          <Skeleton key={i} className="h-4 w-full" />
        ))}
      </div>
    </div>
  );
};

export const TableSkeleton: React.FC<{ rows?: number; columns?: number }> = ({
  rows = 4,
  columns = 5,
}) => {
  return (
    <div className="overflow-hidden rounded-xl border border-slate-200 bg-white dark:border-slate-800 dark:bg-slate-900 p-4 space-y-3">
      <div className="flex justify-between items-center pb-2 border-b border-slate-100 dark:border-slate-800">
        <Skeleton className="h-8 w-48" />
        <Skeleton className="h-8 w-24" />
      </div>
      {Array.from({ length: rows }).map((_, r) => (
        <div key={r} className="grid gap-3" style={{ gridTemplateColumns: `repeat(${columns}, 1fr)` }}>
          {Array.from({ length: columns }).map((_, c) => (
            <Skeleton key={c} className="h-6 w-full" />
          ))}
        </div>
      ))}
    </div>
  );
};

// ==========================================
// 6. HELPFUL EMPTY STATES
// ==========================================
export interface EmptyStateProps {
  icon?: React.ReactNode;
  title: string;
  description: string;
  action?: {
    label: string;
    onClick: () => void;
    icon?: React.ReactNode;
  };
  secondaryAction?: {
    label: string;
    onClick: () => void;
  };
  className?: string;
}

export const EmptyState: React.FC<EmptyStateProps> = ({
  icon,
  title,
  description,
  action,
  secondaryAction,
  className,
}) => {
  return (
    <div
      className={cn(
        "rounded-xl border-2 border-dashed border-slate-200 dark:border-slate-800 p-8 text-center bg-slate-50/50 dark:bg-slate-900/40 my-4",
        className
      )}
    >
      <div className="mx-auto flex h-12 w-12 items-center justify-center rounded-xl bg-primary-50 text-primary-600 dark:bg-primary-950/60 dark:text-primary-400 mb-3">
        {icon ?? <Inbox className="h-6 w-6" />}
      </div>
      <h4 className="text-sm font-bold text-slate-900 dark:text-white">
        {title}
      </h4>
      <p className="mt-1 text-xs text-slate-500 dark:text-slate-400 max-w-sm mx-auto">
        {description}
      </p>
      {(action || secondaryAction) && (
        <div className="mt-4 flex flex-wrap justify-center items-center gap-2">
          {action && (
            <Button size="sm" variant="primary" onClick={action.onClick}>
              {action.icon && <span className="mr-1.5">{action.icon}</span>}
              {action.label}
            </Button>
          )}
          {secondaryAction && (
            <Button size="sm" variant="outline" onClick={secondaryAction.onClick}>
              {secondaryAction.label}
            </Button>
          )}
        </div>
      )}
    </div>
  );
};

// ==========================================
// 7. FINANCIAL HOLD BANNER & SERVER COUNTDOWN
// ==========================================
export const FinancialHoldBanner: React.FC<{
  outstandingAmount: number;
  reason?: string;
  onPayNow?: () => void;
}> = ({ outstandingAmount, reason, onPayNow }) => {
  return (
    <div className="rounded-xl border border-rose-300 bg-rose-50 p-4 shadow-sm dark:border-rose-900/60 dark:bg-rose-950/40">
      <div className="flex flex-col sm:flex-row items-start sm:items-center justify-between gap-3">
        <div className="flex items-start gap-3">
          <AlertTriangle className="h-5 w-5 text-rose-600 dark:text-rose-400 flex-shrink-0 mt-0.5" />
          <div className="flex-1">
            <h4 className="text-sm font-semibold text-rose-900 dark:text-rose-200">
              Active Financial Hold
            </h4>
            <p className="mt-0.5 text-xs text-rose-700 dark:text-rose-300">
              You have an overdue tuition balance of{" "}
              <span className="font-bold font-mono tabular-nums">
                {formatMoney(outstandingAmount)}
              </span>
              . Course registration, Add/Drop, exam hall ticket generation, and official transcripts are locked.
            </p>
            {reason && (
              <p className="mt-1 text-xs italic text-rose-600 dark:text-rose-400">
                Reason: {reason}
              </p>
            )}
          </div>
        </div>
        {onPayNow && (
          <Button variant="danger" size="sm" onClick={onPayNow} className="w-full sm:w-auto">
            Pay Now
          </Button>
        )}
      </div>
    </div>
  );
};

export const ServerCountdownTimer: React.FC<{
  serverDeadlineUtc: string;
  onTimeExpired: () => void;
}> = ({ serverDeadlineUtc, onTimeExpired }) => {
  const [secondsRemaining, setSecondsRemaining] = useState<number>(() => {
    const deadline = new Date(serverDeadlineUtc).getTime();
    return Math.max(0, Math.floor((deadline - Date.now()) / 1000));
  });

  useEffect(() => {
    const interval = setInterval(() => {
      const deadline = new Date(serverDeadlineUtc).getTime();
      const remaining = Math.max(0, Math.floor((deadline - Date.now()) / 1000));
      setSecondsRemaining(remaining);

      if (remaining <= 0) {
        clearInterval(interval);
        onTimeExpired();
      }
    }, 1000);

    return () => clearInterval(interval);
  }, [serverDeadlineUtc, onTimeExpired]);

  const hours = Math.floor(secondsRemaining / 3600);
  const minutes = Math.floor((secondsRemaining % 3600) / 60);
  const seconds = secondsRemaining % 60;
  const isCritical = secondsRemaining < 300; // < 5 mins

  return (
    <div
      className={cn(
        "inline-flex items-center gap-2 rounded-lg px-3 py-1.5 font-mono text-sm font-semibold border tabular-nums",
        isCritical
          ? "border-rose-400 bg-rose-50 text-rose-700 animate-pulse dark:border-rose-800 dark:bg-rose-950/60 dark:text-rose-300"
          : "border-slate-300 bg-slate-50 text-slate-800 dark:border-slate-700 dark:bg-slate-800 dark:text-slate-200"
      )}
    >
      <Clock className="h-4 w-4" />
      <span>
        {hours > 0 ? `${hours.toString().padStart(2, "0")}:` : ""}
        {minutes.toString().padStart(2, "0")}:{seconds.toString().padStart(2, "0")}
      </span>
    </div>
  );
};

// ==========================================
// 8. MODAL DIALOG (RESPONSIVE BOTTOM-SHEET ON MOBILE)
// ==========================================
export interface ModalProps {
  isOpen: boolean;
  onClose: () => void;
  title: string;
  children: React.ReactNode;
  footer?: React.ReactNode;
  size?: "sm" | "md" | "lg" | "xl" | "full";
}

export const Modal: React.FC<ModalProps> = ({
  isOpen,
  onClose,
  title,
  children,
  footer,
  size = "md",
}) => {
  useEffect(() => {
    const handleKeyDown = (e: KeyboardEvent) => {
      if (e.key === "Escape" && isOpen) {
        onClose();
      }
    };
    window.addEventListener("keydown", handleKeyDown);
    return () => window.removeEventListener("keydown", handleKeyDown);
  }, [isOpen, onClose]);

  if (!isOpen) return null;

  const sizeClasses = {
    sm: "sm:max-w-md",
    md: "sm:max-w-lg",
    lg: "sm:max-w-2xl",
    xl: "sm:max-w-4xl",
    full: "sm:max-w-6xl",
  };

  return (
    <div
      className="fixed inset-0 z-50 flex items-end sm:items-center justify-center p-0 sm:p-4 bg-ink-950/60 backdrop-blur-sm"
      role="dialog"
      aria-modal="true"
    >
      <div
        className={cn(
          "relative w-full rounded-t-2xl sm:rounded-2xl bg-white shadow-2xl border border-slate-200 overflow-hidden animate-in fade-in slide-in-from-bottom-6 sm:slide-in-from-bottom-0 sm:zoom-in-95 duration-200 max-h-[92vh] sm:max-h-[90vh] flex flex-col dark:border-slate-800 dark:bg-slate-900",
          sizeClasses[size]
        )}
      >
        <div className="flex items-center justify-between border-b border-slate-100 px-5 sm:px-6 py-4 flex-shrink-0 dark:border-slate-800">
          <h3 className="text-base font-semibold text-slate-900 dark:text-white">
            {title}
          </h3>
          <button
            onClick={onClose}
            className="rounded-lg p-2 text-slate-500 dark:text-slate-400 hover:bg-slate-100 hover:text-slate-600 dark:hover:bg-slate-800 dark:hover:text-slate-200 transition min-h-[44px] min-w-[44px] flex items-center justify-center cursor-pointer"
            aria-label="Close modal"
          >
            <X className="h-5 w-5" />
          </button>
        </div>
        <div className="p-5 sm:p-6 overflow-y-auto flex-1 text-slate-800 dark:text-slate-200">
          {children}
        </div>
        {footer && (
          <div className="flex flex-wrap justify-end gap-2.5 border-t border-slate-100 bg-slate-50 px-5 sm:px-6 py-3.5 flex-shrink-0 dark:border-slate-800 dark:bg-slate-900/70">
            {footer}
          </div>
        )}
      </div>
    </div>
  );
};

// ==========================================
// 9. FORM PRIMITIVES (16PX MOBILE INPUT, NO ZOOM)
// ==========================================
export const Input: React.FC<
  React.InputHTMLAttributes<HTMLInputElement> & {
    label?: string;
    error?: string;
    helperText?: string;
  }
> = ({ label, error, helperText, className, id, ...props }) => {
  const autoId = React.useId();
  const inputId = id || (label ? autoId : undefined);

  return (
    <div className="space-y-1.5">
      {label && (
        <label
          htmlFor={inputId}
          className="block text-[13px] font-medium text-slate-700 dark:text-slate-300"
        >
          {label}
        </label>
      )}
      <input
        id={inputId}
        className={cn(
          "w-full rounded-lg border border-slate-300 px-3.5 py-2.5 text-base sm:text-sm text-slate-900 dark:text-white placeholder-slate-400 focus:border-primary-500 focus:outline-none focus:ring-2 focus:ring-primary-500/25 disabled:bg-slate-50 dark:disabled:bg-slate-800 bg-white dark:bg-slate-900 dark:border-slate-700 min-h-[44px] sm:min-h-[38px] transition",
          error && "border-rose-500 focus:border-rose-500 focus:ring-rose-500 dark:border-rose-500",
          className
        )}
        {...props}
      />
      {error && <p className="text-xs text-rose-600 dark:text-rose-400 font-medium">{error}</p>}
      {!error && helperText && <p className="text-xs text-slate-500 dark:text-slate-400">{helperText}</p>}
    </div>
  );
};

export const Select: React.FC<
  React.SelectHTMLAttributes<HTMLSelectElement> & {
    label?: string;
    error?: string;
    helperText?: string;
  }
> = ({ label, error, helperText, className, children, id, ...props }) => {
  const autoId = React.useId();
  const selectId = id || (label ? autoId : undefined);

  return (
    <div className="space-y-1.5">
      {label && (
        <label
          htmlFor={selectId}
          className="block text-[13px] font-medium text-slate-700 dark:text-slate-300"
        >
          {label}
        </label>
      )}
      <select
        id={selectId}
        className={cn(
          "w-full rounded-lg border border-slate-300 px-3.5 py-2.5 text-base sm:text-sm text-slate-900 dark:text-white focus:border-primary-500 focus:outline-none focus:ring-2 focus:ring-primary-500/25 disabled:bg-slate-50 dark:disabled:bg-slate-800 bg-white dark:bg-slate-900 dark:border-slate-700 min-h-[44px] sm:min-h-[38px] transition",
          error && "border-rose-500 focus:border-rose-500 focus:ring-rose-500 dark:border-rose-500",
          className
        )}
        {...props}
      >
        {children}
      </select>
      {error && <p className="text-xs text-rose-600 dark:text-rose-400 font-medium">{error}</p>}
      {!error && helperText && <p className="text-xs text-slate-500 dark:text-slate-400">{helperText}</p>}
    </div>
  );
};

export const Textarea: React.FC<
  React.TextareaHTMLAttributes<HTMLTextAreaElement> & {
    label?: string;
    error?: string;
    helperText?: string;
  }
> = ({ label, error, helperText, className, id, ...props }) => {
  const autoId = React.useId();
  const textareaId = id || (label ? autoId : undefined);

  return (
    <div className="space-y-1.5">
      {label && (
        <label
          htmlFor={textareaId}
          className="block text-[13px] font-medium text-slate-700 dark:text-slate-300"
        >
          {label}
        </label>
      )}
      <textarea
        id={textareaId}
        className={cn(
          "w-full rounded-lg border border-slate-300 px-3.5 py-2.5 text-base sm:text-sm text-slate-900 dark:text-white placeholder-slate-400 focus:border-primary-500 focus:outline-none focus:ring-2 focus:ring-primary-500/25 disabled:bg-slate-50 dark:disabled:bg-slate-800 bg-white dark:bg-slate-900 dark:border-slate-700 min-h-[88px] transition",
          error && "border-rose-500 focus:border-rose-500 focus:ring-rose-500 dark:border-rose-500",
          className
        )}
        {...props}
      />
      {error && <p className="text-xs text-rose-600 dark:text-rose-400 font-medium">{error}</p>}
      {!error && helperText && <p className="text-xs text-slate-500 dark:text-slate-400">{helperText}</p>}
    </div>
  );
};

export const Checkbox: React.FC<
  React.InputHTMLAttributes<HTMLInputElement> & {
    label: string;
    description?: string;
  }
> = ({ label, description, className, id, ...props }) => {
  const autoId = React.useId();
  const checkboxId = id || autoId;

  return (
    <div className="flex items-start gap-3 py-1">
      <input
        id={checkboxId}
        type="checkbox"
        className={cn(
          "h-5 w-5 sm:h-4 sm:w-4 mt-0.5 rounded border-slate-300 text-primary-600 focus:ring-primary-500 dark:border-slate-700 dark:bg-slate-800 cursor-pointer min-h-[24px] min-w-[24px] sm:min-h-0 sm:min-w-0",
          className
        )}
        {...props}
      />
      <div>
        <label
          htmlFor={checkboxId}
          className="text-sm font-medium text-slate-900 dark:text-white cursor-pointer select-none"
        >
          {label}
        </label>
        {description && (
          <p className="text-xs text-slate-500 dark:text-slate-400 mt-0.5">
            {description}
          </p>
        )}
      </div>
    </div>
  );
};

// ==========================================
// 10. RESPONSIVE DATA VIEW (DESKTOP TABLE + MOBILE STACKED CARDS)
// ==========================================
export interface ColumnDef<T> {
  header: string;
  accessorKey?: keyof T;
  cell?: (row: T) => React.ReactNode;
  sortable?: boolean;
  className?: string;
}

export interface ResponsiveDataViewProps<T> {
  data: T[];
  columns: ColumnDef<T>[];
  pageSize?: number;
  searchPlaceholder?: string;
  searchFilter?: (row: T, term: string) => boolean;
  emptyMessage?: string;
  emptyAction?: { label: string; onClick: () => void };
  cardRenderer?: (row: T, index: number) => React.ReactNode;
  keyExtractor?: (row: T, index: number) => string;
  className?: string;
}

export function ResponsiveDataView<T extends Record<string, unknown>>({
  data,
  columns,
  pageSize = 10,
  searchPlaceholder = "Search records...",
  searchFilter,
  emptyMessage = "No matching records found.",
  emptyAction,
  cardRenderer,
  keyExtractor,
  className,
}: ResponsiveDataViewProps<T>) {
  const [searchTerm, setSearchTerm] = useState("");
  const [sortKey, setSortKey] = useState<keyof T | null>(null);
  const [sortDirection, setSortDirection] = useState<"asc" | "desc">("asc");
  const [currentPage, setCurrentPage] = useState(1);

  // Filter
  const filteredData = useMemo(() => {
    if (!searchTerm.trim()) return data;
    const term = searchTerm.toLowerCase();

    if (searchFilter) {
      return data.filter((row) => searchFilter(row, term));
    }

    return data.filter((row) =>
      Object.values(row).some((val) => {
        if (val === null || val === undefined) return false;
        return String(val).toLowerCase().includes(term);
      })
    );
  }, [data, searchTerm, searchFilter]);

  // Sort
  const sortedData = useMemo(() => {
    if (!sortKey) return filteredData;

    return [...filteredData].sort((a, b) => {
      const aVal = a[sortKey];
      const bVal = b[sortKey];

      if (aVal === bVal) return 0;
      if (aVal === null || aVal === undefined) return 1;
      if (bVal === null || bVal === undefined) return -1;

      if (typeof aVal === "number" && typeof bVal === "number") {
        return sortDirection === "asc" ? aVal - bVal : bVal - aVal;
      }

      const aStr = String(aVal).toLowerCase();
      const bStr = String(bVal).toLowerCase();
      return sortDirection === "asc" ? aStr.localeCompare(bStr) : bStr.localeCompare(aStr);
    });
  }, [filteredData, sortKey, sortDirection]);

  // Pagination
  const totalPages = Math.max(1, Math.ceil(sortedData.length / pageSize));
  const paginatedData = useMemo(() => {
    const start = (currentPage - 1) * pageSize;
    return sortedData.slice(start, start + pageSize);
  }, [sortedData, currentPage, pageSize]);

  const handleSort = (key?: keyof T) => {
    if (!key) return;
    if (sortKey === key) {
      setSortDirection((prev) => (prev === "asc" ? "desc" : "asc"));
    } else {
      setSortKey(key);
      setSortDirection("asc");
    }
  };

  return (
    <div className={cn("space-y-4", className)}>
      {/* Search Bar */}
      <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3">
        <div className="relative flex-1 max-w-md">
          <Search className="absolute left-3.5 top-3 h-4 w-4 text-slate-500 dark:text-slate-400" />
          <input
            type="text"
            value={searchTerm}
            onChange={(e) => {
              setSearchTerm(e.target.value);
              setCurrentPage(1);
            }}
            placeholder={searchPlaceholder}
            className="w-full rounded-lg border border-slate-300 dark:border-slate-700 bg-white dark:bg-slate-900 pl-10 pr-3.5 py-2.5 text-base sm:text-sm text-slate-900 dark:text-white placeholder-slate-400 focus:border-primary-500 focus:outline-none focus:ring-2 focus:ring-primary-500/25 min-h-[44px] sm:min-h-[38px]"
          />
          {searchTerm && (
            <button
              onClick={() => setSearchTerm("")}
              className="absolute right-3 top-3 text-slate-500 dark:text-slate-400 hover:text-slate-600 dark:hover:text-slate-200"
            >
              <X className="h-4 w-4" />
            </button>
          )}
        </div>
        <div className="text-xs text-slate-500 dark:text-slate-400 font-medium">
          Showing <span className="font-semibold text-slate-900 dark:text-white tabular-nums">{filteredData.length}</span> records
        </div>
      </div>

      {paginatedData.length === 0 ? (
        <EmptyState
          title="No records found"
          description={emptyMessage}
          action={emptyAction}
        />
      ) : (
        <>
          {/* DESKTOP TABLE VIEW (hidden on small screens < md) */}
          <div className="hidden md:block overflow-x-auto rounded-xl border border-slate-200 dark:border-slate-800 bg-white dark:bg-slate-900 shadow-sm">
            <table className="w-full text-left text-sm text-slate-600 dark:text-slate-300">
              <thead className="bg-slate-50 dark:bg-slate-800/80 text-xs font-semibold text-slate-700 dark:text-slate-300 border-b border-slate-200 dark:border-slate-800">
                <tr>
                  {columns.map((col, idx) => {
                    const isSorted = sortKey === col.accessorKey;
                    return (
                      <th
                        key={idx}
                        className={cn(
                          "px-5 py-3.5",
                          col.sortable && "cursor-pointer select-none hover:bg-slate-100 dark:hover:bg-slate-700/60",
                          col.className
                        )}
                        onClick={() => col.sortable && handleSort(col.accessorKey)}
                      >
                        <div className="flex items-center gap-1.5">
                          <span>{col.header}</span>
                          {col.sortable && (
                            <span className="text-slate-500 dark:text-slate-400">
                              {isSorted ? (
                                sortDirection === "asc" ? (
                                  <ChevronUp className="h-4 w-4 text-primary-600 dark:text-primary-400" />
                                ) : (
                                  <ChevronDown className="h-4 w-4 text-primary-600 dark:text-primary-400" />
                                )
                              ) : (
                                <ChevronsUpDown className="h-4 w-4 opacity-50" />
                              )}
                            </span>
                          )}
                        </div>
                      </th>
                    );
                  })}
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100 dark:divide-slate-800/70">
                {paginatedData.map((row, rowIdx) => {
                  const key = keyExtractor ? keyExtractor(row, rowIdx) : rowIdx;
                  return (
                    <tr
                      key={key}
                      className="hover:bg-slate-50/80 dark:hover:bg-slate-800/40 transition-colors"
                    >
                      {columns.map((col, colIdx) => (
                        <td key={colIdx} className={cn("px-5 py-3.5 whitespace-nowrap", col.className)}>
                          {col.cell
                            ? col.cell(row)
                            : col.accessorKey
                            ? String(row[col.accessorKey] ?? "-")
                            : null}
                        </td>
                      ))}
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>

          {/* MOBILE STACKED CARDS VIEW (visible only on small screens < md) */}
          <div className="md:hidden space-y-3">
            {paginatedData.map((row, rowIdx) => {
              const key = keyExtractor ? keyExtractor(row, rowIdx) : rowIdx;

              if (cardRenderer) {
                return <div key={key}>{cardRenderer(row, rowIdx)}</div>;
              }

              return (
                <div
                  key={key}
                  className="rounded-xl border border-slate-200 dark:border-slate-800 bg-white dark:bg-slate-900 p-4 shadow-sm space-y-2.5"
                >
                  {columns.map((col, colIdx) => {
                    const value = col.cell
                      ? col.cell(row)
                      : col.accessorKey
                      ? String(row[col.accessorKey] ?? "-")
                      : null;

                    return (
                      <div
                        key={colIdx}
                        className="flex items-center justify-between text-xs py-1 border-b border-slate-100 dark:border-slate-800/60 last:border-none"
                      >
                        <span className="font-semibold text-slate-500 dark:text-slate-400">
                          {col.header}
                        </span>
                        <div className="font-medium text-slate-900 dark:text-white text-right">
                          {value}
                        </div>
                      </div>
                    );
                  })}
                </div>
              );
            })}
          </div>
        </>
      )}

      {/* Pagination Controls */}
      {totalPages > 1 && (
        <div className="flex flex-col sm:flex-row items-center justify-between gap-3 pt-2 border-t border-slate-100 dark:border-slate-800">
          <div className="text-xs text-slate-500 dark:text-slate-400">
            Page <span className="font-semibold text-slate-900 dark:text-white tabular-nums">{currentPage}</span> of{" "}
            <span className="font-semibold text-slate-900 dark:text-white tabular-nums">{totalPages}</span>
          </div>
          <div className="flex items-center gap-2">
            <Button
              variant="outline"
              size="sm"
              disabled={currentPage === 1}
              onClick={() => setCurrentPage((p) => Math.max(1, p - 1))}
            >
              <ArrowLeft className="h-3.5 w-3.5 mr-1" />
              Previous
            </Button>
            <Button
              variant="outline"
              size="sm"
              disabled={currentPage === totalPages}
              onClick={() => setCurrentPage((p) => Math.min(totalPages, p + 1))}
            >
              Next
              <ArrowRight className="h-3.5 w-3.5 ml-1" />
            </Button>
          </div>
        </div>
      )}
    </div>
  );
}

// Retain DataTable alias for backward compatibility
export const DataTable = ResponsiveDataView;

// ==========================================
// 11. MOBILE BOTTOM NAVIGATION BAR
// ==========================================
export interface MobileNavItem {
  id: string;
  label: string;
  icon: React.ComponentType<{ className?: string }>;
  badge?: number | string;
}

export const MobileBottomNav: React.FC<{
  items: MobileNavItem[];
  activeId: string;
  onChange: (id: string) => void;
  className?: string;
}> = ({ items, activeId, onChange, className }) => {
  return (
    <nav
      className={cn(
        "fixed bottom-0 left-0 right-0 z-40 bg-white/95 dark:bg-slate-900/95 backdrop-blur-md border-t border-slate-200 dark:border-slate-800 lg:hidden px-2 py-1 shadow-lg safe-area-inset-bottom",
        className
      )}
      aria-label="Mobile Bottom Navigation"
    >
      <div className="flex items-center justify-around">
        {items.map((item) => {
          const Icon = item.icon;
          const isActive = activeId === item.id;
          return (
            <button
              key={item.id}
              onClick={() => onChange(item.id)}
              className={cn(
                "relative flex flex-col items-center justify-center min-h-[52px] min-w-[54px] py-1 px-2 rounded-xl transition cursor-pointer touch-manipulation select-none",
                isActive
                  ? "text-primary-600 dark:text-primary-400 font-semibold"
                  : "text-slate-500 hover:text-slate-800 dark:text-slate-400 dark:hover:text-slate-200"
              )}
            >
              <div className="relative">
                <Icon className={cn("h-5 w-5 transition-transform", isActive && "scale-110")} />
                {item.badge !== undefined && (
                  <span className="absolute -top-1 -right-2 flex h-4 min-w-[16px] items-center justify-center rounded-full bg-rose-600 px-1 text-[10px] font-bold text-white">
                    {item.badge}
                  </span>
                )}
              </div>
              <span className="mt-1 text-[11px] leading-tight line-clamp-1">
                {item.label}
              </span>
              {isActive && (
                <span className="absolute bottom-0.5 h-1 w-5 rounded-full bg-primary-600 dark:bg-primary-400" />
              )}
            </button>
          );
        })}
      </div>
    </nav>
  );
};

// ==========================================
// 12. COMMAND PALETTE / GLOBAL SEARCH MODAL
// ==========================================
export interface CommandItem {
  id: string;
  title: string;
  category?: string;
  shortcut?: string;
  icon?: React.ReactNode;
  onSelect: () => void;
}

export const GlobalSearchDialog: React.FC<{
  isOpen: boolean;
  onClose: () => void;
  commands: CommandItem[];
}> = ({ isOpen, onClose, commands }) => {
  const [query, setQuery] = useState("");

  useEffect(() => {
    const handleKeyDown = (e: KeyboardEvent) => {
      if ((e.metaKey || e.ctrlKey) && e.key === "k") {
        e.preventDefault();
        if (isOpen) onClose();
      } else if (e.key === "Escape" && isOpen) {
        onClose();
      }
    };
    window.addEventListener("keydown", handleKeyDown);
    return () => window.removeEventListener("keydown", handleKeyDown);
  }, [isOpen, onClose]);

  useEffect(() => {
    if (!isOpen) setQuery("");
  }, [isOpen]);

  const filtered = useMemo(() => {
    if (!query.trim()) return commands;
    const q = query.toLowerCase();
    return commands.filter(
      (c) =>
        c.title.toLowerCase().includes(q) ||
        (c.category && c.category.toLowerCase().includes(q))
    );
  }, [commands, query]);

  if (!isOpen) return null;

  return (
    <div
      className="fixed inset-0 z-50 flex items-start justify-center p-4 pt-16 sm:pt-24 bg-ink-950/60 backdrop-blur-sm"
      role="dialog"
      aria-modal="true"
      onMouseDown={(e) => {
        if (e.target === e.currentTarget) onClose();
      }}
    >
      <div className="relative w-full max-w-lg rounded-2xl border border-slate-200 dark:border-slate-800 bg-white dark:bg-slate-900 shadow-2xl overflow-hidden animate-in fade-in zoom-in-95 duration-150">
        <div className="flex items-center gap-3 px-4 py-3 border-b border-slate-100 dark:border-slate-800">
          <Search className="h-5 w-5 text-slate-500 dark:text-slate-400 flex-shrink-0" />
          <input
            autoFocus
            type="text"
            value={query}
            onChange={(e) => setQuery(e.target.value)}
            onKeyDown={(e) => {
              if (e.key === "Enter" && filtered[0]) {
                filtered[0].onSelect();
                onClose();
              }
            }}
            placeholder="Type a command or search modules..."
            className="w-full bg-transparent text-sm text-slate-900 dark:text-white placeholder-slate-400 focus:outline-none"
          />
          <kbd className="hidden sm:inline-flex items-center gap-1 rounded bg-slate-100 dark:bg-slate-800 px-2 py-0.5 text-[10px] font-mono text-slate-500 dark:text-slate-400">
            ESC
          </kbd>
        </div>

        <div className="max-h-80 overflow-y-auto p-2">
          {filtered.length === 0 ? (
            <p className="py-6 text-center text-xs text-slate-500 dark:text-slate-400">
              No matching commands or navigation routes.
            </p>
          ) : (
            <div className="space-y-1">
              {filtered.map((item) => (
                <button
                  key={item.id}
                  onClick={() => {
                    item.onSelect();
                    onClose();
                  }}
                  className="w-full flex items-center justify-between rounded-xl px-3 py-2.5 text-left text-sm text-slate-700 dark:text-slate-200 hover:bg-primary-50 hover:text-primary-700 dark:hover:bg-slate-800 dark:hover:text-white transition cursor-pointer min-h-[44px]"
                >
                  <div className="flex items-center gap-2.5">
                    {item.icon ?? <Sparkles className="h-4 w-4 text-slate-500 dark:text-slate-400" />}
                    <span>{item.title}</span>
                  </div>
                  {item.category && (
                    <span className="text-[10px] uppercase font-semibold text-slate-500 dark:text-slate-400">
                      {item.category}
                    </span>
                  )}
                </button>
              ))}
            </div>
          )}
        </div>
      </div>
    </div>
  );
};

// ==========================================
// 13. NOTIFICATION POPOVER COMPONENT
// ==========================================
export interface NotificationItem {
  id: string;
  title: string;
  message: string;
  timestamp: string;
  read?: boolean;
}

export const NotificationMenu: React.FC<{
  notifications: NotificationItem[];
  onMarkAllRead?: () => void;
}> = ({ notifications, onMarkAllRead }) => {
  const [isOpen, setIsOpen] = useState(false);
  const unreadCount = notifications.filter((n) => !n.read).length;

  return (
    <div className="relative">
      <button
        onClick={() => setIsOpen((prev) => !prev)}
        className="relative inline-flex h-9 w-9 items-center justify-center rounded-lg border border-slate-200 bg-white text-slate-700 shadow-sm transition hover:bg-slate-100 hover:text-slate-900 dark:border-slate-800 dark:bg-slate-900 dark:text-slate-300 dark:hover:bg-slate-800 dark:hover:text-white min-h-[44px] min-w-[44px] sm:min-h-[36px] sm:min-w-[36px] cursor-pointer"
        aria-label="View notifications"
      >
        <Bell className="h-4 w-4" />
        {unreadCount > 0 && (
          <span className="absolute top-1 right-1 flex h-2.5 w-2.5 items-center justify-center rounded-full bg-rose-600 animate-pulse" />
        )}
      </button>

      {isOpen && (
        <div className="absolute right-0 mt-2 w-80 rounded-xl border border-slate-200 dark:border-slate-800 bg-white dark:bg-slate-900 shadow-xl z-50 overflow-hidden animate-in fade-in zoom-in-95">
          <div className="flex items-center justify-between border-b border-slate-100 dark:border-slate-800 px-4 py-3">
            <h4 className="text-xs font-bold text-slate-900 dark:text-white">
              Notifications
            </h4>
            {onMarkAllRead && unreadCount > 0 && (
              <button
                onClick={onMarkAllRead}
                className="text-[11px] text-primary-600 dark:text-primary-400 hover:underline cursor-pointer"
              >
                Mark all read
              </button>
            )}
          </div>
          <div className="max-h-72 overflow-y-auto divide-y divide-slate-100 dark:divide-slate-800">
            {notifications.length === 0 ? (
              <p className="py-6 text-center text-xs text-slate-500 dark:text-slate-400">
                You are all caught up!
              </p>
            ) : (
              notifications.map((item) => (
                <div key={item.id} className="p-3 text-xs hover:bg-slate-50 dark:hover:bg-slate-800/50">
                  <p className="font-semibold text-slate-900 dark:text-white">{item.title}</p>
                  <p className="text-slate-600 dark:text-slate-400 mt-0.5">{item.message}</p>
                  <span className="text-[10px] text-slate-500 dark:text-slate-400 mt-1 block">{item.timestamp}</span>
                </div>
              ))
            )}
          </div>
        </div>
      )}
    </div>
  );
};

// ==========================================
// 14. TOAST NOTIFICATION SYSTEM
// ==========================================
export type ToastVariant = "success" | "error" | "warning" | "info";

export interface ToastItem {
  id: string;
  title?: string;
  message: string;
  variant?: ToastVariant;
  durationMs?: number;
}

interface ToastContextType {
  toasts: ToastItem[];
  addToast: (toast: Omit<ToastItem, "id">) => void;
  removeToast: (id: string) => void;
  toast: {
    (message: string, options?: Omit<ToastItem, "id" | "message">): void;
    success: (message: string, title?: string) => void;
    error: (message: string, title?: string) => void;
    warning: (message: string, title?: string) => void;
    info: (message: string, title?: string) => void;
  };
}

const ToastContext = createContext<ToastContextType | undefined>(undefined);

export const ToastProvider: React.FC<{ children: React.ReactNode }> = ({ children }) => {
  const [toasts, setToasts] = useState<ToastItem[]>([]);

  const removeToast = useCallback((id: string) => {
    setToasts((prev) => prev.filter((t) => t.id !== id));
  }, []);

  const addToast = useCallback(
    (item: Omit<ToastItem, "id">) => {
      const id = `toast-${Date.now()}-${Math.random().toString(36).substring(2, 9)}`;
      const newToast: ToastItem = { ...item, id };
      setToasts((prev) => [...prev, newToast]);

      const duration = item.durationMs ?? 4500;
      if (duration > 0) {
        setTimeout(() => {
          removeToast(id);
        }, duration);
      }
    },
    [removeToast]
  );

  const toastMethods = useMemo(() => {
    const base = (message: string, options?: Omit<ToastItem, "id" | "message">) => {
      addToast({ message, ...options });
    };
    base.success = (message: string, title?: string) => addToast({ message, title, variant: "success" });
    base.error = (message: string, title?: string) => addToast({ message, title, variant: "error" });
    base.warning = (message: string, title?: string) => addToast({ message, title, variant: "warning" });
    base.info = (message: string, title?: string) => addToast({ message, title, variant: "info" });
    return base;
  }, [addToast]);

  return (
    <ToastContext.Provider value={{ toasts, addToast, removeToast, toast: toastMethods }}>
      {children}
      <ToastContainer toasts={toasts} onDismiss={removeToast} />
    </ToastContext.Provider>
  );
};

export const useToast = () => {
  const ctx = useContext(ToastContext);
  if (!ctx) {
    throw new Error("useToast must be used within a ToastProvider");
  }
  return ctx;
};

export const ToastContainer: React.FC<{
  toasts: ToastItem[];
  onDismiss: (id: string) => void;
}> = ({ toasts, onDismiss }) => {
  if (toasts.length === 0) return null;

  return (
    <div className="fixed bottom-16 sm:bottom-4 right-4 z-50 flex flex-col gap-2 max-w-sm w-[calc(100vw-2rem)] sm:w-full pointer-events-none">
      {toasts.map((item) => (
        <div
          key={item.id}
          className={cn(
            "pointer-events-auto flex items-start gap-3 rounded-xl border p-4 shadow-xl transition-all animate-in slide-in-from-bottom-5 dark:bg-slate-900",
            item.variant === "success" && "border-emerald-200 bg-white text-emerald-950 dark:border-emerald-800 dark:text-emerald-200",
            item.variant === "error" && "border-rose-200 bg-white text-rose-950 dark:border-rose-800 dark:text-rose-200",
            item.variant === "warning" && "border-amber-200 bg-white text-amber-950 dark:border-amber-800 dark:text-amber-200",
            (!item.variant || item.variant === "info") && "border-sky-200 bg-white text-sky-950 dark:border-sky-800 dark:text-sky-200"
          )}
        >
          {item.variant === "success" && <CheckCircle2 className="h-5 w-5 text-emerald-700 flex-shrink-0 mt-0.5" />}
          {item.variant === "error" && <AlertCircle className="h-5 w-5 text-rose-600 flex-shrink-0 mt-0.5" />}
          {item.variant === "warning" && <AlertTriangle className="h-5 w-5 text-amber-700 flex-shrink-0 mt-0.5" />}
          {(!item.variant || item.variant === "info") && <Info className="h-5 w-5 text-sky-600 flex-shrink-0 mt-0.5" />}

          <div className="flex-1">
            {item.title && <h5 className="text-sm font-semibold text-slate-900 dark:text-white">{item.title}</h5>}
            <p className="text-xs text-slate-600 dark:text-slate-300">{item.message}</p>
          </div>

          <button
            onClick={() => onDismiss(item.id)}
            className="rounded p-1 text-slate-500 dark:text-slate-400 hover:bg-slate-100 hover:text-slate-600 dark:hover:bg-slate-800 dark:hover:text-slate-200 min-h-[32px] min-w-[32px] flex items-center justify-center cursor-pointer"
          >
            <X className="h-4 w-4" />
          </button>
        </div>
      ))}
    </div>
  );
};

// ==========================================
// 15. PRINT LAYOUTS (RECEIPT & TRANSCRIPT)
// ==========================================
export interface ReceiptPrintProps {
  serialNumber: string;
  paymentReference: string;
  transactionDateUtc: string;
  studentIdNumber: string;
  studentName: string;
  programName: string;
  amount: number;
  paymentMethod: string;
  cashierName: string;
  breakdownItems?: Array<{ description: string; amount: number }>;
  onPrint?: () => void;
}

export const ReceiptPrintLayout: React.FC<ReceiptPrintProps> = ({
  serialNumber,
  paymentReference,
  transactionDateUtc,
  studentIdNumber,
  studentName,
  programName,
  amount,
  paymentMethod,
  cashierName,
  breakdownItems = [],
  onPrint,
}) => {
  const handlePrint = () => {
    if (onPrint) onPrint();
    else window.print();
  };

  return (
    <div className="bg-white text-slate-950 p-6 sm:p-8 max-w-2xl mx-auto border border-slate-300 rounded-xl shadow-sm print:shadow-none print:border-none print:p-0">
      {/* Action Bar */}
      <div className="flex items-center justify-between mb-6 pb-4 border-b border-slate-200 print:hidden">
        <div className="flex items-center gap-2">
          <ShieldCheck className="h-5 w-5 text-emerald-700" />
          <span className="text-sm font-semibold text-slate-800">Verifiable Official Receipt</span>
        </div>
        <Button variant="outline" size="sm" onClick={handlePrint}>
          <Printer className="h-4 w-4 mr-1.5" />
          Print Receipt
        </Button>
      </div>

      {/* Header */}
      <div className="text-center pb-6 border-b-2 border-slate-900">
        <h1 className="text-xl font-bold tracking-tight text-slate-950 uppercase">
          NATIONAL METROPOLITAN UNIVERSITY
        </h1>
        <p className="text-xs text-slate-600 font-semibold mt-0.5">
          OFFICE OF THE BURSAR • CASHIER DESK
        </p>
        <div className="mt-4 inline-block border border-slate-900 px-3 py-1 text-xs font-bold text-slate-900">
          OFFICIAL CASHIER PAYMENT RECEIPT
        </div>
      </div>

      {/* Metadata Grid */}
      <div className="grid grid-cols-2 gap-4 py-4 text-xs border-b border-slate-200">
        <div>
          <span className="text-slate-500 uppercase font-semibold">Receipt Serial:</span>
          <p className="font-mono font-bold text-slate-900 text-sm tabular-nums">{serialNumber}</p>
        </div>
        <div className="text-right">
          <span className="text-slate-500 uppercase font-semibold">Payment Ref:</span>
          <p className="font-mono font-bold text-slate-900 text-sm tabular-nums">{paymentReference}</p>
        </div>
        <div>
          <span className="text-slate-500 uppercase font-semibold">Student Name:</span>
          <p className="font-bold text-slate-900">{studentName}</p>
          <p className="text-slate-600">ID: {studentIdNumber} • {programName}</p>
        </div>
        <div className="text-right">
          <span className="text-slate-500 uppercase font-semibold">Date / Time:</span>
          <p className="font-medium text-slate-800">{new Date(transactionDateUtc).toLocaleString()}</p>
          <p className="text-slate-600">Cashier: {cashierName}</p>
        </div>
      </div>

      {/* Itemized Table */}
      <div className="py-4">
        <table className="w-full text-xs text-left">
          <thead className="border-b border-slate-300 text-slate-700 font-semibold uppercase">
            <tr>
              <th className="py-2">Description</th>
              <th className="py-2 text-right">Tender</th>
              <th className="py-2 text-right">Amount (ETB)</th>
            </tr>
          </thead>
          <tbody className="divide-y divide-slate-100">
            {breakdownItems.length > 0 ? (
              breakdownItems.map((item, idx) => (
                <tr key={idx}>
                  <td className="py-2.5 font-medium text-slate-900">{item.description}</td>
                  <td className="py-2.5 text-right text-slate-600">{paymentMethod}</td>
                  <td className="py-2.5 text-right font-mono font-semibold text-slate-900 tabular-nums">
                    {formatMoney(item.amount)}
                  </td>
                </tr>
              ))
            ) : (
              <tr>
                <td className="py-2.5 font-medium text-slate-900">Tuition & Institutional Fee Settlement</td>
                <td className="py-2.5 text-right text-slate-600">{paymentMethod}</td>
                <td className="py-2.5 text-right font-mono font-semibold text-slate-900 tabular-nums">
                  {formatMoney(amount)}
                </td>
              </tr>
            )}
          </tbody>
          <tfoot className="border-t-2 border-slate-900">
            <tr>
              <td colSpan={2} className="py-3 text-right font-bold uppercase text-slate-900 text-sm">
                Total Amount Paid:
              </td>
              <td className="py-3 text-right font-mono font-bold text-slate-950 text-base tabular-nums">
                {formatMoney(amount)}
              </td>
            </tr>
          </tfoot>
        </table>
      </div>

      {/* Verification & Stamp Area */}
      <div className="mt-6 pt-4 border-t border-slate-200 grid grid-cols-2 gap-4 items-center">
        <div className="flex items-center gap-3">
          <div className="p-2 border border-slate-300 rounded bg-slate-50">
            <QrCode className="h-12 w-12 text-slate-800" />
          </div>
          <div className="text-[10px] text-slate-500 leading-tight">
            <p className="font-semibold text-slate-700">Digital Verification QR</p>
            <p>Scan to verify ledger entry against the NMU Student Accounts registry.</p>
          </div>
        </div>
        <div className="text-right">
          <div className="inline-block border-2 border-dashed border-slate-300 rounded p-3 text-center">
            <p className="text-[10px] font-bold uppercase text-slate-500 dark:text-slate-400">OFFICIAL BURSAR STAMP</p>
            <p className="text-xs font-semibold text-slate-800 mt-1">PAID & VERIFIED</p>
          </div>
        </div>
      </div>
    </div>
  );
};

export interface TranscriptCourseItem {
  courseCode: string;
  courseTitle: string;
  credits: number;
  letterGrade: string;
  gradePoints: number;
}

export interface TranscriptSemesterBlock {
  semesterName: string;
  courses: TranscriptCourseItem[];
  termGpa: number;
  termCredits: number;
}

/** QR code for a URL (used on printed documents). */
export const QrImage: React.FC<{ value: string; size?: number }> = ({ value, size = 72 }) => <QRCodeSVG value={value} size={size} />;

export interface TranscriptPrintProps {
  studentName: string;
  studentIdNumber: string;
  programName: string;
  facultyName: string;
  admissionDate: string;
  cumulativeGpa: number;
  totalCreditsEarned: number;
  academicStanding: string;
  sha256Seal: string;
  issuedDateUtc: string;
  /** When given, a QR code and the code itself are printed so the paper can be checked online. */
  verificationCode?: string;
  verificationUrl?: string;
  semesters: TranscriptSemesterBlock[];
  onPrint?: () => void;
}

export const TranscriptPrintLayout: React.FC<TranscriptPrintProps> = ({
  studentName,
  studentIdNumber,
  programName,
  facultyName,
  admissionDate,
  cumulativeGpa,
  totalCreditsEarned,
  academicStanding,
  sha256Seal,
  issuedDateUtc,
  verificationCode,
  verificationUrl,
  semesters,
  onPrint,
}) => {
  const handlePrint = () => {
    if (onPrint) onPrint();
    else window.print();
  };

  return (
    <div className="bg-white text-slate-950 p-6 sm:p-10 max-w-4xl mx-auto border border-slate-300 rounded-xl shadow-sm print:shadow-none print:border-none print:p-0">
      {/* Action Bar */}
      <div className="flex items-center justify-between mb-8 pb-4 border-b border-slate-200 print:hidden">
        <div className="flex items-center gap-2">
          <ShieldCheck className="h-5 w-5 text-primary-600" />
          <span className="text-sm font-semibold text-slate-800">
            Cryptographically Signed Official Academic Transcript
          </span>
        </div>
        <Button variant="outline" size="sm" onClick={handlePrint}>
          <Printer className="h-4 w-4 mr-1.5" />
          Print Transcript
        </Button>
      </div>

      {/* University Header */}
      <div className="text-center pb-6 border-b-2 border-slate-900">
        <h1 className="text-2xl font-serif font-bold text-slate-950">
          NATIONAL METROPOLITAN UNIVERSITY
        </h1>
        <p className="text-xs text-slate-600 font-semibold mt-1">
          OFFICE OF THE UNIVERSITY REGISTRAR • ACCREDITED ACADEMIC RECORD
        </p>
        <p className="text-xs text-slate-500 mt-0.5">100 University Boulevard, Academic City, Metro Campus</p>
      </div>

      {/* Student Academic Profile */}
      <div className="grid grid-cols-2 gap-4 py-4 text-xs border-b border-slate-300 my-4 bg-slate-50/50 p-4 rounded-lg">
        <div>
          <p className="text-slate-500 uppercase font-semibold">Student Name:</p>
          <p className="font-bold text-sm text-slate-900">{studentName}</p>
          <p className="mt-1 text-slate-500 uppercase font-semibold">Student ID:</p>
          <p className="font-mono font-bold text-slate-900 tabular-nums">{studentIdNumber}</p>
          <p className="mt-1 text-slate-500 uppercase font-semibold">Faculty / Department:</p>
          <p className="font-medium text-slate-800">{facultyName}</p>
        </div>
        <div className="text-right">
          <p className="text-slate-500 uppercase font-semibold">Degree Program:</p>
          <p className="font-bold text-sm text-slate-900">{programName}</p>
          <p className="mt-1 text-slate-500 uppercase font-semibold">Matriculation Date:</p>
          <p className="font-medium text-slate-800">{admissionDate}</p>
          <p className="mt-1 text-slate-500 uppercase font-semibold">Academic Standing:</p>
          <p className="font-bold text-emerald-700">{academicStanding}</p>
        </div>
      </div>

      {/* Semesters & Courses Breakdown */}
      <div className="space-y-6">
        {semesters.map((sem, sIdx) => (
          <div key={sIdx} className="space-y-2">
            <div className="flex items-center justify-between border-b border-slate-200 pb-1">
              <h3 className="text-xs font-bold text-slate-900">
                {sem.semesterName}
              </h3>
              <span className="text-xs font-medium text-slate-600">
                Term GPA: <strong className="text-slate-900 font-mono tabular-nums">{sem.termGpa.toFixed(2)}</strong> | Credits:{" "}
                <strong className="text-slate-900 font-mono tabular-nums">{sem.termCredits}</strong>
              </span>
            </div>

            <table className="w-full text-xs text-left">
              <thead className="text-[11px] text-slate-500 border-b border-slate-100">
                <tr>
                  <th className="py-1.5 w-24">Course Code</th>
                  <th className="py-1.5">Course Title</th>
                  <th className="py-1.5 text-center w-16">Credits</th>
                  <th className="py-1.5 text-center w-16">Grade</th>
                  <th className="py-1.5 text-right w-20">Points</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {sem.courses.map((course, cIdx) => (
                  <tr key={cIdx}>
                    <td className="py-1.5 font-mono font-semibold text-slate-900">{course.courseCode}</td>
                    <td className="py-1.5 text-slate-800">{course.courseTitle}</td>
                    <td className="py-1.5 text-center text-slate-700 font-mono tabular-nums">{course.credits}</td>
                    <td className="py-1.5 text-center font-bold text-slate-900">{course.letterGrade}</td>
                    <td className="py-1.5 text-right font-mono text-slate-700 tabular-nums">{course.gradePoints.toFixed(2)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        ))}
      </div>

      {/* Cumulative Summary Box */}
      <div className="mt-8 pt-4 border-t-2 border-slate-900 flex items-center justify-between bg-slate-50 p-4 rounded-lg">
        <div>
          <span className="text-xs uppercase font-semibold text-slate-500">Cumulative Earned Credits</span>
          <p className="text-lg font-bold text-slate-900 font-mono tabular-nums">{totalCreditsEarned} Credits</p>
        </div>
        <div className="text-right">
          <span className="text-xs uppercase font-semibold text-slate-500">Cumulative GPA (CGPA)</span>
          <p className="text-2xl font-bold text-primary-700 tabular-nums">{cumulativeGpa.toFixed(2)} / 4.00</p>
        </div>
      </div>

      {/* Cryptographic Seal & Registrar Sign-off */}
      <div className="mt-8 pt-6 border-t border-slate-200 grid grid-cols-2 gap-4 items-end text-xs">
        <div>
          <p className="font-semibold text-slate-900 uppercase">Cryptographic Audit Seal (SHA-256):</p>
          <p className="font-mono text-[10px] text-slate-500 break-all bg-slate-100 p-2 rounded mt-1 border border-slate-200 tabular-nums">
            {sha256Seal}
          </p>
          <p className="text-[10px] text-slate-500 dark:text-slate-400 mt-1">Issued: {new Date(issuedDateUtc).toUTCString()}</p>
          {verificationCode && verificationUrl && (
            <div className="flex items-center gap-3 mt-3">
              <QRCodeSVG value={verificationUrl} size={72} />
              <div className="text-[10px] text-slate-600">
                <p className="font-semibold uppercase text-slate-900">Verify this document</p>
                <p>Scan the code or enter it at the address below.</p>
                <p className="font-mono text-xs text-slate-900 mt-0.5">{verificationCode}</p>
                <p className="break-all text-slate-500">{verificationUrl}</p>
              </div>
            </div>
          )}
        </div>
        <div className="text-right">
          <div className="inline-block border-t border-slate-900 pt-2 w-48 text-center">
            <p className="text-[10px] text-slate-500">University Registrar</p>
          </div>
        </div>
      </div>
    </div>
  );
};


// ==========================================
// K-12 REPORT CARD (printable, verifiable)
// ==========================================
export interface ReportCardPrintSubject {
  code: string;
  title: string;
  mark?: number | null;
  descriptor?: string | null;
  teacherName?: string | null;
}

/** The fields of the API's report card; the portals pass the card as it comes. */
export interface ReportCardPrintProps {
  schoolName: string;
  studentName: string;
  studentIdNumber: string;
  gradeName: string;
  className: string;
  yearName: string;
  semesterName: string;
  isKindergarten: boolean;
  subjects: ReportCardPrintSubject[];
  average?: number | null;
  rank?: number | null;
  rankedOutOf?: number | null;
  daysAbsent: number;
  conduct?: string | null;
  comment?: string | null;
  homeroomTeacherName?: string | null;
  approvedOn: string;
  issuedOn: string;
  verificationCode: string;
  yearAverage?: number | null;
  yearDecision?: string | null;
  nextGradeName?: string | null;
  /** Where the code can be checked; a QR code is printed when given. */
  verificationUrl?: string;
}

const descriptorText: Record<string, string> = { Excellent: "Excellent", VeryGood: "Very good", Good: "Good", NeedsImprovement: "Needs improvement" };
const conductText: Record<string, string> = { A: "A (Excellent)", B: "B (Very good)", C: "C (Good)", D: "D (Needs improvement)" };
const decisionText = (decision: string, next?: string | null) =>
  decision === "Promoted" ? `Promoted${next ? ` to ${next}` : ""}`
  : decision === "PromotedOnCondition" ? `Promoted on condition${next ? ` to ${next}` : ""}`
  : decision === "Completed" ? "Completed school"
  : "Repeats the grade";
const num = (n?: number | null) => (n === null || n === undefined ? "—" : (Math.round(n * 100) / 100).toString());

export const ReportCardPrintLayout: React.FC<{ card: ReportCardPrintProps }> = ({ card }) => (
  <div className="bg-white text-slate-950 p-6 sm:p-10 max-w-3xl mx-auto border border-slate-300 rounded-xl shadow-sm print:shadow-none print:border-none print:p-0">
    <div className="flex items-center justify-between mb-6 pb-4 border-b border-slate-200 print:hidden">
      <div className="flex items-center gap-2">
        <ShieldCheck className="h-5 w-5 text-primary-600" />
        <span className="text-sm font-semibold text-slate-800">Signed report card — it can be checked with its code</span>
      </div>
      <Button variant="outline" size="sm" onClick={() => window.print()}>
        <Printer className="h-4 w-4 mr-1.5" />
        Print
      </Button>
    </div>

    <div className="text-center pb-4 border-b-2 border-slate-900">
      <h1 className="text-2xl font-serif font-bold uppercase">{card.schoolName || "School"}</h1>
      <p className="text-xs font-semibold text-slate-600 mt-1 uppercase tracking-wide">Report card · {card.semesterName}</p>
    </div>

    <div className="grid grid-cols-2 gap-4 text-xs my-4 bg-slate-50 p-4 rounded-lg">
      <div>
        <p className="text-slate-500 uppercase font-semibold">Pupil</p>
        <p className="font-bold text-sm">{card.studentName}</p>
        <p className="mt-1 text-slate-500 uppercase font-semibold">Student ID</p>
        <p className="font-mono font-bold">{card.studentIdNumber}</p>
      </div>
      <div className="text-right">
        <p className="text-slate-500 uppercase font-semibold">Class</p>
        <p className="font-bold text-sm">{card.className}</p>
        <p className="mt-1 text-slate-500 uppercase font-semibold">School year</p>
        <p className="font-medium">{card.yearName}</p>
      </div>
    </div>

    <table className="w-full text-xs text-left">
      <thead className="text-[11px] text-slate-500 border-b border-slate-300">
        <tr>
          <th className="py-1.5">{card.isKindergarten ? "Learning area" : "Subject"}</th>
          <th className="py-1.5">Teacher</th>
          <th className="py-1.5 text-right w-32">{card.isKindergarten ? "Result" : "Mark (out of 100)"}</th>
        </tr>
      </thead>
      <tbody className="divide-y divide-slate-100">
        {card.subjects.map((s) => (
          <tr key={s.code}>
            <td className="py-1.5 font-medium">{s.title}</td>
            <td className="py-1.5 text-slate-600">{s.teacherName ?? "—"}</td>
            <td className="py-1.5 text-right font-mono font-semibold">{card.isKindergarten ? (s.descriptor ? descriptorText[s.descriptor] ?? s.descriptor : "—") : num(s.mark)}</td>
          </tr>
        ))}
      </tbody>
    </table>

    <div className="mt-6 grid grid-cols-2 sm:grid-cols-4 gap-3 text-xs">
      {!card.isKindergarten && (
        <div className="rounded-lg bg-slate-50 p-3"><p className="text-slate-500 uppercase font-semibold">Average</p><p className="text-lg font-bold">{num(card.average)}</p></div>
      )}
      {!card.isKindergarten && card.rank != null && (
        <div className="rounded-lg bg-slate-50 p-3"><p className="text-slate-500 uppercase font-semibold">Rank in class</p><p className="text-lg font-bold">{card.rank} of {card.rankedOutOf}</p></div>
      )}
      <div className="rounded-lg bg-slate-50 p-3"><p className="text-slate-500 uppercase font-semibold">Days absent</p><p className="text-lg font-bold">{card.daysAbsent}</p></div>
      <div className="rounded-lg bg-slate-50 p-3"><p className="text-slate-500 uppercase font-semibold">Conduct</p><p className="text-sm font-bold">{card.conduct ? conductText[card.conduct] ?? card.conduct : "—"}</p></div>
    </div>

    {card.comment && (
      <div className="mt-4 text-xs">
        <p className="text-slate-500 uppercase font-semibold">Homeroom teacher's comment</p>
        <p className="mt-1 italic">“{card.comment}”</p>
      </div>
    )}

    {card.yearDecision && (
      <div className="mt-4 rounded-lg border-2 border-slate-900 p-3 text-sm flex items-center justify-between">
        <span className="font-semibold uppercase text-xs">Year result</span>
        <span className="font-bold">
          {card.yearAverage != null && !card.isKindergarten ? `Year average ${num(card.yearAverage)} · ` : ""}
          {decisionText(card.yearDecision, card.nextGradeName)}
        </span>
      </div>
    )}

    <div className="mt-8 pt-4 border-t border-slate-200 grid grid-cols-2 gap-4 items-end text-xs">
      <div className="space-y-1">
        <p>Approved: <span className="font-medium">{card.approvedOn}</span></p>
        <p>Printed: <span className="font-medium">{card.issuedOn}</span></p>
        <div className="flex items-center gap-3 pt-2">
          {card.verificationUrl && <QRCodeSVG value={card.verificationUrl} size={64} />}
          <div className="text-[10px] text-slate-600">
            <p className="font-semibold uppercase text-slate-900">Verify this report card</p>
            <p className="font-mono text-xs text-slate-900">{card.verificationCode}</p>
            {card.verificationUrl && <p className="break-all text-slate-500">{card.verificationUrl}</p>}
          </div>
        </div>
      </div>
      <div className="text-right space-y-6">
        <div className="inline-block border-t border-slate-900 pt-1 w-48 text-center">
          <p className="text-[10px] text-slate-500">Homeroom teacher{card.homeroomTeacherName ? ` — ${card.homeroomTeacherName}` : ""}</p>
        </div>
        <div className="inline-block border-t border-slate-900 pt-1 w-48 text-center">
          <p className="text-[10px] text-slate-500">Principal</p>
        </div>
      </div>
    </div>
  </div>
);

// ==========================================
// FIRST SIGN-IN (the one-time password from a school sign-in slip)
// ==========================================
export interface FirstSignInFormProps {
  /** Resolve when the password is saved; throw to keep the form open. */
  onSubmit: (newPassword: string) => Promise<void>;
  onCancel: () => void;
  error?: string | null;
  busy?: boolean;
}

/** Shown after someone signs in with the one-time password from their sign-in slip: they choose their own password. */
export const FirstSignInForm: React.FC<FirstSignInFormProps> = ({ onSubmit, onCancel, error, busy }) => {
  const [password, setPassword] = useState("");
  const [confirm, setConfirm] = useState("");
  const [mismatch, setMismatch] = useState(false);

  const submit = (e: React.FormEvent) => {
    e.preventDefault();
    if (password !== confirm) {
      setMismatch(true);
      return;
    }
    setMismatch(false);
    void onSubmit(password);
  };

  const message = mismatch ? "The two passwords are not the same." : error;
  return (
    <div className="min-h-screen flex items-center justify-center bg-slate-50 dark:bg-slate-950 px-4 py-10">
      <form
        onSubmit={submit}
        className="w-full max-w-sm space-y-5 rounded-2xl border border-slate-200/80 dark:border-slate-800 bg-white dark:bg-slate-900 p-7 shadow-lift"
        aria-label="Choose your password"
      >
        <div className="space-y-1">
          <h1 className="text-2xl font-semibold tracking-tight text-slate-900 dark:text-slate-100">Choose your password</h1>
          <p className="text-sm text-slate-500 dark:text-slate-400">
            The password on your sign-in slip works only once. Choose your own password now; you will use it every time you sign in.
          </p>
        </div>
        {message && (
          <div role="alert" className="rounded-lg border border-red-200 bg-red-50 px-3 py-2 text-sm text-red-700 dark:border-red-900 dark:bg-red-950/40 dark:text-red-300">
            {message}
          </div>
        )}
        <Input label="New password (at least 12 characters)" type="password" autoComplete="new-password" minLength={12} value={password} onChange={(e) => setPassword(e.target.value)} required />
        <Input label="Type it again" type="password" autoComplete="new-password" minLength={12} value={confirm} onChange={(e) => setConfirm(e.target.value)} required />
        <p className="text-xs text-slate-500 dark:text-slate-400">Tip: a short sentence you will remember, such as three or four words, makes a good password.</p>
        <div className="flex gap-2">
          <Button type="button" variant="outline" onClick={onCancel} disabled={busy}>Back</Button>
          <Button type="submit" variant="primary" className="flex-1" disabled={busy}>{busy ? "Saving..." : "Save my password"}</Button>
        </div>
      </form>
    </div>
  );
};

// ==========================================
// LOGIN FORM (shared by the student and staff portals)
// ==========================================
export interface LoginFormValues {
  /** What the person typed to sign in: an email, a pupil's student ID or a guardian's phone number. */
  email: string;
  password: string;
  mfaCode?: string;
}

export interface LoginFormProps {
  title: string;
  subtitle?: string;
  /** Resolve when sign-in succeeded; throw (or reject) to keep the form open. */
  onSubmit: (values: LoginFormValues) => Promise<void>;
  /** Message to show above the form (already user-safe, e.g. from getApiErrorMessage). */
  error?: string | null;
  /** The password was accepted and the server now needs the 6-digit authenticator code. */
  requiresMfa?: boolean;
  busy?: boolean;
  onCancelMfa?: () => void;
  /** Shows a "Forgot password?" link when provided. */
  onForgotPassword?: () => void;
  /** A success message above the form, such as "Your password is saved". */
  notice?: string | null;
  /** Fills in the sign-in name, e.g. after the person chose their password on first sign-in. */
  initialLogin?: string;
}

export const LoginForm: React.FC<LoginFormProps> = ({ title, subtitle, onSubmit, error, requiresMfa, busy, onCancelMfa, onForgotPassword, notice, initialLogin }) => {
  const [email, setEmail] = useState(initialLogin ?? "");
  const [password, setPassword] = useState("");
  const [mfaCode, setMfaCode] = useState("");

  const submit = (e: React.FormEvent) => {
    e.preventDefault();
    void onSubmit({ email: email.trim(), password, mfaCode: requiresMfa ? mfaCode.trim() : undefined });
  };

  return (
    <div className="min-h-screen grid lg:grid-cols-[minmax(0,5fr)_minmax(0,6fr)] bg-slate-50 dark:bg-slate-950">
      <aside className="relative hidden lg:flex flex-col justify-between overflow-hidden bg-ink-900 p-12 text-ink-100">
        <div
          aria-hidden
          className="pointer-events-none absolute inset-0 opacity-[0.07]"
          style={{ backgroundImage: "linear-gradient(#fff 1px, transparent 1px), linear-gradient(90deg, #fff 1px, transparent 1px)", backgroundSize: "36px 36px" }}
        />
        <div className="relative flex items-center gap-3">
          <span className="flex h-10 w-10 items-center justify-center rounded-xl bg-accent-500 text-ink-950"><GraduationCap className="h-5 w-5" /></span>
          <span className="text-lg font-semibold tracking-tight text-white">University SMS</span>
        </div>
        <div className="relative max-w-md space-y-4">
          <p className="text-4xl font-semibold leading-tight tracking-tight text-white">Everything about your studies, in one place.</p>
          <p className="text-base leading-relaxed text-ink-300">Register for courses, follow grades, pay fees and talk to your advisor. Staff manage classes, records and finance from the same system.</p>
        </div>
        <p className="relative text-xs text-ink-400">Need help signing in? Contact the registrar&apos;s office.</p>
      </aside>
      <main className="flex items-center justify-center px-4 py-10">
        <form
          onSubmit={submit}
          className="w-full max-w-sm space-y-5 rounded-2xl border border-slate-200/80 dark:border-slate-800 bg-white dark:bg-slate-900 p-7 shadow-lift"
          aria-label="Sign in"
        >
          <div className="space-y-1">
            <span className="mb-3 flex h-10 w-10 items-center justify-center rounded-xl bg-primary-600 text-white lg:hidden"><GraduationCap className="h-5 w-5" /></span>
            <h1 className="text-2xl font-semibold tracking-tight text-slate-900 dark:text-slate-100">{title}</h1>
            {subtitle && <p className="text-sm text-slate-500 dark:text-slate-400">{subtitle}</p>}
          </div>

          {notice && !error && (
            <div role="status" className="rounded-lg border border-emerald-200 bg-emerald-50 px-3 py-2 text-sm text-emerald-800 dark:border-emerald-900 dark:bg-emerald-950/40 dark:text-emerald-300">
              {notice}
            </div>
          )}
          {error && (
            <div role="alert" className="rounded-lg border border-red-200 bg-red-50 px-3 py-2 text-sm text-red-700 dark:border-red-900 dark:bg-red-950/40 dark:text-red-300">
              {error}
            </div>
          )}

          {!requiresMfa ? (
            <>
              <Input
                label="Email, student ID or phone number"
                type="text"
                autoComplete="username"
                autoCapitalize="none"
                spellCheck={false}
                value={email}
                onChange={(e) => setEmail(e.target.value)}
                required
              />
              <Input label="Password" type="password" autoComplete="current-password" value={password} onChange={(e) => setPassword(e.target.value)} required />
            </>
          ) : (
            <>
              <p className="text-sm text-slate-600 dark:text-slate-300">
                Enter the 6-digit code from your authenticator app to finish signing in.
              </p>
              <Input
                label="Authentication code"
                inputMode="numeric"
                autoComplete="one-time-code"
                maxLength={6}
                value={mfaCode}
                onChange={(e) => setMfaCode(e.target.value.replace(/\D/g, ""))}
                required
              />
            </>
          )}

          <div className="flex gap-2">
            {requiresMfa && onCancelMfa && (
              <Button type="button" variant="outline" onClick={onCancelMfa} disabled={busy}>
                Back
              </Button>
            )}
            <Button type="submit" variant="primary" className="flex-1" disabled={busy}>
              {busy ? "Signing in..." : requiresMfa ? "Verify" : "Sign in"}
            </Button>
          </div>
          {!requiresMfa && onForgotPassword && (
            <button type="button" onClick={onForgotPassword} className="text-sm text-primary-600 hover:underline dark:text-primary-400">
              Forgot password?
            </button>
          )}
        </form>
      </main>
    </div>
  );
};

// ==========================================
// MESSAGING VIEW
// ==========================================

export interface MsgThread { threadId: string; subject: string; peerName: string; lastMessagePreview: string; lastMessageAtUtc: string; unread: number }
export interface MsgMessage { id: string; senderName: string; body: string; sentAtUtc: string; mine: boolean }
export interface MsgContact { userId: string; name: string; label: string }

export interface MessagingViewProps {
  threads: MsgThread[] | undefined;
  loading?: boolean;
  selectedId: string | null;
  onSelect: (id: string | null) => void;
  thread?: { subject: string; peerName: string; messages: MsgMessage[] };
  onReply: (body: string) => Promise<unknown>;
  contacts: MsgContact[] | undefined;
  onSearchContacts: (q: string) => void;
  onStart: (v: { recipientUserId: string; subject: string; body: string }) => Promise<unknown>;
  error?: string | null;
}

/** Presentational inbox: thread list, conversation, and a "new message" form. Data comes from the host app. */
export const MessagingView: React.FC<MessagingViewProps> = (p) => {
  const [composing, setComposing] = useState(false);
  const [q, setQ] = useState("");
  const [to, setTo] = useState<MsgContact | null>(null);
  const [subject, setSubject] = useState("");
  const [body, setBody] = useState("");
  const [reply, setReply] = useState("");
  const [busy, setBusy] = useState(false);

  const run = async (fn: () => Promise<unknown>, done: () => void) => {
    setBusy(true);
    try { await fn(); done(); } catch { /* the host surfaces the error via props.error */ } finally { setBusy(false); }
  };

  return (
    <div className="grid gap-4 lg:grid-cols-[320px_1fr]">
      <Card title="Messages" subtitle="Private conversations with your instructors, advisor and the school office.">
        <Button size="sm" onClick={() => { setComposing(true); p.onSelect(null); }}>New message</Button>
        <ul className="mt-3 divide-y divide-slate-100 dark:divide-slate-800">
          {p.loading && <li className="py-3 text-sm text-slate-500">Loading…</li>}
          {!p.loading && p.threads?.length === 0 && <li className="py-3 text-sm text-slate-500">No conversations yet.</li>}
          {p.threads?.map((t) => (
            <li key={t.threadId}>
              <button
                onClick={() => { setComposing(false); p.onSelect(t.threadId); }}
                className={`w-full text-left py-2 px-2 rounded ${p.selectedId === t.threadId ? "bg-slate-100 dark:bg-slate-800" : ""}`}
              >
                <div className="flex items-center justify-between gap-2">
                  <span className={`text-sm truncate ${t.unread ? "font-bold" : "font-medium"}`}>{t.subject}</span>
                  {t.unread > 0 && <span className="text-[10px] bg-blue-600 text-white rounded-full px-1.5">{t.unread}</span>}
                </div>
                <div className="text-xs text-slate-500 truncate">{t.peerName} · {t.lastMessagePreview}</div>
              </button>
            </li>
          ))}
        </ul>
      </Card>

      <Card title={composing ? "New message" : p.thread ? p.thread.subject : "Select a conversation"} subtitle={!composing && p.thread ? `With ${p.thread.peerName}` : undefined}>
        {p.error && <p role="alert" className="mb-3 text-sm text-red-600">{p.error}</p>}
        {composing && (
          <div className="space-y-3">
            {to ? (
              <div className="text-sm">To: <strong>{to.name}</strong> <span className="text-slate-500">({to.label})</span>{" "}
                <button className="text-blue-600 underline" onClick={() => setTo(null)}>change</button></div>
            ) : (
              <div>
                <Input label="Find a recipient" value={q} onChange={(e) => { setQ(e.target.value); p.onSearchContacts(e.target.value); }} />
                <ul className="mt-2 max-h-48 overflow-auto divide-y divide-slate-100 dark:divide-slate-800">
                  {p.contacts?.length === 0 && <li className="py-2 text-sm text-slate-500">No one you can message matches.</li>}
                  {p.contacts?.map((c) => (
                    <li key={c.userId}><button className="w-full text-left py-2 text-sm hover:bg-slate-50 dark:hover:bg-slate-800 px-2" onClick={() => setTo(c)}>{c.name} <span className="text-xs text-slate-500">· {c.label}</span></button></li>
                  ))}
                </ul>
              </div>
            )}
            <Input label="Subject" value={subject} maxLength={150} onChange={(e) => setSubject(e.target.value)} />
            <Textarea label="Message" value={body} maxLength={4000} rows={5} onChange={(e) => setBody(e.target.value)} />
            <Button
              disabled={busy || !to || !subject.trim() || !body.trim()}
              onClick={() => run(
                () => p.onStart({ recipientUserId: to!.userId, subject: subject.trim(), body: body.trim() }).then((r) => { const id = (r as { id?: string } | undefined)?.id; if (id) p.onSelect(id); }),
                () => { setComposing(false); setTo(null); setSubject(""); setBody(""); setQ(""); },
              )}
            >Send</Button>
          </div>
        )}
        {!composing && p.thread && (
          <div className="space-y-3">
            <div className="space-y-2 max-h-[50vh] overflow-auto">
              {p.thread.messages.map((m) => (
                <div key={m.id} className={`flex ${m.mine ? "justify-end" : "justify-start"}`}>
                  <div className={`max-w-[80%] rounded-lg px-3 py-2 text-sm whitespace-pre-wrap ${m.mine ? "bg-blue-600 text-white" : "bg-slate-100 dark:bg-slate-800"}`}>
                    <div className="text-[10px] opacity-70 mb-0.5">{m.mine ? "You" : m.senderName} · {new Date(m.sentAtUtc).toLocaleString()}</div>
                    {m.body}
                  </div>
                </div>
              ))}
            </div>
            <Textarea label="Reply" value={reply} maxLength={4000} rows={3} onChange={(e) => setReply(e.target.value)} />
            <Button disabled={busy || !reply.trim()} onClick={() => run(() => p.onReply(reply.trim()), () => setReply(""))}>Send reply</Button>
          </div>
        )}
      </Card>
    </div>
  );
};

// ==========================================
// APP SHELL: SIDEBAR NAVIGATION + TOP BAR + HELP
// ==========================================
export interface ShellNavItem {
  id: string;
  label: string;
  icon: React.ComponentType<{ className?: string }>;
  badge?: string | number;
  /** Items with the same group are listed together under a small heading. */
  group?: string;
}

export interface ShellUser {
  name: string;
  detail?: string;
}

function initialsOf(name: string) {
  return name
    .split(/\s+/)
    .filter(Boolean)
    .slice(0, 2)
    .map((p) => p[0]!.toUpperCase())
    .join("");
}

const SidebarContents: React.FC<{
  brand: string;
  brandSub?: string;
  items: ShellNavItem[];
  activeId: string;
  onSelect: (id: string) => void;
  user: ShellUser;
  onHelp?: () => void;
  onChangePassword?: () => void;
  onSignOut: () => void;
}> = ({ brand, brandSub, items, activeId, onSelect, user, onHelp, onChangePassword, onSignOut }) => {
  const groups: { name?: string; items: ShellNavItem[] }[] = [];
  for (const it of items) {
    const last = groups[groups.length - 1];
    if (last && last.name === it.group) last.items.push(it);
    else groups.push({ name: it.group, items: [it] });
  }
  const rowBtn =
    "flex w-full items-center gap-2.5 rounded-lg px-3 py-2 text-sm text-ink-300 transition hover:bg-white/5 hover:text-white cursor-pointer min-h-[40px]";

  return (
    <div className="flex h-full flex-col bg-ink-900 text-ink-100">
      <div className="flex items-center gap-3 px-5 pb-4 pt-5">
        <span className="flex h-9 w-9 flex-shrink-0 items-center justify-center rounded-xl bg-accent-500 text-ink-950">
          <GraduationCap className="h-5 w-5" />
        </span>
        <div className="min-w-0 leading-tight">
          <p className="truncate text-[15px] font-semibold tracking-tight text-white">{brand}</p>
          {brandSub && <p className="truncate text-xs text-ink-400">{brandSub}</p>}
        </div>
      </div>

      <nav className="flex-1 space-y-4 overflow-y-auto px-3 py-2" aria-label="Main navigation">
        {groups.map((g, gi) => (
          <div key={gi} className="space-y-0.5">
            {g.name && <p className="px-3 pb-1 pt-2 text-xs font-medium text-ink-400">{g.name}</p>}
            {g.items.map((it) => {
              const Icon = it.icon;
              const active = it.id === activeId;
              return (
                <button
                  key={it.id}
                  type="button"
                  onClick={() => onSelect(it.id)}
                  aria-current={active ? "page" : undefined}
                  className={cn(
                    "relative flex w-full items-center gap-3 rounded-lg px-3 py-2 text-left text-sm transition cursor-pointer min-h-[40px]",
                    active ? "bg-white/10 font-semibold text-white" : "text-ink-300 hover:bg-white/5 hover:text-white"
                  )}
                >
                  {active && <span className="absolute left-0 top-2 bottom-2 w-1 rounded-r-full bg-accent-500" />}
                  <Icon className={cn("h-[18px] w-[18px] flex-shrink-0", active ? "text-accent-400" : "text-ink-400")} />
                  <span className="flex-1 truncate">{it.label}</span>
                  {it.badge !== undefined && (
                    <span className="rounded-full bg-accent-500 px-1.5 text-[11px] font-semibold text-ink-950">{it.badge}</span>
                  )}
                </button>
              );
            })}
          </div>
        ))}
      </nav>

      <div className="space-y-1 border-t border-white/10 p-3">
        {onHelp && (
          <button type="button" onClick={onHelp} className={rowBtn}>
            <HelpCircle className="h-[18px] w-[18px] text-ink-400" /> How to use this portal
          </button>
        )}
        {onChangePassword && (
          <button type="button" onClick={onChangePassword} className={rowBtn}>
            <KeyRound className="h-[18px] w-[18px] text-ink-400" /> Change password
          </button>
        )}
        <button type="button" onClick={onSignOut} className={rowBtn}>
          <LogOut className="h-[18px] w-[18px] text-ink-400" /> Sign out
        </button>
        <div className="mt-2 flex items-center gap-3 rounded-xl bg-white/5 px-3 py-2.5">
          <span className="flex h-9 w-9 flex-shrink-0 items-center justify-center rounded-full bg-primary-600 text-sm font-semibold text-white">
            {initialsOf(user.name)}
          </span>
          <div className="min-w-0 leading-tight">
            <p className="truncate text-sm font-medium text-white">{user.name}</p>
            {user.detail && <p className="truncate text-xs text-ink-400">{user.detail}</p>}
          </div>
        </div>
      </div>
    </div>
  );
};

export const AppShell: React.FC<{
  brand: string;
  brandSub?: string;
  items: ShellNavItem[];
  activeId: string;
  onSelect: (id: string) => void;
  user: ShellUser;
  /** Buttons shown at the right of the top bar (search, notifications...). The theme toggle is always added. */
  headerActions?: React.ReactNode;
  onHelp?: () => void;
  onChangePassword?: () => void;
  onSignOut: () => void;
  /** Shows a one-time "how to get started" banner per key. */
  welcomeKey?: string;
  welcomeText?: string;
  /** Extra bottom padding so a fixed mobile bottom bar does not cover content. */
  reserveBottomBar?: boolean;
  children: React.ReactNode;
}> = ({ brand, brandSub, items, activeId, onSelect, user, headerActions, onHelp, onChangePassword, onSignOut, welcomeKey, welcomeText, reserveBottomBar, children }) => {
  const [drawer, setDrawer] = useState(false);
  const active = items.find((i) => i.id === activeId);
  const storageKey = welcomeKey ? `sms_guide_seen_${welcomeKey}` : null;
  const [showWelcome, setShowWelcome] = useState(() => {
    if (!storageKey || typeof window === "undefined") return false;
    try { return !localStorage.getItem(storageKey); } catch { return false; }
  });
  const dismissWelcome = () => {
    setShowWelcome(false);
    if (storageKey) try { localStorage.setItem(storageKey, "1"); } catch { /* storage unavailable */ }
  };

  useEffect(() => {
    if (!drawer) return;
    const onKey = (e: KeyboardEvent) => e.key === "Escape" && setDrawer(false);
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
  }, [drawer]);

  const select = (id: string) => {
    onSelect(id);
    setDrawer(false);
  };
  const common = { brand, brandSub, items, activeId, onSelect: select, user, onHelp: onHelp && (() => { setDrawer(false); onHelp(); }), onChangePassword: onChangePassword && (() => { setDrawer(false); onChangePassword(); }), onSignOut };

  return (
    <div className="min-h-screen bg-slate-50 text-slate-900 transition-colors dark:bg-slate-950 dark:text-slate-100">
      <aside className="fixed inset-y-0 left-0 z-40 hidden w-64 lg:block">
        <SidebarContents {...common} />
      </aside>

      {drawer && (
        <div className="fixed inset-0 z-50 lg:hidden" role="dialog" aria-modal="true" aria-label="Navigation">
          <div className="absolute inset-0 bg-ink-950/60 backdrop-blur-sm animate-fade-in" onClick={() => setDrawer(false)} />
          <div className="relative h-full w-72 max-w-[85%] shadow-2xl animate-slide-in">
            <SidebarContents {...common} />
            <button
              type="button"
              onClick={() => setDrawer(false)}
              aria-label="Close navigation"
              className="absolute right-2 top-3 flex h-10 w-10 items-center justify-center rounded-lg text-ink-300 hover:bg-white/10 hover:text-white cursor-pointer"
            >
              <X className="h-5 w-5" />
            </button>
          </div>
        </div>
      )}

      <div className="lg:pl-64">
        <header className="sticky top-0 z-30 flex h-14 items-center gap-3 border-b border-slate-200/80 bg-white/85 px-4 backdrop-blur-md dark:border-slate-800 dark:bg-slate-900/85 sm:px-6">
          <button
            type="button"
            onClick={() => setDrawer(true)}
            className="flex h-10 w-10 items-center justify-center rounded-lg text-slate-600 hover:bg-slate-100 dark:text-slate-300 dark:hover:bg-slate-800 lg:hidden cursor-pointer"
            aria-label="Open navigation"
          >
            <Menu className="h-5 w-5" />
          </button>
          <h1 className="min-w-0 flex-1 truncate text-lg font-semibold tracking-tight">{active?.label ?? brand}</h1>
          <div className="flex items-center gap-2">
            {headerActions}
            {onHelp && (
              <button
                type="button"
                onClick={onHelp}
                aria-label="Open the how-to guide"
                title="How to use this portal"
                className="flex h-9 w-9 items-center justify-center rounded-lg border border-slate-200 bg-white text-slate-600 shadow-sm transition hover:bg-slate-100 dark:border-slate-800 dark:bg-slate-900 dark:text-slate-300 dark:hover:bg-slate-800 cursor-pointer min-h-[44px] min-w-[44px] sm:min-h-[36px] sm:min-w-[36px]"
              >
                <HelpCircle className="h-4 w-4" />
              </button>
            )}
            <ThemeToggle />
          </div>
        </header>

        <main className={cn("mx-auto flex max-w-[1500px] flex-col gap-6 px-4 py-6 sm:px-6 lg:px-8", reserveBottomBar && "pb-24 lg:pb-8")}>
          {showWelcome && onHelp && (
            <div className="flex flex-wrap items-center gap-3 rounded-2xl border border-accent-300/60 bg-accent-300/15 px-4 py-3 dark:border-accent-500/30 dark:bg-accent-500/10">
              <Lightbulb className="h-5 w-5 flex-shrink-0 text-accent-600" />
              <p className="min-w-0 flex-1 text-sm text-slate-700 dark:text-slate-200">
                {welcomeText ?? "New here? The how-to guide walks you through what you can do in this portal."}
              </p>
              <Button size="sm" onClick={() => { dismissWelcome(); onHelp(); }}>Open the guide</Button>
              <Button size="sm" variant="ghost" onClick={dismissWelcome}>Dismiss</Button>
            </div>
          )}
          {children}
        </main>
      </div>
    </div>
  );
};

// ==========================================
// HOW-TO GUIDE DRAWER (data-driven)
// ==========================================
export interface GuideSection {
  title: string;
  summary?: string;
  /** Things to do, in order. */
  steps: string[];
  tips?: string[];
}
export interface GuideGroup {
  id: string;
  title: string;
  intro?: string;
  sections: GuideSection[];
}

export const HelpGuide: React.FC<{
  open: boolean;
  onClose: () => void;
  groups: GuideGroup[];
  /** Group to show first (for example the workspace the user is on). */
  activeGroupId?: string;
  title?: string;
}> = ({ open, onClose, groups, activeGroupId, title = "How to use this portal" }) => {
  const [groupId, setGroupId] = useState<string | undefined>(activeGroupId);
  const [openSection, setOpenSection] = useState<number>(0);

  useEffect(() => {
    if (open) {
      setGroupId(groups.some((g) => g.id === activeGroupId) ? activeGroupId : groups[0]?.id);
      setOpenSection(0);
    }
  }, [open, activeGroupId, groups]);

  useEffect(() => {
    if (!open) return;
    const onKey = (e: KeyboardEvent) => e.key === "Escape" && onClose();
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
  }, [open, onClose]);

  if (!open) return null;
  const group = groups.find((g) => g.id === groupId) ?? groups[0];

  return (
    <div className="fixed inset-0 z-[60]" role="dialog" aria-modal="true" aria-label={title}>
      <div className="absolute inset-0 bg-ink-950/50 backdrop-blur-sm animate-fade-in" onClick={onClose} />
      <section className="absolute right-0 top-0 flex h-full w-full max-w-xl flex-col bg-white shadow-2xl animate-slide-in-right dark:bg-slate-900">
        <div className="flex items-start justify-between gap-3 border-b border-slate-200 px-5 py-4 dark:border-slate-800">
          <div className="flex items-center gap-3">
            <span className="flex h-9 w-9 items-center justify-center rounded-xl bg-primary-50 text-primary-600 dark:bg-primary-950 dark:text-primary-300">
              <BookOpen className="h-5 w-5" />
            </span>
            <h2 className="text-lg font-semibold tracking-tight">{title}</h2>
          </div>
          <button type="button" onClick={onClose} aria-label="Close guide" className="flex h-10 w-10 items-center justify-center rounded-lg text-slate-500 hover:bg-slate-100 dark:hover:bg-slate-800 cursor-pointer">
            <X className="h-5 w-5" />
          </button>
        </div>

        {groups.length > 1 && (
          <div className="flex gap-2 overflow-x-auto border-b border-slate-200 px-5 py-3 dark:border-slate-800" role="tablist" aria-label="Guide topics">
            {groups.map((g) => (
              <button
                key={g.id}
                type="button"
                role="tab"
                aria-selected={g.id === group?.id}
                onClick={() => { setGroupId(g.id); setOpenSection(0); }}
                className={cn(
                  "whitespace-nowrap rounded-full px-3.5 py-1.5 text-sm font-medium transition cursor-pointer",
                  g.id === group?.id
                    ? "bg-primary-600 text-white"
                    : "bg-slate-100 text-slate-600 hover:bg-slate-200 dark:bg-slate-800 dark:text-slate-300 dark:hover:bg-slate-700"
                )}
              >
                {g.title}
              </button>
            ))}
          </div>
        )}

        <div className="flex-1 space-y-3 overflow-y-auto px-5 py-5">
          {group?.intro && <p className="text-sm leading-relaxed text-slate-600 dark:text-slate-300">{group.intro}</p>}
          {group?.sections.map((sec, i) => {
            const isOpen = openSection === i;
            return (
              <div key={sec.title} className="rounded-xl border border-slate-200 dark:border-slate-800">
                <button
                  type="button"
                  aria-expanded={isOpen}
                  onClick={() => setOpenSection(isOpen ? -1 : i)}
                  className="flex w-full items-center gap-2 px-4 py-3 text-left cursor-pointer"
                >
                  <ChevronRight className={cn("h-4 w-4 flex-shrink-0 text-slate-500 dark:text-slate-400 transition-transform", isOpen && "rotate-90")} />
                  <span className="flex-1 text-sm font-semibold">{sec.title}</span>
                </button>
                {isOpen && (
                  <div className="space-y-3 border-t border-slate-100 px-4 pb-4 pt-3 dark:border-slate-800">
                    {sec.summary && <p className="text-sm text-slate-600 dark:text-slate-300">{sec.summary}</p>}
                    <ol className="space-y-2">
                      {sec.steps.map((st, si) => (
                        <li key={si} className="flex gap-3 text-sm text-slate-700 dark:text-slate-200">
                          <span className="mt-0.5 flex h-5 w-5 flex-shrink-0 items-center justify-center rounded-full bg-primary-50 text-xs font-semibold text-primary-700 dark:bg-primary-950 dark:text-primary-300">{si + 1}</span>
                          <span className="leading-relaxed">{st}</span>
                        </li>
                      ))}
                    </ol>
                    {sec.tips && sec.tips.length > 0 && (
                      <ul className="space-y-1.5 rounded-lg bg-accent-300/15 p-3 dark:bg-accent-500/10">
                        {sec.tips.map((t, ti) => (
                          <li key={ti} className="flex gap-2 text-[13px] text-slate-700 dark:text-slate-200">
                            <Lightbulb className="mt-0.5 h-3.5 w-3.5 flex-shrink-0 text-accent-600" />
                            <span>{t}</span>
                          </li>
                        ))}
                      </ul>
                    )}
                  </div>
                )}
              </div>
            );
          })}
        </div>
      </section>
    </div>
  );
};
