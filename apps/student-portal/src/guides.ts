import type { GuideGroup } from "@sms/ui";

/** One guide group per sidebar item, so the guide can open on the page the student is looking at. */
export const STUDENT_GUIDE: GuideGroup[] = [
  {
    id: "dashboard",
    title: "Dashboard",
    intro: "Your starting page. It shows what needs attention first: deadlines, announcements and anything blocking your account.",
    sections: [
      {
        title: "Read your dashboard",
        steps: [
          "Check the cards at the top for your standing, credits earned and current courses.",
          "Open Upcoming deadlines to see assignments and exams due soon. Items you already submitted are hidden.",
          "Read Announcements for messages your instructors posted to a course.",
          "Use the shortcuts on the cards to jump to registration, billing, coursework or exams.",
        ],
        tips: ["A red banner at the top means a financial hold. Pay the balance in Tuition & fees to lift it."],
      },
      {
        title: "Find anything quickly",
        steps: [
          "Press Ctrl+K (or ⌘K) or choose Search in the top bar.",
          "Type a page name and press Enter to open the first result. Press Esc to close.",
        ],
      },
    ],
  },
  {
    id: "registration",
    title: "Registration",
    intro: "Add or drop courses for the current semester.",
    sections: [
      {
        title: "Register for courses",
        steps: [
          "Open Course registration.",
          "In Available course sections, tick the sections you want. Sections you cannot take show Not eligible with the reason, for example a course you already passed.",
          "Check the Weekly timetable grid for time clashes before you continue.",
          "Choose Review & Submit, check the list, then Confirm Final Submission.",
        ],
        tips: ["Registration adds the tuition for those courses to your invoice. You cannot register while a financial hold is active."],
      },
      {
        title: "Drop a course",
        steps: [
          "Find the course under Current active enrollments.",
          "Choose Drop and confirm.",
          "Your tuition ledger is recalculated and the charge is credited automatically.",
        ],
        tips: ["You can register for the same section again after dropping it, as long as seats remain."],
      },
      {
        title: "Join a waitlist",
        steps: [
          "When a section is full, choose Join waitlist on it. Your place is shown as Waitlist #n.",
          "When a seat opens, you are notified and the seat is held for you for 24 hours.",
          "Select the section and register within those 24 hours to claim it.",
          "Leave a waitlist any time from My waitlists.",
        ],
      },
    ],
  },
  {
    id: "billing",
    title: "Tuition & fees",
    intro: "See what you owe, pay it, and keep your receipts.",
    sections: [
      {
        title: "Pay online with Chapa or telebirr",
        summary: "In this demo the payment gateways are simulated. No real money moves.",
        steps: [
          "Open Tuition & fees and find Pay online.",
          "Enter the amount and choose Chapa or telebirr.",
          "You are taken to the gateway page. Choose to complete the payment (or cancel).",
          "You return to the portal. A successful payment appears under payments and reduces your invoice and balance.",
        ],
      },
      {
        title: "Pay by bank transfer (deposit slip)",
        steps: [
          "Pay the bank, then choose the deposit slip option on this page.",
          "Enter the amount and the bank reference, and attach the scanned slip (PDF, JPG or PNG, up to 10 MB).",
          "Submit. The cashier checks it against the bank statement.",
          "You are notified when it is approved or rejected, with the reason if rejected.",
        ],
        tips: ["Payments are applied to your oldest unpaid invoice first."],
      },
      {
        title: "Read your invoice and receipts",
        steps: [
          "Semester invoices & breakdown lists tuition, lab fees, registration fees, discounts and penalties.",
          "Verified payment receipts carry a QR code. Anyone can scan it to confirm the receipt is genuine.",
        ],
      },
    ],
  },
  {
    id: "lms",
    title: "Coursework",
    intro: "Course materials and assignments for your current courses.",
    sections: [
      {
        title: "Open course materials",
        steps: ["Open Coursework, then choose a course.", "Under Course modules and materials, open the file or link."],
      },
      {
        title: "Submit an assignment",
        steps: [
          "Choose the course, then the assignment.",
          "Check the due date and the allowed file types shown on it.",
          "Attach your file and submit.",
          "You can submit once. After that the assignment shows as submitted and your instructor is notified.",
        ],
        tips: ["Late work is only accepted when the instructor allowed late submissions for that assignment."],
      },
    ],
  },
  {
    id: "exams",
    title: "Online exams",
    intro: "Take exams your instructors have published.",
    sections: [
      {
        title: "Take an exam",
        steps: [
          "Open Online exams and choose an exam that is open.",
          "Choose Start. The timer begins and cannot be paused.",
          "Answer each question. Use Question navigator to move around. Answers save as you go.",
          "Submit when you finish. Written answers are graded by your instructor later.",
        ],
        tips: [
          "The server controls the clock, not your device. The exam ends at the earlier of your time limit and the window's close.",
          "If your connection drops, open the exam again before time runs out to resume where you stopped.",
          "An exam you did not submit is submitted for you automatically when time ends.",
        ],
      },
    ],
  },
  {
    id: "grades",
    title: "Grades & records",
    intro: "Your results and everything to do with your academic record.",
    sections: [
      {
        title: "Read your grades",
        steps: [
          "Grades shows each course with continuous assessment (40%) plus final exam (60%) and the letter grade.",
          "A grade is blank until your instructor has graded it, and visible only after the registrar publishes the semester.",
          "Your standing and GPA appear at the top of the transcript.",
        ],
      },
      {
        title: "Get an official transcript",
        steps: [
          "Open Grades and choose the official transcript.",
          "Print it or save it as PDF. It includes a QR code that verifies it.",
        ],
        tips: ["Official documents are blocked while you have a financial hold."],
      },
      {
        title: "Track progress toward your degree",
        steps: ["Open Degree progress to see required courses done and remaining, and credits still needed.", "Apply for graduation when it shows you have met every requirement."],
      },
      {
        title: "Evaluate your courses",
        steps: ["Open Course evaluations.", "Rate each course from 1 to 5 and add comments, then choose Submit evaluation."],
        tips: ["Evaluations are anonymous. Instructors only see results once at least 5 students responded."],
      },
      {
        title: "Ask for a letter or transfer credit",
        steps: [
          "Proof of enrollment: choose Get letter. You receive a signed letter you can give to banks or employers.",
          "Transfer credit: choose Submit request and describe the course you took elsewhere. The registrar reviews it.",
        ],
      },
      {
        title: "Contact your advisor and manage family access",
        steps: [
          "Academic advisor shows who your advisor is and their notes for you. Use Messages to contact them.",
          "Family access: enter a parent or guardian's email and choose Give access. They get a read-only view of grades, attendance and balance.",
        ],
      },
      {
        title: "Conduct cases",
        steps: ["If a report is filed about you, it appears in Conduct cases and you are notified.", "Respond with your side before the board decides. You can appeal a sanction within 14 days."],
      },
    ],
  },
  {
    id: "messages",
    title: "Messages",
    intro: "Private messages with advisors, instructors and offices.",
    sections: [
      {
        title: "Send and read messages",
        steps: [
          "Open Messages. Conversations with unread replies are marked.",
          "Choose New message, search for the person by name, write a subject and message, then send.",
          "Open a conversation to read it and reply.",
        ],
      },
    ],
  },
  {
    id: "account",
    title: "Your account",
    sections: [
      {
        title: "Password, theme and notifications",
        steps: [
          "Change password: open it from the bottom of the left menu.",
          "Switch between light and dark mode with the sun/moon button in the top bar.",
          "The bell shows notifications such as payment decisions, grades and announcements. Choose mark all read to clear them.",
        ],
      },
    ],
  },
];

export const GUARDIAN_GUIDE: GuideGroup[] = [
  {
    id: "guardian",
    title: "Family view",
    intro: "You can see your child's progress. Everything here is read-only.",
    sections: [
      {
        title: "Accept your invitation and sign in",
        steps: [
          "Open the link in the invitation email and set your password.",
          "Sign in with your email and that password.",
        ],
      },
      {
        title: "Read your child's information",
        steps: [
          "Choose the student if you are linked to more than one.",
          "Review grades, attendance and the account balance.",
          "Scroll for degree progress, current courses, attendance and invoices.",
        ],
        tips: ["You cannot register, pay or change anything from this view. Ask your child or call the registrar's office."],
      },
    ],
  },
];
