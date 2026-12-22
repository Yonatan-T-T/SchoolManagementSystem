# K-12 mode: design for approval

Status: **approved 2026-12-22.** All five phases are built: A (mode switch), B (classes), C (marks, report cards, promotion), D (monthly fees) and E (sign-in without email).

## 1. Summary

The system today runs a university: students register for courses, earn credits, get letter grades and a GPA, and pay per credit. K-12 mode lets the same system run a school from kindergarten to Grade 12, where pupils are placed in a class (such as "Grade 7 A"), every pupil in the class takes the same subjects, results are marks out of 100 on a report card each semester, and at the end of the year each pupil is promoted or repeats the grade.

Each installation runs **one** mode, chosen when the school is set up. A university install works exactly as it does today.

The plan reuses most of what exists (calendar, subjects, teachers, attendance, coursework, online exams, discipline, messaging, guardians, finance) and adds five things: **classes**, **report cards**, **promotion**, **monthly fees**, and **sign-in without email** for pupils and guardians.

## 2. Decisions already made

| Question | Decision |
| --- | --- |
| Mode per install | One mode per install, set at setup |
| Grades | KG to Grade 12 (a school can use only some of them) |
| School year | Two semesters, a report card at the end of each, and a year result |
| Who signs in | Guardians always. Pupils from a grade the school chooses (for example Grade 7), using their student ID |
| Fees | A fixed monthly fee per grade, plus a registration fee once a year |
| Currency, language | ETB, English |

## 3. What each part of the system becomes

| Today (university) | In K-12 mode | Notes |
| --- | --- | --- |
| Program (e.g. BSc Computer Science) | **Grade** (KG 1 to Grade 12) | Each grade is stored as a program, so fees, admissions and reports keep working |
| Course (CS101, 3 credits) | **Subject for a grade** (Grade 7 Mathematics) | Credits are replaced by periods per week |
| Semester | **Semester** | Registration and add/drop dates are not used |
| Course section | **Subject class** (Grade 7 A, Mathematics, Mr. Bekele) | Created automatically for each class |
| *(nothing)* | **Class** (Grade 7 A, with a homeroom teacher) | New |
| Self-registration, waitlist, add/drop | **Class placement** by the registrar | Placing a pupil in a class enrols them in all of that grade's subjects |
| Letter grade, grade points, GPA | **Mark out of 100** per subject, semester average, rank in class | New grading rules for K-12; university grading unchanged |
| Transcript | **Report card** each semester, plus a year report | New document |
| Degree audit, graduation | **Promotion** at year end: promoted, promoted on condition, or repeats. Grade 12 completes school | New |
| Per-credit tuition | **Monthly fee per grade** plus yearly registration fee | New fee type; instalments, waivers and late penalties stay |
| Student signs in with email | Pupils (from the chosen grade) sign in with **student ID**; guardians with **email or phone number** | New |
| Attendance per class session | **Daily register** by the homeroom teacher, and optionally per subject; guardians are notified of absences | Uses the existing attendance records; each class gets a "homeroom" register alongside its subject classes |

**Unchanged and available in both modes:** academic calendar, teacher workspace, coursework and assignments, online exams, attendance, discipline, messaging, notifications, guardian access, admissions, signed documents and verification, cashier desk, finance reports, audit log, 2FA for staff.

**Hidden in K-12 mode:** course registration, waitlist, credit overload, add/drop, degree audit, graduation desk, transfer credit, advising, course evaluations. Their pages disappear from the menus and the server refuses their requests.

## 4. Roles

The roles stay the same, so all permission rules keep working. Only their names on screen change:

| Role | Shown in K-12 mode as |
| --- | --- |
| AcademicVP | Director |
| Dean | Principal |
| DepartmentHead | Vice principal |
| Teacher | Teacher (a teacher can also be a class's homeroom teacher) |
| Registrar, Secretary, Cashier, FinanceOfficer, FinanceDirector, SuperAdmin | Unchanged |
| Student | Pupil |
| Guardian | Parent / guardian |

## 5. The new pieces in more detail

### Classes and placement

- The registrar creates the classes for the year (Grade 7 A, Grade 7 B…), each with a homeroom teacher and a room.
- Each grade has a list of subjects with periods per week (the curriculum). When a class is created, the system creates one subject class per subject and the registrar assigns the subject teachers.
- Placing a pupil in a class enrols them in every subject class of that class for both semesters. Moving a pupil to another class moves their enrolments, and their marks so far go with them.
- The existing timetable fields (days, start and end time, room) are used for each subject class, and teacher double-booking is still checked.

### Marks and report cards

- Each subject's mark is out of 100, made up of assessments the school sets up (see question Q1). Teachers enter marks as they do today; a teacher submits the term's marks, and changes after submission go through the existing grade-change approval.
- At the end of a semester, the homeroom teacher adds conduct and a comment for each pupil, and the system works out the **average**, the **rank in class** (if the school wants it), and the **days absent**.
- The principal approves the class's results, then the **report card** can be printed or viewed by the guardian (and the pupil, if they sign in). Report cards are signed and can be checked on the existing verification page, like transcripts.
- Kindergarten uses descriptive results instead of marks (see Q4).

### Promotion

- After the second semester, the system proposes a result for each pupil from the year average and the school's rules (pass mark, Q3): promoted, or repeats the grade.
- The homeroom teacher reviews the list, the principal approves it, and the pupils are moved to the next grade for the new year. Grade 12 pupils are marked as having completed school.
- Nothing happens automatically without the principal's approval.

### Monthly fees

- Each grade has a monthly fee and a yearly registration fee for the school year, set by the finance office.
- The finance office generates the month's bills (or the system does it on a set day each month). Each bill has a due date, and the existing late penalty, waivers (for example a sibling discount), cashier payments, deposit slips and receipts apply.
- Outstanding balances still create a financial hold. What a hold blocks in a school is a choice for the school (Q6).

### Signing in without email

- Pupils, from the chosen grade up, sign in with their **student ID** and a password the school gives them. Their 2FA is optional, as today.
- Guardians sign in with **email or phone number**. When the registrar adds a guardian, the system prints a sign-in slip with a one-time password that must be changed at first sign-in.
- If a pupil or guardian forgets their password, the school resets it (no email needed). Email reset still works for those who have an email.

## 6. Open questions, with suggested answers

These do not change how the system is built, so I will use the suggested answer unless you say otherwise. Most become a setting the school can change.

| # | Question | Suggested answer |
| --- | --- | --- |
| Q1 | How is a subject's mark made up? | The school sets a template, for example tests 20, assignments 10, mid-semester exam 20, final exam 50 (total 100). Teachers can adjust it per subject before marks are entered |
| Q2 | Does the report card show rank in class? | Yes, as a setting the school can turn off |
| Q3 | What is needed to be promoted? | Year average of at least 50. Decided by the principal, so exceptions are possible |
| Q4 | How is kindergarten assessed? | Descriptive results (Excellent, Very good, Good, Needs improvement) per learning area, no marks or rank |
| Q5 | Should dates on report cards and documents also show the Ethiopian calendar? | Yes, both calendars on printed documents (for example "Sene 30, 2018 E.C. / 7 July 2026"); screens stay Gregorian |
| Q6 | What does an unpaid balance (financial hold) block? | Nothing automatically; it is shown to the finance office and the guardian. The school can switch on "hold the report card until the balance is paid" |
| Q7 | From which grade do pupils get their own sign-in? | Grade 7, as a setting |
| Q8 | Sibling discount? | Done with the existing waivers; no automatic rule for now |
| Q9 | National exams (Grade 6, 8 and 12)? | Not in this work. Later, the school can record registration numbers and results |

## 7. Plan

Each phase is shown to you, tested, and approved before the next one starts. A university install keeps working after every phase.

| Phase | What you get | Size |
| --- | --- | --- |
| **A. Mode switch** | The setting, renamed roles, hidden university-only pages and requests, a K-12 demo school for testing | Small |
| **B. Classes** | Grades, subjects per grade, classes, homeroom teachers, placing pupils in classes, daily register | Medium |
| **C. Marks, report cards, promotion** | Assessment templates, mark entry, semester results, report cards, year-end promotion | Large |
| **D. Monthly fees** | Monthly fee per grade, monthly bills, registration fee | Medium |
| **E. Sign-in without email** | Pupil sign-in by student ID, guardian sign-in by phone, printed sign-in slips, school-side password reset | Medium |

Suggested order: A, B, C first (they make the system usable for a school), then D and E. E can move earlier if guardians without email are common at the first school.

## 8. Technical notes (for developers)

- **Mode setting.** A single-row `InstitutionSettings` table (mode, pupil sign-in grade, pass mark, show rank, report-card hold, calendars). Its first value comes from `Institution__Mode` (default `University`). The mode cannot be changed once students exist, because existing grades would change meaning. `GET /api/institution` returns the mode and labels for the portals.
- **One gate, not scattered checks.** University-only requests get a marker interface (`IUniversityOnly`), K-12-only ones `IK12Only`. A MediatR behaviour, like `SingleCurrencyBehavior`, refuses them in the other mode with a clear "not available in this school's setup" response. The portals hide the matching menu items from the `/api/institution` answer.
- **Grade levels as programs.** `Program` gains `Kind` (Degree, GradeLevel), `GradeOrder` (KG 1 = −2 … Grade 12 = 12) and `Stage` (Kindergarten, Primary, Middle, Secondary). `Student.ProgramId` then means "current grade", which keeps the 53 existing uses of `ProgramId` (fees, admissions, reports) working.
- **New entities.** `ClassGroup` (year, grade, name, homeroom teacher, room); `ClassGroupMember` (pupil, class, dates); `GradeSubject` (grade, course, periods per week); `AssessmentComponent` (subject class, name, max) and `AssessmentScore` (enrolment, component, score); `TermResult` (pupil, semester: average, rank, days absent, conduct, comment, approval); `YearResult` (pupil, year: average, decision, approval).
- **Grading.** `GradeRecord.FinalScore` stays the per-subject total. The current 40/60 limits, letter scale and grade points are moved behind a grading strategy chosen by mode; the university strategy is the existing code, unchanged. K-12 records leave letter and points empty, and GPA updates are skipped.
- **Built in phase B (differences from the plan above).**
  - The daily register is its own table (`DailyAttendanceRecords`, one mark per pupil per day), not a "homeroom" subject class. A homeroom section would have shown up in gradebooks, marks and teaching loads. Subject teachers still take lesson attendance with the existing records.
  - Subject classes are `CourseSection` rows with a `ClassGroupId`, numbered after the class ("7A"). A subject's course code is the grade code plus a short code ("G07-MATH"). Its credits hold the periods per week, so teaching-load reports count periods.
  - Placing a pupil enrols them in every subject class for the semesters that have not ended, the same way course registration does (an enrolment, a grade record and a seat), but with no tuition. In K-12 mode, the pupil's "my subjects" lists show the current semester only.
  - A first placement counts from the start of the school year, so the register can be filled in for days before the registrar placed the pupil. A move starts on the day of the move, and the enrolments and marks of the semesters still running go with the pupil.
  - School years are set up with both semesters at once (`POST /api/classes/years`), and one semester is current school-wide. The university calendar command is unchanged.
  - Lesson absences now notify guardians too, in K-12 mode only.
- **Built in phase C (differences from the plan above).**
  - Assessments belong to a subject and a semester (`AssessmentComponent`: course, semester, name, out of), not to one subject class. Every class of a grade uses the same assessments that semester, so a pupil who moves class keeps them, and their marks (`AssessmentScore`, per grade record) go with them. The first time a subject is opened the school template is used (Tests 20, Assignments 10, Mid-semester exam 20, Final exam 50); the subject's teacher can change it, adding up to 100, until the first mark is entered.
  - There is no separate grading strategy class. `GradeRecord.SetSchoolMark` stores the total out of 100 with an empty letter and 0 points; `SetDescriptor` stores the kindergarten description (Excellent, Very good, Good, Needs improvement). The university's 40/60 commands (grade entry, submit, grade-change request) and the registrar's "publish semester grades" are behind a new university-only feature, `LetterGrades`, so a school cannot reach them.
  - The principal's approval of a class's results is what posts the marks (pupils and guardians then see them). It runs none of the university posting: no GPA, credits or academic standing. A mark change after submission is a normal grade-change request carrying the proposed assessment marks (`ProposedMarksJson`); the registrar approves it as today, and an approved result's average and ranks are worked out again.
  - `ResultSheet` holds the state of a class's semester results and of its promotion list (with the homeroom teacher, with the principal, approved; the principal's note when sent back). `TermResult` stores the approved average, rank (ties share a rank), days absent (from the daily register, counted per pupil), conduct (A to D) and comment. `YearResult` stores the year average (mean of the approved semester averages), the proposed and final decision (promoted, promoted on condition, repeats, completed school) and the grade moved to.
  - Approving the promotion list moves promoted pupils to the next grade at once (`Student.ProgramId`); they then appear as unplaced in the new year's classes of that grade. Grade 12 pupils who complete school are marked graduated with the year's end date. Pupils who repeat stay in their grade.
  - Report cards are signed documents (`DocumentType.ReportCard`, codes starting "RC-"). Every mark is part of the signed facts, so a corrected mark gives a new code; the verification page shows the average, rank and other facts but not the marks. Dates are printed in both calendars when `ShowEthiopianCalendar` is on ("Sene 30, 2018 E.C. / 7 July 2026"). With `HoldReportCardForUnpaidFees` on, pupils and guardians with an unpaid balance see a message instead of the card; staff always see it.
  - The report-card hold also covers the family's marks view and the averages in the report-card list, so held results do not show another way.
  - School figures (the management dashboard's pass rates and failure warnings, the grade report) count a subject as passed at the pass mark, since a school has no letter grades. The grade report shows marks by subject class instead of letter counts.
  - Known limit: approving promotion moves pupils to the next grade at once, even before the last semester ends. Until the new year starts, the old grade shows no pupils and a promoted pupil cannot be moved between the old grade's classes. Phase D's per-grade monthly fees must bill by the pupil's class for the month, not by the current grade.
  - In passing: the pupil's marks view (`GetStudentGradesQuery`) listed each course as its own semester block, because it grouped untracked semester objects. It now groups by semester id. This affected universities too (semester GPA was shown per course).
- **Fees.** `FeeStructure` gains `Basis` (PerCredit, Monthly) and `MonthlyFee`; invoice generation (`FinanceCommandHandlers.cs`, the per-credit loop) gets a monthly branch. Invoices for a month reuse `StudentInvoice` with a `BillingMonth`.
- **Built in phase D (differences from the plan above).**
  - Monthly billing is its own K-12-only feature (`MonthlyBilling`) with its own requests (`Features/SchoolFees`), not a branch in the per-credit loop. The per-credit fee setup and semester invoices stay university-only (`PerCreditBilling`).
  - `FeeStructure` has `Basis` (existing rows are `PerCredit`) and `MonthlyFee`. A grade's fee is set per school year: monthly fee, registration fee for the year, and late-fee percentage. Billing uses exactly that year's fee; it never falls back to another year's tariff.
  - A month's bill is a `StudentInvoice` with `BillingMonth` (first day of the month) and `BillingProgramId` (the grade billed). A unique index on pupil and month means a month can be generated again safely: only pupils not yet billed get a bill.
  - The grade billed comes from the pupil's class that month, not `Student.ProgramId`, so a pupil promoted early is still billed their class's grade. Pupils not in a class that month, or admitted after the month, are not billed (a first placement counts from the start of the year, so the admission date is checked too). Grades with no fee set are named in the result, and their pupils are skipped.
  - The registration fee goes on the pupil's first bill of the school year, so a pupil who joins during the year pays it too. Bills are due on the 10th unless the finance office picks another date. Guardians are notified of each bill and of each late fee.
  - There was no late penalty in the code before, only the stored percentage. "Add late fees" now adds one late fee per monthly bill still unpaid after its due date (the percentage of what is unpaid), debits the account and writes a ledger entry.
  - Holds in a school follow what is **past due**, not the whole balance, both when placed (`EvaluateFinancialHoldsCommand`, also run hourly) and when lifted after a payment or waiver. A bill that is not due yet never puts a pupil on hold. In a school a hold no longer blocks online exams; it blocks only the report card, if the school turns that on.
  - Waivers now come off the invoices as a discount line (the chosen bill first, then the oldest open ones of that semester), so a bill's status and the revenue report's "waived" figure include them; a bill waived in full is settled. Before, a waiver only credited the account. This applies to universities too.
  - Bills follow calendar months. A month is billed when at least half of it is inside the school year, so a year from 14 September to 2 July has 10 bills (September to June).
  - Automatic billing on a set day each month was not built: the finance office presses "Generate bills" for the month. It can be added later on top of the same command.
  - In passing: the revenue report ignored the semester filter; it now applies it. The families' billing page listed made-up charge names ("Undergraduate Tuition", "Engineering & Computing Laboratory Fee") for every invoice; it now lists each invoice's real charges.
- **Sign-in.** `User` gains an optional unique `Username` (student ID or phone) and `Email` becomes optional for pupils and guardians only; login accepts either. About 44 places read `User.Email` and need checking for a missing email (2FA setup, notifications, reset links). Staff accounts still require email.
- **Built in phase E (differences from the plan above).**
  - `User.Username` holds a guardian's phone number in one form (`+2519...`). Pupils do not get a username: they sign in with `Students.StudentIdNumber`, so there is only one place a student ID lives. `Email` is optional at the database level; the staff and university forms still require it, and a university admission without email is refused.
  - One sign-in box takes an email, a student ID or a phone number (`SignInNames`): with "@" it is an email, with letters a student ID (any case), otherwise a phone number in any common format ("0911 22 33 44", "+251-911-223344", "911223344"). The login request field is now `login`; `email` still works for older clients.
  - The school office's tools are a K-12-only feature (`SchoolSignIn`, `Features/SchoolAccounts`, `api/school-accounts`, for the registrar): a class's pupils with their sign-in status and guardians, adding and removing a guardian, and sign-in slips.
  - A sign-in slip has a one-time password of 10 easy-to-read characters (no 0/O, 1/I/L), printed as two groups. It is stored only as a hash, valid for 14 days, and shown only in the reply that makes it; replies from `api/auth` and `api/school-accounts` are never kept by the idempotency store, and the slips reply is sent with `Cache-Control: no-store`. Making a slip replaces the old password and signs the person out on every device. So the same button is the forgotten-password reset.
  - Signing in with the one-time password gives no session at all: the reply only says a new password is needed (`requiresPasswordChange`). The person then chooses their own password (`POST /api/auth/first-sign-in`, at least 12 characters) and signs in with it. A used or expired slip no longer works.
  - The office can make slips only for accounts that are pupils or guardians and nothing else, so it cannot take over a staff account. A reset keeps a person's 2FA if they set it up.
  - Adding a guardian whose phone or email already belongs to a guardian (a brother's or sister's parent) links the pupil to that account: no new account and no slip. A phone or email that belongs to a pupil or staff account is refused.
  - Pupils below the sign-in grade are refused at sign-in, after the password is checked, with a message that a guardian signs in for them. Raising the grade also ends their sessions at the next token refresh.
  - A pupil can be admitted without email or password; the office prints their slip.
  - Known limits: the class list shows only pupils placed in a class; an unplaced pupil's slip is made from the student record only through the API for now. Student IDs are numbered in order, so someone on the school network could guess them and lock pupils out for 15 minutes with five wrong passwords each. The sign-in rate limit (300 a minute per computer) does not stop this in practice. A locked pupil waits 15 minutes, or an administrator uses Unlock; a new slip also clears the lock but replaces the pupil's password.
- **Holds.** Today a hold blocks registration, which K-12 does not have. In K-12 mode it blocks only what the school turns on (Q6).
- **Tests.** The existing 198 tests run in university mode and must stay green. Each phase adds K-12 tests on the same SQLite harness, and the CI runs both.
- **Migrations.** All schema changes are additive or widen a column (`Email` nullable), so a university database migrates without data changes.

## 9. Risks

- **Changing the mode later is not supported.** A school that starts in the wrong mode must start over. The setup guide will say this clearly.
- **Email becoming optional** touches sign-in and 2FA code; it gets its own phase (E) and its own security tests.
- **Rank and promotion rules differ between schools.** Keeping them as settings, with the principal approving every result, avoids hard-coding one school's rules.
