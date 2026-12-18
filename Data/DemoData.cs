using Lms.Infrastructure;
using Lms.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
namespace Lms.Data;

/// <summary>Creates the schema and fills it with realistic dummy data so every screen has something to show.</summary>
public static partial class DemoData
{
    record Person(string Email, string Name, params string[] Roles);

    // Most facilitators are also assessors.
    static readonly Person[] Staff =
    [
        new("admin@lms.local", "Nomsa Dlamini", Roles.Admin),
        new("projectmanager@lms.local", "Lerato Molefe", Roles.ProjectManager),
        new("facilitator@lms.local", "Pieter van Wyk", Roles.Facilitator, Roles.Assessor),
        new("facilitator2@lms.local", "Megan Jacobs", Roles.Facilitator, Roles.Assessor),
        new("assessor@lms.local", "Ayanda Mokoena", Roles.Assessor),
        new("moderator@lms.local", "Fatima Patel", Roles.Moderator),
        new("mentor@lms.local", "Sipho Khumalo", Roles.Mentor),
        new("mentor2@lms.local", "Grace Mahlangu", Roles.Mentor),
    ];

    static readonly Person[] Learners =
    [
        new("learner@lms.local", "Thabo Nkosi", Roles.Learner),
        new("zanele.mthembu@lms.local", "Zanele Mthembu", Roles.Learner),
        new("johan.botha@lms.local", "Johan Botha", Roles.Learner),
        new("precious.ndlovu@lms.local", "Precious Ndlovu", Roles.Learner),
        new("mohammed.essop@lms.local", "Mohammed Essop", Roles.Learner),
        new("lindiwe.zulu@lms.local", "Lindiwe Zulu", Roles.Learner),
        new("ruan.pretorius@lms.local", "Ruan Pretorius", Roles.Learner),
        new("naledi.sithole@lms.local", "Naledi Sithole", Roles.Learner),
        new("bongani.shabalala@lms.local", "Bongani Shabalala", Roles.Learner),
        new("chloe.adams@lms.local", "Chloe Adams", Roles.Learner),
    ];

    static readonly string[] CompetentFeedback =
    [
        "All specific outcomes met. Clear structure and well-referenced evidence. Well done.",
        "Competent. Evidence is authentic, current and sufficient. Consider tightening the reflection next time.",
        "Strong submission – the workplace examples are relevant and the supervisor testimony confirms consistency.",
        "Meets the assessment criteria. Minor formatting issues but they do not affect competence.",
    ];
    static readonly string[] NycFeedback =
    [
        "Not yet competent: questions 3 and 4 lack workplace examples. Please add a supervisor-signed example and resubmit.",
        "The reflection is missing and the calculations in section 2 are incorrect. Re-attempt required.",
        "Evidence is not sufficient – only one example given where three are required by the assessment guide.",
    ];
    static readonly string[] VerifyComments =
    [
        "Assessment decision verified. Feedback is constructive and linked to the criteria.",
        "Agree with the assessor. Process followed correctly; evidence checked against the assessment guide.",
        "Verified. Good developmental feedback to the learner.",
    ];
    static readonly string[] OverturnComments =
    [
        "Overturned: the authenticity declaration is unsigned, so competence cannot be confirmed. Please re-assess.",
        "Decision not supported – question 3 evidence is missing. Assessor to re-assess against the full criteria.",
    ];

    enum Scenario { Submitted, AssessedC, AssessedNyc, VerifiedC, VerifiedNyc, Overturned, ReassessedVerified }

    public static async Task EnsureSeededAsync(IServiceProvider sp, bool reset = false)
    {
        var db = sp.GetRequiredService<AppDbContext>();
        await db.Database.EnsureCreatedAsync();
        if (!await SchemaIsCurrentAsync(db))
        {
            // Demo database from an older version of the app: rebuild it with the new tables.
            await db.Database.EnsureDeletedAsync();
            await db.Database.EnsureCreatedAsync();
        }
        if (reset) await ClearAsync(db);
        else if (await db.Users.AnyAsync()) return;
        await SeedAsync(sp, db);
    }

    static async Task<bool> SchemaIsCurrentAsync(AppDbContext db)
    {
        try
        {
            await db.ClassSessions.AnyAsync(); await db.Attendance.AnyAsync();
            await db.BehaviourReports.AnyAsync(); await db.MentorshipLogs.AnyAsync();
            await db.Materials.AnyAsync(); await db.QuizQuestions.AnyAsync(); await db.Files.AnyAsync();
            await db.Cohorts.Select(c => c.AssessorId).FirstOrDefaultAsync();
            await db.Submissions.Select(s => s.MarkedFileId).FirstOrDefaultAsync();
            await db.Programmes.Select(p => p.Description).FirstOrDefaultAsync();
            await db.Users.Select(u => u.MustChangePassword).FirstOrDefaultAsync();
            return true;
        }
        catch (Microsoft.Data.SqlClient.SqlException) { return false; }
    }

    static async Task ClearAsync(AppDbContext db)
    {
        await db.Attendance.ExecuteDeleteAsync();
        await db.ClassSessions.ExecuteDeleteAsync();
        await db.BehaviourReports.ExecuteDeleteAsync();
        await db.MentorshipLogs.ExecuteDeleteAsync();
        await db.AuditLogs.ExecuteDeleteAsync();
        await db.Submissions.ExecuteDeleteAsync();
        await db.QuizQuestions.ExecuteDeleteAsync();
        await db.Materials.ExecuteDeleteAsync();
        await db.Modules.ExecuteDeleteAsync();
        await db.Files.ExecuteDeleteAsync();
        await db.Enrolments.ExecuteDeleteAsync();
        await db.Cohorts.ExecuteDeleteAsync();
        await db.Programmes.ExecuteDeleteAsync();
        await db.UserRoles.ExecuteDeleteAsync();
        await db.Users.ExecuteDeleteAsync();
        await db.Roles.ExecuteDeleteAsync();
        db.ChangeTracker.Clear();
    }

    static async Task SeedAsync(IServiceProvider sp, AppDbContext db)
    {
        var rm = sp.GetRequiredService<RoleManager<IdentityRole>>();
        var um = sp.GetRequiredService<UserManager<ApplicationUser>>();
        foreach (var r in Roles.All) await rm.CreateAsync(new IdentityRole(r));

        var users = new Dictionary<string, ApplicationUser>();
        foreach (var p in Staff.Concat(Learners))
        {
            var u = new ApplicationUser { UserName = p.Email, Email = p.Email, EmailConfirmed = true, FullName = p.Name };
            var res = await um.CreateAsync(u); // no password: login is disabled in demo mode
            if (!res.Succeeded) throw new InvalidOperationException(string.Join("; ", res.Errors.Select(e => e.Description)));
            await um.AddToRolesAsync(u, p.Roles);
            users[p.Email] = u;
        }
        var pieter = users["facilitator@lms.local"]; var megan = users["facilitator2@lms.local"];
        var ayanda = users["assessor@lms.local"]; var admin = users["admin@lms.local"];

        var now = DateTime.UtcNow;
        var (ba, pm, euc) = SeedCourses(db, admin, pieter, megan);
        Cohort NewCohort(Programme p, string shortName, string letter, DateTime start, ApplicationUser fac, ApplicationUser ass) =>
            new() { Programme = p, StartDate = start, Name = $"{shortName} {start.Year} – Cohort {letter}", FacilitatorId = fac.Id, AssessorId = ass.Id };
        var baA = NewCohort(ba, "BA", "A", now.Date.AddMonths(-10), pieter, pieter);
        var pmA = NewCohort(pm, "PM", "A", now.Date.AddMonths(-8), megan, megan);
        var eucB = NewCohort(euc, "EUC", "B", now.Date.AddMonths(-5), pieter, ayanda);
        var baNext = NewCohort(ba, "BA", "A", now.Date.AddMonths(1), pieter, pieter);
        db.AddRange(baA, pmA, eucB, baNext);

        var enrolments = new (string Email, Cohort Cohort)[]
        {
            ("learner@lms.local", baA), ("learner@lms.local", eucB),
            ("zanele.mthembu@lms.local", baA), ("johan.botha@lms.local", baA), ("precious.ndlovu@lms.local", baA),
            ("mohammed.essop@lms.local", pmA), ("lindiwe.zulu@lms.local", pmA), ("ruan.pretorius@lms.local", pmA),
            ("naledi.sithole@lms.local", eucB), ("bongani.shabalala@lms.local", eucB), ("chloe.adams@lms.local", eucB),
            ("zanele.mthembu@lms.local", baNext), ("chloe.adams@lms.local", baNext),
        };
        foreach (var (email, c) in enrolments) db.Enrolments.Add(new Enrolment { Cohort = c, LearnerId = users[email].Id });

        var rnd = new Random(2026);
        var moderator = users["moderator@lms.local"];
        string Pick(string[] a) => a[rnd.Next(a.Length)];
        void Log(Submission s, string action, ApplicationUser by, DateTime at) =>
            db.AuditLogs.Add(new AuditLog { Submission = s, Action = action, UserId = by.Id, At = at });

        void Make(ApplicationUser learner, Cohort c, Material m, Scenario sc)
        {
            var daysAgo = sc switch
            {
                Scenario.Submitted => rnd.Next(1, 7),
                Scenario.AssessedC or Scenario.AssessedNyc => rnd.Next(5, 13),
                Scenario.Overturned => rnd.Next(8, 15),
                Scenario.ReassessedVerified => rnd.Next(20, 60),
                _ => rnd.Next(14, 90),
            };
            var t = now.AddDays(-daysAgo).AddHours(-rnd.Next(0, 10));
            var a = users.Values.First(u => u.Id == c.AssessorId);
            var competent = sc is not (Scenario.AssessedNyc or Scenario.VerifiedNyc or Scenario.ReassessedVerified);
            var s = new Submission
            {
                Cohort = c, LearnerId = learner.Id, Material = m, Title = $"{m.Module!.Code} · {m.Title}",
                SubmittedOn = t, Status = SubmissionStatus.Submitted,
            };
            if (m.Kind == MaterialKind.OnlineAssessment)
            {
                // Generate answers whose score agrees with the outcome: 80–100% when competent, 20–40% otherwise.
                var qs = m.Questions.OrderBy(q => q.Order).ToList();
                var right = competent ? qs.Count - rnd.Next(0, 2) : rnd.Next(1, 3);
                var correctSet = Enumerable.Range(0, qs.Count).OrderBy(_ => rnd.Next()).Take(right).ToHashSet();
                var answers = qs.Select((q, i) =>
                    correctSet.Contains(i) ? q.CorrectIndex : (q.CorrectIndex + 1 + rnd.Next(q.OptionList.Length - 1)) % q.OptionList.Length).ToList();
                s.Answers = string.Join(",", answers);
                s.MaxScore = m.Questions.Sum(q => q.Marks);
                s.Score = m.Questions.OrderBy(q => q.Order).Select((q, i) => answers[i] == q.CorrectIndex ? q.Marks : 0).Sum();
                s.Notes = "Completed online.";
            }
            else
            {
                s.Notes = "Answer script attached – written offline and scanned.";
                s.File = Pdf($"{learner.FullName} - {m.Module.Code} {m.Title}.pdf", LearnerScript(learner.FullName, m), learner.Id, t);
            }
            db.Submissions.Add(s);
            Log(s, "Submitted", learner, t);
            if (sc == Scenario.Submitted) return;

            var t2 = t.AddDays(rnd.Next(1, 4)).AddHours(rnd.Next(1, 6));
            s.AssessorId = a.Id;
            void Marked(bool ok, string feedback, DateTime at)
            {
                s.Outcome = ok ? Outcome.Competent : Outcome.NotYetCompetent; s.AssessorFeedback = feedback;
                if (s.FileId != null || s.File != null)
                    s.MarkedFile = Pdf($"MARKED - {learner.FullName} - {m.Module!.Code} {m.Title}.pdf", MarkedScript(learner.FullName, m, ok, feedback, a.FullName), a.Id, at);
            }
            if (sc is Scenario.Overturned or Scenario.ReassessedVerified)
            {
                Marked(true, Pick(CompetentFeedback), t2);
                s.Status = SubmissionStatus.Assessed;
                Log(s, "Assessed: Competent", a, t2);
                var t3 = t2.AddDays(rnd.Next(1, 4));
                s.ModeratorId = moderator.Id; s.ModeratorComment = Pick(OverturnComments); s.Status = SubmissionStatus.Overturned;
                Log(s, "Moderation: overturned (back to assessor)", moderator, t3);
                if (sc == Scenario.Overturned) return;
                var t4 = t3.AddDays(2).AddHours(3);
                Marked(false, Pick(NycFeedback), t4); s.Status = SubmissionStatus.Assessed;
                Log(s, "Assessed: Not Yet Competent", a, t4);
                s.ModeratorComment = Pick(VerifyComments); s.Status = SubmissionStatus.Verified;
                Log(s, "Moderation: verified", moderator, t4.AddDays(2));
                return;
            }

            Marked(competent, Pick(competent ? CompetentFeedback : NycFeedback), t2);
            s.Status = SubmissionStatus.Assessed;
            Log(s, competent ? "Assessed: Competent" : "Assessed: Not Yet Competent", a, t2);
            if (sc is Scenario.AssessedC or Scenario.AssessedNyc) return;

            var tm = t2.AddDays(rnd.Next(1, 4)).AddHours(rnd.Next(1, 5));
            s.ModeratorId = moderator.Id; s.ModeratorComment = Pick(VerifyComments); s.Status = SubmissionStatus.Verified;
            Log(s, "Moderation: verified", moderator, tm);
        }

        Material Find(Programme p, int module, ComponentType comp, MaterialKind kind) =>
            p.Modules.OrderBy(m => m.Order).ElementAt(module).Materials.First(x => x.Component == comp && x.Kind == kind && x.IsOfficial);

        // The main demo learner gets one of everything so the learner view shows every state.
        var thabo = users["learner@lms.local"];
        Make(thabo, baA, Find(ba, 0, ComponentType.Knowledge, MaterialKind.OnlineAssessment), Scenario.VerifiedC);
        Make(thabo, baA, Find(ba, 0, ComponentType.Knowledge, MaterialKind.Summative), Scenario.ReassessedVerified);
        Make(thabo, baA, Find(ba, 0, ComponentType.Practical, MaterialKind.Formative), Scenario.AssessedC);
        Make(thabo, baA, Find(ba, 0, ComponentType.Workplace, MaterialKind.Formative), Scenario.Overturned);
        Make(thabo, baA, Find(ba, 1, ComponentType.Knowledge, MaterialKind.Formative), Scenario.Submitted);
        Make(thabo, eucB, Find(euc, 0, ComponentType.Knowledge, MaterialKind.OnlineAssessment), Scenario.VerifiedNyc);
        Make(thabo, eucB, Find(euc, 0, ComponentType.Practical, MaterialKind.Summative), Scenario.Submitted);

        Scenario[] cycle =
        [
            Scenario.VerifiedC, Scenario.Submitted, Scenario.AssessedC, Scenario.VerifiedC, Scenario.Overturned,
            Scenario.Submitted, Scenario.VerifiedNyc, Scenario.AssessedNyc, Scenario.VerifiedC, Scenario.ReassessedVerified,
        ];
        var i = 0;
        foreach (var (email, c) in enrolments)
        {
            if (email == thabo.Email || c.StartDate > now) continue;
            var pool = c.Programme!.Modules.OrderBy(m => m.Order).Take(2).SelectMany(m => m.Materials)
                .Where(m => m.IsOfficial && m.IsAssessment).OrderBy(_ => rnd.Next()).Take(rnd.Next(3, 5));
            foreach (var m in pool) Make(users[email], c, m, cycle[i++ % cycle.Length]);
        }

        var learnersByCohort = enrolments.GroupBy(e => e.Cohort).ToDictionary(g => g.Key, g => g.Select(e => users[e.Email]).ToList());
        SeedClassroom(db, rnd, users, learnersByCohort, [baA, pmA, eucB, baNext]);
        SeedBehaviour(db, users, learnersByCohort);
        SeedMentorship(db, rnd, users, learnersByCohort);

        await db.SaveChangesAsync();
    }

    static StoredFile Pdf(string name, byte[] data, string? by, DateTime? at = null) => new()
    {
        FileName = string.Concat(name.Select(ch => Path.GetInvalidFileNameChars().Contains(ch) ? '-' : ch)),
        ContentType = "application/pdf", Data = data, Size = data.Length, UploadedById = by, UploadedAt = at ?? DateTime.UtcNow,
    };


    // ---------------- Class schedule + attendance ----------------
    static readonly Dictionary<string, string[]> SessionTopics = new()
    {
        ["NQF4-BA"] = ["Business communication", "Office procedures", "Records management", "Customer service", "Meeting administration", "Business ethics", "Basic bookkeeping", "Workplace health & safety"],
        ["NQF5-PM"] = ["Project initiation", "Scope & WBS", "Scheduling & critical path", "Risk management", "Stakeholder engagement", "Budgeting & cost control", "Quality management", "Project closure"],
        ["NQF4-EUC"] = ["Spreadsheets: formulas", "Spreadsheets: charts", "Word processing", "Presentations", "Email etiquette", "Databases intro", "Cyber safety", "Practical assessment prep"],
    };

    static void SeedClassroom(AppDbContext db, Random rnd, Dictionary<string, ApplicationUser> users,
        Dictionary<Cohort, List<ApplicationUser>> learnersByCohort, Cohort[] cohorts)
    {
        var fac1 = users["facilitator@lms.local"]; var fac2 = users["facilitator2@lms.local"];
        var (baA, pmA, eucB, baNext) = (cohorts[0], cohorts[1], cohorts[2], cohorts[3]);
        var timetable = new (Cohort C, DayOfWeek Day, int Hour, int Hours, string Venue, DeliveryMode Mode, ApplicationUser Fac)[]
        {
            (baA, DayOfWeek.Monday, 9, 3, "Room 2A – Braamfontein campus", DeliveryMode.InPerson, fac1),
            (baA, DayOfWeek.Wednesday, 9, 3, "Room 2A – Braamfontein campus", DeliveryMode.InPerson, fac1),
            (pmA, DayOfWeek.Tuesday, 13, 3, "Boardroom 1", DeliveryMode.InPerson, fac2),
            (pmA, DayOfWeek.Thursday, 14, 2, "Microsoft Teams", DeliveryMode.Online, fac2),
            (eucB, DayOfWeek.Wednesday, 13, 3, "Computer Lab 3", DeliveryMode.InPerson, fac1),
            (eucB, DayOfWeek.Friday, 9, 4, "Computer Lab 3", DeliveryMode.InPerson, fac1),
            (baNext, DayOfWeek.Monday, 13, 3, "Room 2A – Braamfontein campus", DeliveryMode.InPerson, fac1),
            (baNext, DayOfWeek.Thursday, 9, 3, "Room 2A – Braamfontein campus", DeliveryMode.InPerson, fac1),
        };
        var today = DateTime.Today;
        var monday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
        var counter = new Dictionary<Cohort, int>();
        var sessions = new List<ClassSession>();
        for (var w = -6; w <= 4; w++)
            foreach (var t in timetable)
            {
                var date = monday.AddDays(7 * w + ((int)t.Day + 6) % 7);
                if (date < t.C.StartDate) continue;
                var n = counter[t.C] = counter.GetValueOrDefault(t.C) + 1;
                var topics = SessionTopics[t.C.Programme!.Code];
                var topic = topics[(n - 1) % topics.Length];
                var s = new ClassSession
                {
                    Cohort = t.C, Title = topic, Topic = $"Session {n}: {topic} – theory, group activity and workplace application.",
                    FacilitatorId = t.Fac.Id, Start = date.AddHours(t.Hour), End = date.AddHours(t.Hour + t.Hours),
                    Venue = t.Venue, Mode = t.Mode,
                };
                sessions.Add(s);
            }
        db.ClassSessions.AddRange(sessions);

        // Registers for past sessions – except the two most recent, so "register not taken" shows up.
        var past = sessions.Where(s => s.End < DateTime.Now).OrderByDescending(s => s.Start).Skip(2);
        string[] absentNotes = ["Sick note provided", "No reason given", "Transport strike", "Family responsibility", "Clinic appointment"];
        foreach (var s in past)
            foreach (var l in learnersByCohort.GetValueOrDefault(s.Cohort!) ?? [])
            {
                // Johan is the "at risk" learner (~60%), Bongani is borderline (~75%), everyone else is healthy.
                var (p, lt, ab) = l.Email switch
                {
                    "johan.botha@lms.local" => (45, 57, 96),
                    "bongani.shabalala@lms.local" => (64, 74, 96),
                    _ => (84, 92, 97),
                };
                var roll = rnd.Next(100);
                var st = roll < p ? AttendanceStatus.Present : roll < lt ? AttendanceStatus.Late : roll < ab ? AttendanceStatus.Absent : AttendanceStatus.Excused;
                db.Attendance.Add(new AttendanceRecord
                {
                    ClassSession = s, LearnerId = l.Id, Status = st, RecordedById = s.FacilitatorId,
                    RecordedAt = DateTime.SpecifyKind(s.End, DateTimeKind.Local).ToUniversalTime(),
                    Note = st switch
                    {
                        AttendanceStatus.Late => $"Arrived {rnd.Next(10, 45)} min late",
                        AttendanceStatus.Absent => absentNotes[rnd.Next(1, absentNotes.Length)],
                        AttendanceStatus.Excused => absentNotes[0],
                        _ => null,
                    },
                });
            }
    }

    // ---------------- Behaviour reports ----------------
    static void SeedBehaviour(AppDbContext db, Dictionary<string, ApplicationUser> users, Dictionary<Cohort, List<ApplicationUser>> byCohort)
    {
        Cohort? CohortOf(string email) => byCohort.Where(kv => kv.Value.Any(u => u.Email == email)).Select(kv => kv.Key).OrderBy(c => c.StartDate).FirstOrDefault();
        var items = new (string Learner, string By, int DaysAgo, BehaviourType Type, string Cat, Severity Sev, string Desc, string? Action, string? Resolution)[]
        {
            ("johan.botha@lms.local", "facilitator@lms.local", 34, BehaviourType.Concern, "Punctuality", Severity.Medium,
                "Johan has arrived late to four of the last six sessions and missed the start of the group activity.", "Verbal reminder given after class; mentor informed.", "Discussed with mentor – transport issue identified; now using the earlier taxi. Punctuality improved."),
            ("johan.botha@lms.local", "facilitator@lms.local", 6, BehaviourType.Concern, "Participation", Severity.High,
                "Absent from three sessions in two weeks without notification. At risk of not meeting the 80% attendance requirement.", "Written warning issued. Meeting with project manager scheduled.", null),
            ("learner@lms.local", "facilitator@lms.local", 21, BehaviourType.Commendation, "Leadership", Severity.Low,
                "Thabo led his group in the customer-service role play and helped two peers who were struggling with the brief.", null, null),
            ("zanele.mthembu@lms.local", "mentor@lms.local", 15, BehaviourType.Commendation, "Workplace performance", Severity.Low,
                "Host employer reports Zanele reorganised the filing system on her own initiative – now used by the whole team.", null, null),
            ("mohammed.essop@lms.local", "facilitator2@lms.local", 40, BehaviourType.Incident, "Conduct", Severity.High,
                "Heated argument with a peer during the risk workshop; raised voices and inappropriate language.", "Both learners separated; incident form completed; disciplinary hearing scheduled.", "Hearing held. Final written warning; both learners apologised and completed a conflict-management session."),
            ("lindiwe.zulu@lms.local", "facilitator2@lms.local", 9, BehaviourType.Commendation, "Teamwork", Severity.Low,
                "Lindiwe coordinated the group WBS exercise and made sure every member contributed.", null, null),
            ("naledi.sithole@lms.local", "facilitator2@lms.local", 12, BehaviourType.Concern, "Participation", Severity.Low,
                "Naledi is quiet in class and has not attempted the practical exercises in the lab.", "Checked in privately – unsure of computer basics. Extra lab time offered.", null),
            ("bongani.shabalala@lms.local", "facilitator@lms.local", 18, BehaviourType.Incident, "Safety", Severity.Medium,
                "Food and drink brought into the computer lab against lab rules; a drink was spilled near a workstation.", "Lab rules re-read to the class; equipment checked – no damage.", "Learner acknowledged the rule; no further incidents."),
            ("ruan.pretorius@lms.local", "mentor2@lms.local", 26, BehaviourType.Concern, "Workplace performance", Severity.Medium,
                "Host employer reports Ruan missed two deadlines for weekly status reports.", "Agreed a reminder system and weekly check-in with workplace supervisor.", null),
            ("chloe.adams@lms.local", "facilitator@lms.local", 4, BehaviourType.Commendation, "Participation", Severity.Low,
                "Excellent presentation on workplace safety – clear, well-researched and confident delivery.", null, null),
            ("precious.ndlovu@lms.local", "facilitator@lms.local", 30, BehaviourType.Concern, "Dress code", Severity.Low,
                "Came to the employer site visit in casual wear despite the formal dress requirement.", "Reminder of dress code ahead of the next site visit.", "Dressed appropriately at the following visit."),
            ("learner@lms.local", "mentor@lms.local", 3, BehaviourType.Concern, "Workplace performance", Severity.Low,
                "Workplace logbook has not been signed off for the last two weeks.", "Thabo to get supervisor sign-off before the next mentor session.", null),
        };
        foreach (var x in items)
        {
            var date = DateTime.Today.AddDays(-x.DaysAgo);
            db.BehaviourReports.Add(new BehaviourReport
            {
                LearnerId = users[x.Learner].Id, Cohort = CohortOf(x.Learner), ReportedById = users[x.By].Id,
                Date = date, Type = x.Type, Category = x.Cat, Severity = x.Sev, Description = x.Desc, ActionTaken = x.Action,
                Resolved = x.Type == BehaviourType.Commendation || x.Resolution != null,
                Resolution = x.Resolution, ResolvedById = x.Resolution != null ? users[x.By].Id : null,
                ResolvedOn = x.Resolution != null ? date.AddDays(7) : null,
            });
        }
    }

    // ---------------- Mentorship logs ----------------
    static void SeedMentorship(AppDbContext db, Random rnd, Dictionary<string, ApplicationUser> users, Dictionary<Cohort, List<ApplicationUser>> byCohort)
    {
        var m1 = users["mentor@lms.local"]; var m2 = users["mentor2@lms.local"];
        string[] topics =
        [
            "Settling into the workplace", "Time management", "Portfolio of evidence progress", "Career goals", "Workplace relationships",
            "Study techniques", "Feedback on assessment", "Personal finances & stipend", "Confidence and presentation skills", "Preparing for summative assessment",
        ];
        string[] notes =
        [
            "Learner is settling in well and gets on with the team. Some anxiety about the upcoming assessment – we went through the assessment guide together.",
            "Discussed balancing workplace tasks with coursework. Learner is behind on two logbook entries but has a plan to catch up this week.",
            "Reviewed assessor feedback together. Learner understood what was missing and is confident about resubmitting.",
            "Talked about long-term goals – interested in moving into a supervisory role. Suggested shadowing the team leader once a week.",
            "Learner raised a concern about transport costs. Referred to the stipend office and shared the bursary contact.",
            "Workplace supervisor joined for the last 15 minutes – positive feedback on attitude and reliability.",
            "Practised the presentation for Friday. Good structure; advised slowing down and using fewer words per slide.",
        ];
        string[] actions =
        [
            "Complete outstanding logbook entries by Friday",
            "Book time with facilitator for extra help on spreadsheets",
            "Ask supervisor to sign off weeks 5–6",
            "Draft a one-page career plan for next session",
            "Submit stipend query form",
            "Rehearse presentation once more with a peer",
        ];
        var learners = byCohort.Where(kv => kv.Key.StartDate <= DateTime.Today).SelectMany(kv => kv.Value).DistinctBy(u => u.Id).ToList();
        for (var li = 0; li < learners.Count; li++)
        {
            var l = learners[li];
            var mentor = li % 2 == 0 ? m1 : m2;
            var count = l.Email == "learner@lms.local" ? 5 : rnd.Next(2, 5);
            var day = rnd.Next(4, 12);
            var logs = new List<MentorshipLog>();
            for (var k = 0; k < count; k++)
            {
                logs.Add(new MentorshipLog
                {
                    MentorId = mentor.Id, LearnerId = l.Id, Date = DateTime.Today.AddDays(-day),
                    DurationMinutes = new[] { 30, 45, 60, 60, 90 }[rnd.Next(5)],
                    Mode = (MeetingMode)rnd.Next(4),
                    Topics = string.Join(", ", topics.OrderBy(_ => rnd.Next()).Take(2)),
                    Notes = notes[rnd.Next(notes.Length)],
                    ActionItems = string.Join("\n", actions.OrderBy(_ => rnd.Next()).Take(rnd.Next(1, 3))),
                    Wellbeing = l.Email == "johan.botha@lms.local" ? rnd.Next(2, 4) : rnd.Next(3, 6),
                });
                day += rnd.Next(12, 22);
            }
            logs[0].NextMeeting = logs[0].Date.AddDays(14);
            db.MentorshipLogs.AddRange(logs);
        }
    }
}
