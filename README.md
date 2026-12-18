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

## Demo mode vs production mode
| | Demo (`DemoMode: true`) | Production (`DemoMode: false`, the default) |
|---|---|---|
| Where | Only when `ASPNETCORE_ENVIRONMENT=Development` – set in `appsettings.Development.json` | Azure, or anywhere else |
| Login | None – "Viewing as" switcher | Email + password (ASP.NET Core Identity). 10+ chars, lock-out after 5 failed attempts |
| Data | Dummy data in LocalDB, **Reset data** button | Empty. Admin adds users, programmes, modules, cohorts and enrolments |
| Database | `EnsureCreated`, rebuilt when the model changes | EF Core migrations in `Data/Migrations`, applied at start-up. Nothing is ever dropped |

The app refuses to start if `DemoMode` is on outside Development, and `/Demo/*` returns 404 in production.

### Accounts (production)
- **First admin:** while the database has no users, start-up creates one from the settings
  `Bootstrap__AdminEmail`, `Bootstrap__AdminPassword` (and optional `Bootstrap__AdminName`).
  Remove `Bootstrap__AdminPassword` from the settings once you've signed in.
- **Everyone else:** Admin → *Users & roles* → *Add user*. A temporary password is shown once; the person must
  choose their own at first sign-in. Admins can reset passwords and disable accounts (history is kept).
- **Setup order:** users (staff, then learners) → *Programmes & cohorts* → new programme → add modules on the
  course page → official materials → new cohort (facilitator + assessor) → enrol learners.

### Changing the data model
After changing an entity, add a migration and commit it; it is applied automatically on the next deploy:
```
dotnet ef migrations add <ShortName> --output-dir Data/Migrations
```
Also add a probe for the new column/table to `SchemaIsCurrentAsync` in `Data/DemoData.cs` so local demo databases rebuild.

### Azure
- **Hosting:** App Service, runtime stack .NET 10 (LTS). Database: Azure SQL.
- **Connection string:** in the web app → *Environment variables* → *Connection strings*, name `Default`, type `SQLAzure`.
  With managed identity (no password):
  `Server=tcp:<server>.database.windows.net,1433;Database=<db>;Authentication=Active Directory Managed Identity;Encrypt=True;`
- **Pipeline:** `azure-pipelines.yml` builds every push/PR and deploys `main` once `azureServiceConnection` and
  `webAppName` are filled in at the top of the file.
