import React, { useState } from "react";
import { Card, Badge, Button, ResponsiveDataView, useToast, formatMoney } from "@sms/ui";
import {
  Trash2,
  AlertTriangle,
  AlertCircle,
} from "lucide-react";
import {
  useWaitlist,
  useJoinWaitlistMutation,
  useLeaveWaitlistMutation,
  getApiErrorMessage,
} from "@sms/api-client";
import type { StudentProfile, CourseSection } from "../types/student";

interface CourseRegistrationPageProps {
  student: StudentProfile;
  enrolledSections: CourseSection[];
  availableSections: CourseSection[];
  selectedForRegistration: string[];
  onToggleSectionSelection: (sectionId: string, selected: boolean) => void;
  onRegisterCourses: () => void;
  onDropCourse: (sectionId: string) => void;
}

export const CourseRegistrationPage: React.FC<CourseRegistrationPageProps> = ({
  student,
  enrolledSections,
  availableSections,
  selectedForRegistration,
  onToggleSectionSelection,
  onRegisterCourses,
  onDropCourse,
}) => {
  const { toast } = useToast();
  const [activeTab, setActiveTab] = useState<"catalog" | "timetable">("catalog");
  const waitlist = useWaitlist();
  const joinWaitlist = useJoinWaitlistMutation();
  const leaveWaitlist = useLeaveWaitlistMutation();
  const queued = new Map((waitlist.data ?? []).map((w) => [w.courseSectionId, w]));

  const waitlistAction = async (fn: () => Promise<unknown>, ok: string) => {
    try {
      await fn();
      toast.success(ok);
    } catch (e) {
      toast.error(getApiErrorMessage(e));
    }
  };

  const currentEnrolledCredits = enrolledSections.reduce((acc, curr) => acc + curr.credits, 0);
  const selectedCredits = availableSections
    .filter((s) => selectedForRegistration.includes(s.id))
    .reduce((acc, curr) => acc + curr.credits, 0);
  const totalProjectedCredits = currentEnrolledCredits + selectedCredits;
  const maxCreditLimit = 18;
  const isOverCreditLimit = totalProjectedCredits > maxCreditLimit;
  const dynamicTuitionImpact = selectedCredits * 350.0;

  // Timetable Clash Detection
  const hasScheduleClash = (sec: CourseSection): boolean => {
    return enrolledSections.some((enrolled) => {
      if (enrolled.id === sec.id) return false;
      return enrolled.schedule === sec.schedule;
    });
  };

  const handleRegisterClick = () => {
    if (student.hasActiveFinancialHold) {
      toast.error("Registration Blocked: Active financial clearance hold detected.");
      return;
    }
    if (student.hasActiveAcademicHold) {
      toast.error("Registration Blocked: Active academic probation hold detected.");
      return;
    }
    if (isOverCreditLimit) {
      toast.error(`Credit Limit Exceeded: Total ${totalProjectedCredits} exceeds the ${maxCreditLimit} max limit.`);
      return;
    }
    onRegisterCourses();
  };

  return (
    <div className="space-y-6 animate-in fade-in duration-200">
      {(waitlist.data?.length ?? 0) > 0 && (
        <Card title="My waitlists" subtitle="When a seat opens it is held for you for 24 hours. Select the section below and register to claim it.">
          <ul className="divide-y divide-slate-100 dark:divide-slate-800">
            {waitlist.data!.map((w) => (
              <li key={w.id} className="flex items-center justify-between py-2 text-sm">
                <span>{w.courseCode}-{w.sectionNumber} — {w.courseTitle}</span>
                <span className="flex items-center gap-3">
                  {w.status === "Offered" ? (
                    <Badge variant="success">Seat held until {new Date(w.offerExpiresAtUtc!).toLocaleString()}</Badge>
                  ) : (
                    <Badge variant="warning">Position {w.position}</Badge>
                  )}
                  <Button size="sm" variant="outline" onClick={() => waitlistAction(() => leaveWaitlist.mutateAsync(w.id), "Left the waitlist.")}>Leave</Button>
                </span>
              </li>
            ))}
          </ul>
        </Card>
      )}
      {/* Financial Hold Barrier Alert */}
      {student.hasActiveFinancialHold && (
        <div className="rounded-xl border border-rose-300 bg-rose-50 p-4 flex items-start gap-3 dark:border-rose-900/60 dark:bg-rose-950/40">
          <AlertTriangle className="h-5 w-5 text-rose-600 dark:text-rose-400 flex-shrink-0 mt-0.5" />
          <div>
            <h4 className="text-sm font-bold text-rose-900 dark:text-rose-200">Registration System Locked</h4>
            <p className="text-xs text-rose-700 dark:text-rose-300 mt-0.5">
              Course registration and Add/Drop actions are currently disabled due to an outstanding tuition balance of $
              {student.outstandingBalance.toFixed(2)}. Please settle payments to restore registration privileges.
            </p>
          </div>
        </div>
      )}

      {/* Credit Load & Tariff Preview Panel */}
      <div className="rounded-2xl border border-primary-200 bg-primary-50/80 p-5 shadow-sm space-y-4 dark:border-primary-900/60 dark:bg-primary-950/40">
        <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-4">
          <div>
            <div className="flex items-center gap-2">
              <span className="flex h-2 w-2 rounded-full bg-emerald-500 animate-ping" />
              <h3 className="text-sm font-bold text-primary-950 dark:text-primary-200">
                Interactive Registration & Real-Time Tuition Engine
              </h3>
            </div>
            <p className="text-xs text-primary-800 dark:text-primary-300 mt-0.5">
              Tuition is billed per credit at your program's rate when you register. The server checks holds, prerequisites,
              seats, schedule conflicts and your credit limit.
            </p>
          </div>

          <Button
            variant="primary"
            disabled={
              selectedForRegistration.length === 0 ||
              student.hasActiveFinancialHold ||
              student.hasActiveAcademicHold ||
              isOverCreditLimit
            }
            onClick={handleRegisterClick}
            className="w-full sm:w-auto"
          >
            Confirm Enrollment ({selectedForRegistration.length} Courses)
          </Button>
        </div>

        {/* Credit Progress Bar */}
        <div className="space-y-1.5 border-t border-primary-200/60 dark:border-primary-800/60 pt-3">
          <div className="flex flex-wrap justify-between text-xs font-semibold gap-2">
            <span className="text-primary-950 dark:text-primary-200">
              Semester Credit Load:{" "}
              <span className="font-mono tabular-nums">{totalProjectedCredits}</span> / {maxCreditLimit} Credits
              {selectedCredits > 0 && (
                <span className="ml-2 font-normal text-primary-700 dark:text-primary-300">
                  ({currentEnrolledCredits} Enrolled + {selectedCredits} Selected)
                </span>
              )}
            </span>
            <span
              className={
                isOverCreditLimit
                  ? "text-rose-600 dark:text-rose-400 font-bold font-mono tabular-nums"
                  : "text-emerald-700 dark:text-emerald-400 font-bold font-mono tabular-nums"
              }
            >
              Tuition Impact: +{formatMoney(dynamicTuitionImpact)}
            </span>
          </div>

          <div className="w-full bg-primary-200/60 dark:bg-primary-900/60 rounded-full h-2.5 overflow-hidden">
            <div
              className={`h-2.5 rounded-full transition-all duration-300 ${
                isOverCreditLimit ? "bg-rose-500" : "bg-primary-600 dark:bg-primary-500"
              }`}
              style={{ width: `${Math.min(100, (totalProjectedCredits / maxCreditLimit) * 100)}%` }}
            />
          </div>

          {isOverCreditLimit && (
            <p className="text-xs text-rose-600 dark:text-rose-400 font-medium flex items-center gap-1 mt-1">
              <AlertCircle className="h-3.5 w-3.5 flex-shrink-0" />
              Maximum credit load limit exceeded ({totalProjectedCredits} &gt; {maxCreditLimit}). Please deselect sections or submit an Overload Petition to the Dean.
            </p>
          )}
        </div>
      </div>

      {/* Tabs: Course Catalog vs Visual Timetable */}
      <div className="flex border-b border-slate-200 dark:border-slate-800 gap-6">
        <button
          onClick={() => setActiveTab("catalog")}
          className={`py-3 text-sm font-semibold border-b-2 transition cursor-pointer ${
            activeTab === "catalog"
              ? "border-primary-600 text-primary-600 dark:text-primary-400"
              : "border-transparent text-slate-500 hover:text-slate-800 dark:text-slate-400 dark:hover:text-slate-200"
          }`}
        >
          Course Catalog & Available Sections
        </button>
        <button
          onClick={() => setActiveTab("timetable")}
          className={`py-3 text-sm font-semibold border-b-2 transition cursor-pointer ${
            activeTab === "timetable"
              ? "border-primary-600 text-primary-600 dark:text-primary-400"
              : "border-transparent text-slate-500 hover:text-slate-800 dark:text-slate-400 dark:hover:text-slate-200"
          }`}
        >
          Weekly Timetable Conflict Checker ({enrolledSections.length} Enrolled)
        </button>
      </div>

      {activeTab === "catalog" ? (
        <div className="space-y-6">
          {/* Currently Enrolled Courses */}
          <Card
            title="Current Active Enrollments"
            subtitle="Dropping a course automatically recalculates and credits your tuition ledger."
          >
            <ResponsiveDataView
              data={enrolledSections as unknown as Record<string, unknown>[]}
              columns={[
                {
                  header: "Course Code",
                  accessorKey: "courseCode",
                  cell: (row) => (
                    <span className="font-bold text-slate-900 dark:text-white">
                      {String(row.courseCode)}
                    </span>
                  ),
                },
                {
                  header: "Title",
                  accessorKey: "courseTitle",
                  cell: (row) => (
                    <span className="font-medium text-slate-800 dark:text-slate-200">
                      {String(row.courseTitle)}
                    </span>
                  ),
                },
                {
                  header: "Credits",
                  accessorKey: "credits",
                  cell: (row) => (
                    <Badge variant="neutral">{String(row.credits)} Cr</Badge>
                  ),
                },
                {
                  header: "Schedule",
                  accessorKey: "schedule",
                  cell: (row) => (
                    <span className="text-xs text-slate-600 dark:text-slate-400 font-mono">
                      {String(row.schedule)}
                    </span>
                  ),
                },
                {
                  header: "Room",
                  accessorKey: "room",
                  cell: (row) => (
                    <span className="text-xs text-slate-600 dark:text-slate-400">
                      {String(row.room)}
                    </span>
                  ),
                },
                {
                  header: "Instructor",
                  accessorKey: "instructorName",
                  cell: (row) => (
                    <span className="text-xs text-slate-700 dark:text-slate-300">
                      {String(row.instructorName)}
                    </span>
                  ),
                },
                {
                  header: "Actions",
                  cell: (row) => (
                    <Button
                      variant="danger"
                      size="sm"
                      disabled={student.hasActiveFinancialHold || student.hasActiveAcademicHold}
                      onClick={() => onDropCourse(String(row.enrollmentId))}
                    >
                      <Trash2 className="mr-1 h-3.5 w-3.5" /> Drop
                    </Button>
                  ),
                },
              ]}
              emptyMessage="No courses registered for this semester yet."
            />
          </Card>

          {/* Available Course Catalog for Registration */}
          <Card
            title="Available Course Sections"
            subtitle="Select eligible sections to register. Timetable clash detection active."
          >
            <ResponsiveDataView
              data={availableSections as unknown as Record<string, unknown>[]}
              columns={[
                {
                  header: "Select",
                  cell: (row) => {
                    const sec = row as unknown as CourseSection;
                    const isAlreadyEnrolled = enrolledSections.some((e) => e.id === sec.id);
                    const isSelected = selectedForRegistration.includes(sec.id);
                    const isClashing = !isAlreadyEnrolled && hasScheduleClash(sec);
                    const isDisabled =
                      isAlreadyEnrolled ||
                      !sec.isEligible ||
                      isClashing ||
                      student.hasActiveFinancialHold ||
                      student.hasActiveAcademicHold;

                    return (
                      <div className="flex items-center justify-center">
                        <input
                          type="checkbox"
                          disabled={isDisabled}
                          checked={isSelected}
                          onChange={(e) => onToggleSectionSelection(sec.id, e.target.checked)}
                          className="h-5 w-5 sm:h-4 sm:w-4 rounded border-slate-300 text-primary-600 focus:ring-primary-500 disabled:opacity-40 cursor-pointer min-h-[24px] min-w-[24px] sm:min-h-0 sm:min-w-0"
                          aria-label={`Select ${sec.courseCode}`}
                        />
                      </div>
                    );
                  },
                },
                {
                  header: "Course Code",
                  accessorKey: "courseCode",
                  cell: (row) => (
                    <span className="font-bold text-slate-900 dark:text-white">
                      {String(row.courseCode)}
                    </span>
                  ),
                },
                {
                  header: "Title",
                  accessorKey: "courseTitle",
                  cell: (row) => (
                    <div>
                      <p className="font-medium text-slate-800 dark:text-slate-200">
                        {String(row.courseTitle)}
                      </p>
                      <p className="text-xs text-slate-500 dark:text-slate-400">
                        {String(row.instructorName)} &bull; {String(row.room)}
                      </p>
                    </div>
                  ),
                },
                {
                  header: "Credits",
                  accessorKey: "credits",
                  cell: (row) => (
                    <span className="font-semibold text-slate-800 dark:text-slate-200 font-mono tabular-nums">
                      {String(row.credits)} Cr
                    </span>
                  ),
                },
                {
                  header: "Schedule",
                  accessorKey: "schedule",
                  cell: (row) => (
                    <span className="text-xs text-slate-600 dark:text-slate-300 font-mono">
                      {String(row.schedule)}
                    </span>
                  ),
                },
                {
                  header: "Seats",
                  accessorKey: "availableSeats",
                  cell: (row) => {
                    const seats = Number(row.availableSeats);
                    return (
                      <span
                        className={`text-xs font-semibold font-mono tabular-nums ${
                          seats < 5 ? "text-amber-700 dark:text-amber-400" : "text-emerald-700 dark:text-emerald-400"
                        }`}
                      >
                        {seats} left
                      </span>
                    );
                  },
                },
                {
                  header: "Prerequisites",
                  accessorKey: "prerequisite",
                  cell: (row) => (
                    <Badge variant="neutral">{String(row.prerequisite)}</Badge>
                  ),
                },
                {
                  header: "Status",
                  cell: (row) => {
                    const sec = row as unknown as CourseSection;
                    const isAlreadyEnrolled = enrolledSections.some((e) => e.id === sec.id);
                    const isClashing = !isAlreadyEnrolled && hasScheduleClash(sec);

                    if (isAlreadyEnrolled) return <Badge variant="success">Enrolled</Badge>;
                    if (isClashing) return <Badge variant="danger">Clash</Badge>;
                    if (sec.availableSeats <= 0) {
                      const entry = queued.get(sec.id);
                      if (entry)
                        return (
                          <div className="flex items-center gap-2">
                            <Badge variant="warning">Waitlist #{entry.position}</Badge>
                            <Button size="sm" variant="outline" onClick={() => waitlistAction(() => leaveWaitlist.mutateAsync(entry.id), "Left the waitlist.")}>Leave</Button>
                          </div>
                        );
                      return (
                        <div className="flex items-center gap-2">
                          <Badge variant="neutral">Full</Badge>
                          <Button size="sm" variant="outline" onClick={() => waitlistAction(() => joinWaitlist.mutateAsync(sec.id), "Added to the waitlist.")}>Join waitlist</Button>
                        </div>
                      );
                    }
                    if (queued.get(sec.id)?.status === "Offered") return <Badge variant="success">Seat held for you</Badge>;
                    if (!sec.isEligible) return <Badge variant="danger">Not eligible</Badge>;
                    return <Badge variant="info">Eligible</Badge>;
                  },
                },
              ]}
              searchPlaceholder="Search courses by code, title, or instructor..."
            />
          </Card>
        </div>
      ) : (
        /* Visual Timetable Grid */
        <Card
          title="Weekly Timetable Grid"
          subtitle="Visualize section time slots and verify that no schedule conflicts exist"
        >
          <div className="grid grid-cols-1 md:grid-cols-5 gap-4">
            {["Monday", "Tuesday", "Wednesday", "Thursday", "Friday"].map((day) => {
              const daySections = enrolledSections.filter((s) => s.schedule.includes(day.slice(0, 3)));
              return (
                <div
                  key={day}
                  className="rounded-xl border border-slate-200 dark:border-slate-800 bg-slate-50/50 dark:bg-slate-900/40 p-4 space-y-3"
                >
                  <h4 className="text-xs font-bold text-slate-700 dark:text-slate-300 pb-2 border-b border-slate-200 dark:border-slate-800">
                    {day}
                  </h4>
                  {daySections.length === 0 ? (
                    <p className="text-xs text-slate-500 dark:text-slate-400 py-6 text-center">No classes</p>
                  ) : (
                    daySections.map((sec) => (
                      <div
                        key={sec.id}
                        className="rounded-lg border border-primary-200 bg-primary-50 p-3 shadow-xs dark:border-primary-900/60 dark:bg-primary-950/50"
                      >
                        <span className="font-bold text-xs text-primary-900 dark:text-primary-200">
                          {sec.courseCode}
                        </span>
                        <p className="text-xs font-medium text-slate-800 dark:text-slate-300 mt-0.5 line-clamp-1">
                          {sec.courseTitle}
                        </p>
                        <p className="text-[11px] text-slate-500 dark:text-slate-400 mt-1 font-mono">
                          {sec.schedule.split(" ").slice(-3).join(" ")}
                        </p>
                        <span className="text-[10px] text-slate-500 dark:text-slate-400 block mt-0.5">{sec.room}</span>
                      </div>
                    ))
                  )}
                </div>
              );
            })}
          </div>
        </Card>
      )}
    </div>
  );
};
