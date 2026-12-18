# Learning Hub – LMS starter (ASP.NET Core MVC + SQL Server)

Prereqs: .NET 10 SDK/runtime, SQL Server LocalDB (ships with Visual Studio).

    dotnet run

Open http://localhost:60420 (or https://localhost:60419).

## Demo mode (current)
**Login is switched off.** Every request is signed in as whoever you pick in the **Viewing as** menu (top right) –
no passwords. On first run the app creates the `LmsDemoDb` database and fills it with dummy data:

- 3 courses (Business Administration NQF 4, Project Management NQF 5, End User Computing NQF 4), each with
  4 modules. Every module has **Knowledge**, **Practical** and **Workplace** parts, each with a learner guide,
  formative and summative assessments (downloadable PDFs) and, for Knowledge, a 5-question online MCQ quiz
- 4 cohorts, each with a facilitator and an assessor. Pieter van Wyk and Megan Jacobs are **facilitator + assessor**;
  Ayanda Mokoena is assessor only (for Pieter's EUC cohort)
- Facilitator materials on BA-01/BA-02: class slides, a practice quiz and one unpublished draft
- 10 learners and staff for every role; ~40 submissions in every state with answer scripts, marked scripts,
  online answers and full audit trails. `learner@lms.local` (Thabo Nkosi) has one submission in each state

- A weekly class timetable from 6 weeks ago to 4 weeks ahead, with attendance registers for past classes
  (the two most recent are left untaken). Johan Botha is the "at risk" learner with poor attendance.
- Behaviour reports (commendations, concerns, incidents) and 2–5 mentorship sessions per learner

**Reset data** (top bar) wipes your changes and re-seeds. If the database was created by an older version of
the app (missing tables), it is rebuilt automatically on startup.

## Modules
| Module | What it does | Who can change it |
|---|---|---|
| Home | One page per role: facilitator → upcoming classes, my courses, registers to take, scripts to mark (if also assessor); learner → courses, what's due, classes, results; assessor/moderator → their queue; mentor → mentees; admin/PM → overview | – |
| Courses → modules | My courses → modules → Knowledge / Practical / Workplace tabs with learner guides, formative, online (MCQ) and summative assessments | Official material: Admin, Project Manager. Facilitators add their own (not summative), draft or published |
| Online assessments | Timed MCQ quiz, auto-scored; official quizzes go to the assessor, practice quizzes just show the result. Retake only after a verified Not Yet Competent | Learner takes; MCQ editor for staff |
| Offline assessments | Learner downloads the paper, writes offline, uploads the script. Assessor downloads it, marks offline and uploads the marked copy | Learner, assigned assessor |
| Marking | "Assigned to me" (cohorts where you are the assessor) or all cohorts; only the cohort's assigned assessor can mark | Assessor |
| Class schedule | Weekly timetable per cohort; schedule one-off or weekly repeating classes; blocks clashes (same cohort, facilitator or physical venue) | Admin, Facilitator, Project Manager |
| Attendance register | Take/edit the register per class (present, late, absent, excused + note); attendance % per learner, outstanding registers | Admin, Facilitator |
| Behaviour reports | Log commendations, concerns and incidents with severity and action taken; resolve open ones | Admin, Facilitator, Mentor, Project Manager |
| Mentorship logs | Session notes, topics, action items, wellbeing check-in, next meeting; per-mentee summary | Admin, Mentor |
| Learners | Every learner with attendance %, results, open concerns; "at risk" flag; full learner profile | view: staff |
| Submissions | Learner submits → assessor marks → moderator verifies/overturns, with audit trail | Learner, Assessor, Moderator |

Learners see only their own schedule, attendance, behaviour record, mentorship notes and profile, and only published
material. Files are served through `/Files/Get/{id}` with the same checks (a learner never gets a draft or another learner's script;
the marked script only after moderation).
Attendance rate = (present + late) ÷ (classes recorded − excused). At risk = below 80% or 2+ open concerns.

Flow: learner submits → assessor marks → moderator verifies or overturns (back to assessor). Every step is written to AuditLogs.

## Turning login back on
1. `Program.cs`: replace `AddIdentityCore…` + the `DemoAuthHandler` scheme with `AddDefaultIdentity<ApplicationUser>(…).AddRoles<IdentityRole>().AddEntityFrameworkStores<AppDbContext>()` and add `app.MapRazorPages()`.
2. Delete `Infrastructure/DemoAuthHandler.cs`, `Controllers/DemoController.cs` and the switcher/reset in `Views/Shared/_Layout.cshtml`.
3. Replace `EnsureCreated` + `DemoData` with EF migrations (`dotnet ef migrations add Initial`, `Database.MigrateAsync()`).

Azure: swap ConnectionStrings:Default for Azure SQL (App Service config / Key Vault) and never deploy demo mode.
