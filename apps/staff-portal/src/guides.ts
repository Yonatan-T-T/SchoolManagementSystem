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
          "In a school, see \"Enter marks (schools)\" below instead.",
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
        title: "Take the daily register (school homeroom teachers)",
        steps: [
          "If you are a class's homeroom teacher, the Daily register appears at the top of Teaching.",
          "Pick the day (today by default), mark each pupil Present, Late, Absent or Excused, or use \"Mark the rest present\".",
          "Save. The pupil and their guardians are told of an absence once; marking the same day again updates it.",
        ],
        tips: ["Earlier days can be filled in or corrected; future days cannot."],
      },
      {
        title: "Enter marks (schools)",
        steps: [
          "Choose a subject class under My subject classes. The Marks table shows one column for each assessment: Tests 20, Assignments 10, Mid-semester exam 20 and Final exam 50 unless the subject's assessments were changed.",
          "Type each pupil's mark (0 for a missed assessment) and choose Save. The total out of 100 is worked out for you.",
          "When every mark is in, choose Submit marks. The marks are locked; to correct one, choose Ask for change and give a reason. The registrar approves it.",
        ],
        tips: [
          "Before any mark is entered you can choose Change assessments. They must add up to 100, and every class of the grade uses the same ones that semester.",
          "Kindergarten has no marks: choose Excellent, Very good, Good or Needs improvement for each pupil.",
        ],
      },
      {
        title: "Semester results and promotion (homeroom teachers)",
        steps: [
          "Homeroom results shows each pupil's marks, average, rank and days absent (from the daily register).",
          "When every subject is submitted, give each pupil a conduct grade (A to D) and a comment, save, and choose Send to principal.",
          "After the second semester, choose Year-end promotion: check the proposed result for each pupil, change it with a note if needed, and send the list to the principal.",
        ],
        tips: ["If the principal sends results back, their note is shown at the top. Make the change and send them again."],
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
        tips: ["In a school, email is optional. A pupil without one signs in with their student ID and a sign-in slip (see below)."],
      },
      {
        title: "Sign-in slips and guardians (K-12 school)",
        steps: [
          "Under Sign-in and guardians, choose a class. Each pupil's row shows their own sign-in (from the grade set in School settings) and their parents or guardians.",
          "Choose Add guardian and enter the parent's name, relationship and phone number (an email is optional). A new parent gets a sign-in slip straight away. If the phone number already belongs to a brother's or sister's parent, the pupil is added to that account and no slip is needed.",
          "Choose Print slip for anyone marked No slip yet or Slip expired, or Slips for everyone waiting to do a whole class at once. Print the slips before closing the window: the one-time passwords are shown only once.",
          "Pupils sign in with their student ID, parents with their phone number (any format, such as 0911 22 33 44) or email, using the one-time password. They then choose their own password.",
          "When someone forgets their password, choose Reset password and give them the new slip. This signs them out on every device.",
        ],
        tips: [
          "Slips work for 14 days. After that, print a new one.",
          "The office can make slips only for pupils and guardians, never for staff accounts.",
          "Younger pupils have no sign-in of their own; their parents see their marks, attendance and fees.",
        ],
      },
      {
        title: "Publish semester grades",
        steps: ["Choose Publish semester grades and pick the semester.", "Confirm. Grades become visible to students and averages are recalculated."],
        tips: [
          "Publish only after instructors have finished grading. You can review grade change requests first.",
          "Schools do not publish grades: the principal's approval of a class's results makes the marks visible. Mark change requests from teachers still come to you.",
        ],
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
      {
        title: "Bill monthly school fees (K-12 school)",
        steps: [
          "Under Monthly school fees, choose Set fee for each grade: the monthly fee, the registration fee for the year and the late fee percentage.",
          "Under Bills by month, choose Generate bills for the month and check the due date (the 10th unless you change it). Every pupil in a class that month gets a bill for their class's grade; a pupil's first bill of the year also has the registration fee.",
          "Choose View bills to see who has paid. Discount takes an amount off one bill, for example a sibling discount.",
          "Choose Add late fees to charge the late fee on bills still unpaid after their due date. Each bill is charged only once.",
          "Apply holds in a school counts only fees past their due date. What a hold blocks is set in School settings (by default nothing).",
        ],
        tips: ["Running a month again bills only pupils who were not billed yet, so a pupil who joins later can be billed the same way."],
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
  settings: {
    id: "settings",
    title: "School settings",
    intro: "Whether this system runs a university or a K-12 school, and the school's own choices.",
    sections: [
      {
        title: "Choose the school type",
        steps: ["Under School type, choose university or K-12 school.", "Save settings."],
        tips: ["The school type is chosen once. After the first student is added it is locked, because existing records would lose their meaning."],
      },
      {
        title: "K-12 options",
        steps: [
          "Choose from which grade pupils get their own sign-in; younger pupils are reached through their guardians.",
          "Set the year average needed for promotion, whether report cards show rank in class, and whether unpaid fees hold back the report card.",
          "Save settings. Changes apply at once.",
        ],
      },
    ],
  },
  results: {
    id: "results",
    title: "Results",
    intro: "Approve each class's semester results and promotion list, and print report cards.",
    sections: [
      {
        title: "Approve semester results (principal)",
        steps: [
          "Waiting for approval lists what homeroom teachers have sent. Choose Review.",
          "Check the marks, averages, conduct and comments. Choose Approve, or Send back with a note saying what to change.",
          "On approval the report cards appear for pupils and guardians, who are told by notification.",
        ],
        tips: [
          "If the school holds report cards for unpaid fees (School settings), those families see a message instead until the balance is paid. Staff always see the card.",
          "A mark corrected later (through the registrar) updates the average and rank, and the report card gets a new verification code.",
        ],
      },
      {
        title: "Approve promotion (principal)",
        steps: [
          "After both semesters are approved, the homeroom teacher sends the promotion list. Choose Review.",
          "Approve to move promoted pupils to the next grade and mark Grade 12 pupils who passed as having completed school. Pupils who repeat stay in their grade.",
        ],
        tips: ["Nothing changes until you approve. The registrar then places pupils in the new year's classes."],
      },
      {
        title: "Look up any class and print a report card",
        steps: ["Under All classes, choose the class and the semester.", "Choose Report card next to a pupil, then Print."],
      },
    ],
  },
  classes: {
    id: "classes",
    title: "Classes",
    intro: "Set up the school year, each grade's subjects and the classes, then place pupils in them.",
    sections: [
      {
        title: "Set up the school year",
        steps: [
          "Under School years, choose New school year and enter the dates of the first and second semester.",
          "Tick \"Make it the current year now\" for the year that is running; leave it off when preparing next year in advance.",
          "When the second semester starts, choose Make current next to it.",
        ],
      },
      {
        title: "Grades and their subjects",
        steps: [
          "Choose the lowest and highest grade the school teaches and add the missing grades.",
          "Open a grade's Subjects and add each subject with a short code (for example MATH) and its periods a week.",
        ],
        tips: ["A subject added later is added to every class of that grade that is already running, and its pupils are enrolled in it."],
      },
      {
        title: "Create classes",
        steps: [
          "Under Classes, choose New class: the grade, a class name such as A or B, the room, the class size and the homeroom teacher.",
          "The system creates one subject class for each of the grade's subjects, in each semester that has not ended.",
          "Open the class to give each subject its teacher and periods. A teacher, a room or the class cannot be in two places at once.",
        ],
        tips: ["A teacher can be the homeroom teacher of one class a year."],
      },
      {
        title: "Place and move pupils",
        steps: [
          "Open a class and choose Place pupils: tick the pupils of that grade who have no class yet.",
          "To move a pupil, use Move to next to their name. Their marks so far move with them.",
          "If a pupil leaves the school, choose Remove and give the reason.",
        ],
        tips: ["Pupils change grade through promotion at the end of the year, not by placement."],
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
