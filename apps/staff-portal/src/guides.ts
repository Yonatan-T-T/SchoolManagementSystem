import type { GuideGroup } from "@sms/ui";

/** One guide group per workspace id (see WORKSPACES in App.tsx). A user sees the guides for the workspaces they can open. */
export const STAFF_GUIDES: Record<string, GuideGroup> = {
  teacher: {
    id: "teacher",
    title: "Teaching",
    intro: "Run your sections: grades, attendance, announcements, materials, assignments and exams.",
    sections: [
      {
        title: "Enter grades",
        steps: [
          "Open Teaching and choose a section under My sections.",
          "In the gradebook, enter the continuous score (out of 40) and the exam score (out of 60) for each student.",
          "Choose Save on the row. The total and letter grade are calculated for you.",
        ],
        tips: [
          "The letter stays blank until a score is entered.",
          "Grades become visible to students only after the registrar publishes the semester.",
        ],
      },
      {
        title: "Correct a grade after it was locked",
        steps: [
          "Open the grade change option on the student's row.",
          "Enter the corrected scores and a justification of at least 10 characters.",
          "Choose Send request. The registrar approves or rejects it, and you are notified.",
        ],
      },
      {
        title: "Take attendance and post announcements",
        steps: [
          "Under Attendance, pick the date, mark each student present, absent, late or excused, and save.",
          "Under Announcement, write a title and message for the section and send it. Students are notified.",
        ],
        tips: ["Excused sessions are not counted against the student."],
      },
      {
        title: "Share course materials",
        steps: ["Choose Upload in the section's materials.", "Pick the file or paste a link and give it a title. Students see it in Coursework."],
      },
      {
        title: "Create and grade assignments",
        steps: [
          "In the assignments panel, create an assignment with a title, instructions, due date and max score.",
          "When students submit, choose Review on the assignment.",
          "Open each submission, give a score and feedback, and save. The student is notified.",
        ],
        tips: ["Files are protected. You can only open submissions for your own sections."],
      },
      {
        title: "Create, publish and grade exams",
        steps: [
          "Choose New exam. Set the title, when it opens and closes, and the minutes allowed.",
          "Add questions: multiple choice, true/false or written. Mark the correct answer and set the points.",
          "Publish the exam. Unpublish it to make changes before anyone starts.",
          "After it closes, choose Results to see each sitting.",
          "Grade written answers one by one. Multiple-choice and true/false answers are scored automatically.",
        ],
      },
      {
        title: "Request leave",
        steps: ["Choose Request leave under My leave requests.", "Enter the dates and reason, then send. Track the decision in the same list."],
      },
    ],
  },
  advising: {
    id: "advising",
    title: "Advising",
    intro: "Support the students the registrar assigned to you.",
    sections: [
      {
        title: "Review an advisee and leave a note",
        steps: [
          "Open Advising. My advisees lists your students.",
          "Choose Open on a student to see their progress.",
          "Write a New note and choose Save note. The student can read it under Academic advisor.",
        ],
      },
    ],
  },
  evaluations: {
    id: "evaluations",
    title: "Evaluations",
    intro: "Read what students said about courses.",
    sections: [
      {
        title: "Read results",
        steps: ["Open Evaluations.", "Choose a section to see average scores (1 to 5) and comments."],
        tips: ["Evaluations are anonymous. Results appear only once at least 5 students have responded."],
      },
    ],
  },
  discipline: {
    id: "discipline",
    title: "Discipline",
    intro: "Conduct records are confidential. Open a case only when you need to act on it.",
    sections: [
      {
        title: "Report an incident",
        steps: [
          "Open Discipline and choose Report an incident.",
          "Find the student by name or ID, pick the category and the date it happened.",
          "Describe what happened. State facts, not conclusions.",
          "Choose File report. The student is notified and can respond before the board decides.",
        ],
      },
      {
        title: "Decide a case or an appeal",
        steps: [
          "Open the case and read the report and the student's response.",
          "Choose Record decision, pick the decision and give reasons the student will read. For a suspension set the start and end dates.",
          "If the student appeals, open the case and choose Uphold the sanction or Overturn the sanction, with reasons.",
        ],
        tips: ["Students can appeal within 14 days of a decision."],
      },
    ],
  },
  reports: {
    id: "reports",
    title: "Reports",
    intro: "Run reports on screen or download them as spreadsheets.",
    sections: [
      {
        title: "Run and export a report",
        steps: ["Open Reports and pick a report and, if asked, a semester.", "Review the table on screen.", "Choose the CSV download to open it in Excel or Sheets."],
      },
    ],
  },
  registrar: {
    id: "registrar",
    title: "Registrar",
    intro: "Student records, grades, admissions, graduation and transfer credit.",
    sections: [
      {
        title: "Find a student and manage their record",
        steps: [
          "Search by name, number or email under Student records.",
          "Use the buttons on the student's row: Transcript opens the official transcript, Standing changes academic standing, Place hold blocks registration, and Release hold lifts an existing hold.",
          "Every standing change and hold needs a reason. It is recorded in the audit log.",
        ],
      },
      {
        title: "Admit a student directly",
        steps: ["Choose Admit student.", "Enter first and last name, email, program, semester and admission date, then Create.", "The student gets an email to set their password."],
      },
      {
        title: "Publish semester grades",
        steps: ["Choose Publish semester grades and pick the semester.", "Confirm. Grades become visible to students and averages are recalculated."],
        tips: ["Publish only after instructors have finished grading. You can review grade change requests first."],
      },
      {
        title: "Approve grade changes",
        steps: ["Open Grade change requests.", "Read the instructor's justification and the proposed scores.", "Approve or reject. Approved changes update the grade and the student's GPA."],
      },
      {
        title: "Handle admission applications",
        steps: [
          "Open the admissions desk and choose Review on an application.",
          "Choose Accept to approve it.",
          "Enrolling an accepted applicant creates the student account and emails a password link.",
        ],
      },
      {
        title: "Assign advisors",
        steps: ["Open Advisor assignment.", "Pick a student and an advisor, or pick a program and give every unassigned student of it the same advisor."],
      },
      {
        title: "Confer degrees",
        steps: [
          "Open Graduation applications and choose Audit to see what a student still needs.",
          "Choose Confer when the audit is complete and no holds remain. Choose Decline if not.",
          "Under Program requirements, set the courses every student of a program must pass. Remaining credits count as electives.",
        ],
      },
      {
        title: "Review transfer credit",
        steps: ["Choose Review on a request.", "Pick the equivalent course (blank means elective) and the credits to award.", "Choose Approve, or Decline with a note. Credit is capped at half the program."],
      },
      {
        title: "Revoke an issued document",
        steps: ["Open Revoke an issued document.", "Enter the verification code and a reason.", "Revoke. Scanning the document's QR code will then show it as revoked."],
      },
    ],
  },
  secretary: {
    id: "secretary",
    title: "Secretary",
    intro: "Issue enrollment verification letters.",
    sections: [
      {
        title: "Issue a verification letter",
        steps: ["Open Secretary and search for the student by name or student number.", "Choose the student. The letter is issued with a verifiable reference.", "Print it. The QR code lets anyone confirm the letter is genuine."],
      },
    ],
  },
  cashier: {
    id: "cashier",
    title: "Cashier",
    intro: "Take payments and check bank deposit slips.",
    sections: [
      {
        title: "Record an over-the-counter payment",
        steps: [
          "Find the student under Record over-the-counter payment.",
          "Enter the amount and choose the method (cash or POS). Add a reference if you have one.",
          "Record the payment. A receipt with a QR code is issued and the oldest open invoice is reduced.",
        ],
        tips: ["Collected today and Transactions at the top show your running totals."],
      },
      {
        title: "Approve or reject a deposit slip",
        steps: [
          "Open Deposit slips awaiting verification and open a slip to view the file.",
          "Check the amount and reference against your bank statement.",
          "Approve to credit the account, or Reject and enter the reason the student will see.",
        ],
      },
    ],
  },
  finance: {
    id: "finance",
    title: "Finance",
    intro: "Revenue, overdue accounts, fee structures and month-end actions.",
    sections: [
      {
        title: "Read revenue and overdue accounts",
        steps: [
          "Pick a semester. The cards show billed, collected, waived, outstanding and the collection rate.",
          "Aging shows outstanding amounts in 0–30, 31–60 and over 60 days.",
          "Overdue accounts lists who owes the most.",
        ],
      },
      {
        title: "Maintain fee structures",
        steps: ["Open Fee structures.", "Edit tuition per credit and fees for a program, and save. New invoices use the new rates."],
      },
      {
        title: "Run month-end actions",
        steps: [
          "Pick the semester at the top. Under Month-end actions, choose Generate invoices to bill every enrolled student for that semester.",
          "To block registration for large debts, enter a balance threshold and choose Apply holds. Every student owing more than that gets a financial hold.",
          "Confirm the prompt. The action runs immediately.",
        ],
        tips: ["These change student accounts. Every action is recorded in the audit log."],
      },
    ],
  },
  management: {
    id: "management",
    title: "Management",
    intro: "Oversee your department or faculty and approve what needs a decision.",
    sections: [
      {
        title: "Handle pending approvals",
        steps: ["Open Pending approvals.", "Read each request, then approve or reject it. The requester is notified."],
      },
      {
        title: "Watch performance",
        steps: [
          "Department performance shows students, pass rate and collection rate.",
          "Faculty workload shows how many sections and students each instructor carries.",
          "Grade anomalies flags sections with unusual failure or high-grade rates. Open one to look into it.",
        ],
      },
    ],
  },
  admin: {
    id: "admin",
    title: "Users",
    intro: "Create and manage staff accounts.",
    sections: [
      {
        title: "Add a staff member",
        steps: ["Choose Add staff member.", "Enter name, email, department and the roles they need, then Create.", "They get an email to set their own password."],
        tips: ["Privileged roles must enrol two-factor authentication the first time they sign in."],
      },
      {
        title: "Deactivate, reactivate or unlock",
        steps: ["Search for the account under Staff accounts.", "Choose Deactivate to block sign-in, Reactivate to restore it, or Unlock after repeated failed sign-ins."],
      },
    ],
  },
  messages: {
    id: "messages",
    title: "Messages",
    intro: "Private messages with students and colleagues.",
    sections: [
      {
        title: "Send and read messages",
        steps: ["Open Messages.", "Choose New message, search for the person, write a subject and message, then send.", "Open a conversation to read and reply. Unread conversations are marked."],
      },
    ],
  },
};

export const ACCOUNT_GUIDE: GuideGroup = {
  id: "account",
  title: "Your account",
  sections: [
    {
      title: "Password, theme and notifications",
      steps: [
        "Change password: open it from the bottom of the left menu.",
        "Switch between light and dark mode with the sun/moon button in the top bar.",
        "The bell shows notifications such as approvals, submissions and requests. Choose mark all read to clear them.",
      ],
    },
    {
      title: "Two-factor sign-in",
      steps: [
        "Privileged accounts set up two-factor on first sign-in: scan the QR code with an authenticator app and enter the 6-digit code.",
        "From then on, sign in with your password and the current code from the app.",
      ],
    },
  ],
};
