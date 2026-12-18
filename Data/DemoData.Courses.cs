using Lms.Infrastructure;
using Lms.Models;
namespace Lms.Data;

/// <summary>Courses (programmes) → modules → Knowledge / Practical / Workplace materials, with generated PDFs and MCQ quizzes.</summary>
public static partial class DemoData
{
    record Q(string Text, string[] Options, int Correct);

    static readonly Dictionary<string, Q[]> QuizBank = new()
    {
        ["NQF4-BA"] =
        [
            new("Which greeting suits a formal business letter when you don't know the reader's name?", ["Dear Sir/Madam", "Hi there", "Hey team", "Yo"], 0),
            new("What does \"cc\" mean in an email?", ["Carbon copy", "Confidential copy", "Copy confirmed", "Customer contact"], 0),
            new("Minutes of a meeting should mainly record…", ["Decisions and action items", "Every word that was said", "Only who attended", "The chairperson's opinions"], 0),
            new("Which filing method arranges records by date?", ["Chronological", "Alphabetical", "Numerical", "Geographical"], 0),
            new("For how long must most financial records be kept for SARS?", ["5 years", "1 year", "6 months", "20 years"], 0),
            new("The first step when handling a customer complaint is to…", ["Listen and acknowledge the customer", "Offer a refund", "Refer them to a manager", "Explain company policy"], 0),
            new("The source document for a cash sale is a…", ["Till slip / receipt", "Credit note", "Purchase order", "Statement"], 0),
            new("POPIA mainly regulates…", ["The processing of personal information", "Payment of taxes", "Workplace safety", "Employment equity"], 0),
            new("In double-entry bookkeeping every transaction affects…", ["At least two accounts", "Only one account", "Only the bank account", "Only the income statement"], 0),
            new("Which is an example of active listening?", ["Paraphrasing what the customer said", "Planning your reply while they talk", "Interrupting to save time", "Checking your phone"], 0),
        ],
        ["NQF5-PM"] =
        [
            new("A project charter mainly…", ["Formally authorises the project", "Lists every task", "Records daily progress", "Closes the project"], 0),
            new("WBS stands for…", ["Work Breakdown Structure", "Weekly Budget Statement", "Work Based Schedule", "Workflow Baseline System"], 0),
            new("The critical path is…", ["The longest chain of dependent tasks", "The most expensive tasks", "The riskiest tasks", "Tasks done by the project manager"], 0),
            new("A risk with high probability and high impact should be…", ["Prioritised for a response", "Ignored", "Accepted without review", "Recorded only at closure"], 0),
            new("Float (slack) is…", ["How long a task can slip without delaying the project", "Extra budget", "Unused resources", "Overtime"], 0),
            new("A stakeholder register records…", ["Who is affected and their interest and influence", "Only the sponsor", "Supplier invoices", "Team leave"], 0),
            new("Scope creep is…", ["Uncontrolled growth in project scope", "A scheduling tool", "A risk response", "A planned change"], 0),
            new("Earned value compares…", ["Planned work, completed work and actual cost", "Staff salaries", "Risk scores", "Supplier quotes"], 0),
            new("Lessons learned should be captured…", ["Throughout and at the end of the project", "Only at initiation", "Never", "Only if the project fails"], 0),
            new("A milestone has…", ["Zero duration", "The longest duration", "Its own budget", "No dependencies"], 0),
        ],
        ["NQF4-EUC"] =
        [
            new("In a spreadsheet, =SUM(A1:A5)…", ["Adds the values in A1 to A5", "Multiplies them", "Averages them", "Counts them"], 0),
            new("An absolute cell reference looks like…", ["$A$1", "A1", "A$", "#A1"], 0),
            new("Which chart best shows parts of a whole?", ["Pie chart", "Line chart", "Scatter plot", "Histogram"], 0),
            new("Ctrl+Z is used to…", ["Undo", "Save", "Copy", "Zoom"], 0),
            new("A header in a document appears…", ["At the top of every page", "Only on page 1", "In the footnotes", "In the comments"], 0),
            new("A strong password…", ["Is long and mixes character types", "Is your birthday", "Is the same everywhere", "Is \"password123\""], 0),
            new("A phishing email…", ["Tricks you into revealing information or clicking a link", "Is a newsletter", "Is a spam filter", "Is always encrypted"], 0),
            new("BCC is used to…", ["Hide recipients' addresses from each other", "Mark a mail urgent", "Attach large files", "Encrypt a message"], 0),
            new("Good slide design means…", ["Few words per slide and clear visuals", "Full paragraphs", "Many fonts", "Dark text on a dark background"], 0),
            new("VLOOKUP is used to…", ["Find a value in a table and return related data", "Sort data", "Create a chart", "Protect a sheet"], 0),
        ],
    };

    static (Programme Ba, Programme Pm, Programme Euc) SeedCourses(AppDbContext db, ApplicationUser admin, ApplicationUser pieter, ApplicationUser megan)
    {
        var ba = new Programme
        {
            Code = "NQF4-BA", Name = "Business Administration NQF 4",
            Description = "Prepares learners to run the administrative side of a business: communication, records, customer service and basic bookkeeping.",
        };
        var pm = new Programme
        {
            Code = "NQF5-PM", Name = "Project Management NQF 5",
            Description = "Covers the full project life cycle – initiation, planning, scheduling, risk, stakeholders and closure – applied to a live workplace project.",
        };
        var euc = new Programme
        {
            Code = "NQF4-EUC", Name = "End User Computing NQF 4",
            Description = "Practical computer skills for the workplace: spreadsheets, word processing, presentations, email and staying safe online.",
        };
        var modules = new (Programme P, string Code, string Title, int Credits, string Desc)[]
        {
            (ba, "BA-01", "Business communication", 12, "Write and present business documents for different audiences."),
            (ba, "BA-02", "Office administration & records", 15, "Manage diaries, meetings, filing systems and records in line with POPIA."),
            (ba, "BA-03", "Customer service", 10, "Deliver and improve customer service and handle complaints."),
            (ba, "BA-04", "Basic bookkeeping", 12, "Process source documents and record transactions using double entry."),
            (pm, "PM-01", "Project initiation & scope", 14, "Build a business case, charter and work breakdown structure."),
            (pm, "PM-02", "Scheduling & cost control", 16, "Develop a schedule, find the critical path and track costs with earned value."),
            (pm, "PM-03", "Risk & quality management", 12, "Identify, analyse and respond to risks; plan quality."),
            (pm, "PM-04", "Stakeholder engagement & closure", 10, "Engage stakeholders, report progress and close out the project."),
            (euc, "EUC-01", "Spreadsheets", 12, "Use formulas, functions and charts to analyse business data."),
            (euc, "EUC-02", "Word processing", 10, "Produce formal business documents with styles, tables and mail merge."),
            (euc, "EUC-03", "Presentations", 8, "Design and deliver clear, effective presentations."),
            (euc, "EUC-04", "Email & cyber safety", 6, "Use email professionally and protect information online."),
        };

        var order = new Dictionary<Programme, int>();
        foreach (var x in modules)
        {
            var n = order[x.P] = order.GetValueOrDefault(x.P) + 1;
            var mod = new Module { Code = x.Code, Title = x.Title, Credits = x.Credits, Description = x.Desc, Order = n };
            x.P.Modules.Add(mod);
            var due = DateTime.Today.AddDays((n - 2) * 21);
            var facilitator = x.P == pm ? megan : pieter;

            Material Add(ComponentType c, MaterialKind k, string title, string desc, int dueOffset = 0, bool official = true, bool published = true, ApplicationUser? owner = null)
            {
                var m = new Material
                {
                    Component = c, Kind = k, Title = title, Description = desc, IsOfficial = official, Published = published,
                    OwnerId = (owner ?? admin).Id, CreatedAt = DateTime.UtcNow.AddDays(-120 + n * 10),
                    DueDate = k is MaterialKind.Formative or MaterialKind.Summative or MaterialKind.OnlineAssessment ? due.AddDays(dueOffset) : null,
                };
                if (k == MaterialKind.OnlineAssessment)
                {
                    m.PassMark = 60; m.TimeLimitMinutes = 20;
                    var bank = QuizBank[x.P.Code];
                    for (var q = 0; q < 5; q++)
                    {
                        var src = bank[(n * 2 + q + (official ? 0 : 5)) % bank.Length];
                        // Shuffle where the right answer sits so it isn't always "A".
                        var shift = (n + q) % 4;
                        var opts = src.Options.Select((o, i) => (o, i)).OrderBy(t => (t.i + shift) % 4).ToList();
                        m.Questions.Add(new QuizQuestion
                        {
                            Order = q + 1, Text = src.Text, Options = string.Join("\n", opts.Select(t => t.o)),
                            CorrectIndex = opts.FindIndex(t => t.i == src.Correct), Marks = 1,
                        });
                    }
                }
                else
                {
                    var bytes = k == MaterialKind.LearnerGuide || k == MaterialKind.Resource
                        ? GuidePdf(x.P, mod, c, k, title)
                        : AssessmentPdf(x.P, mod, c, k, title);
                    m.File = Pdf($"{mod.Code} {title}.pdf", bytes, m.OwnerId, m.CreatedAt);
                }
                mod.Materials.Add(m);
                return m;
            }

            // Knowledge
            Add(ComponentType.Knowledge, MaterialKind.LearnerGuide, "Knowledge learner guide", $"Theory for {x.Title}: concepts, legislation and worked examples.");
            Add(ComponentType.Knowledge, MaterialKind.Formative, "Knowledge formative assessment", "Short written questions to check your understanding. Download, answer offline and upload.", -7);
            Add(ComponentType.Knowledge, MaterialKind.OnlineAssessment, "Knowledge online quiz", "5 multiple-choice questions, 20 minutes. Pass mark 60%.", -3);
            Add(ComponentType.Knowledge, MaterialKind.Summative, "Knowledge summative assessment", "Final written assessment. Download the paper, write it offline under supervision, then upload your scanned script.", 7);
            // Practical
            Add(ComponentType.Practical, MaterialKind.LearnerGuide, "Practical skills learner guide", "Step-by-step practical activities completed in class or a simulated environment.");
            Add(ComponentType.Practical, MaterialKind.Formative, "Practical task (formative)", "Practise the skill and upload your completed task for feedback.", -2);
            Add(ComponentType.Practical, MaterialKind.Summative, "Practical summative assessment", "Observed practical task with checklist. Download the brief and upload your evidence.", 10);
            // Workplace
            Add(ComponentType.Workplace, MaterialKind.LearnerGuide, "Workplace learner guide & logbook instructions", "What to do at your host employer and how to keep your logbook.");
            Add(ComponentType.Workplace, MaterialKind.Formative, "Workplace logbook", "Record workplace activities weekly; your supervisor signs each page.", 0);
            Add(ComponentType.Workplace, MaterialKind.Summative, "Workplace portfolio of evidence", "Compile your workplace evidence, supervisor reports and reflection.", 14);

            // Facilitators' own materials (first two modules of each course).
            if (n == 1)
            {
                Add(ComponentType.Knowledge, MaterialKind.Resource, "Class slides – week 1", "Slides used in class, with my notes.", official: false, owner: facilitator);
                Add(ComponentType.Knowledge, MaterialKind.OnlineAssessment, "Extra practice quiz", "Optional practice before the online quiz – not for marks.", official: false, owner: facilitator).DueDate = null;
            }
            if (n == 2)
            {
                Add(ComponentType.Knowledge, MaterialKind.Resource, "Class slides – week 4", "Slides from our session on this module.", official: false, owner: facilitator);
                Add(ComponentType.Practical, MaterialKind.Resource, "Revision notes (draft)", "Not shared yet – still being written.", official: false, published: false, owner: facilitator);
            }
        }
        db.Programmes.AddRange(ba, pm, euc);
        return (ba, pm, euc);
    }

    // ---------------- generated PDF content ----------------
    static string CompLabel(ComponentType c) => c switch
    {
        ComponentType.Knowledge => "Knowledge module", ComponentType.Practical => "Practical skills module", _ => "Workplace experience module",
    };

    static byte[] GuidePdf(Programme p, Module m, ComponentType c, MaterialKind k, string title)
    {
        var t = m.Title.ToLower();
        var body = new List<string>
        {
            "# 1. Purpose",
            c switch
            {
                ComponentType.Knowledge => $"This guide covers the knowledge you need for {t}. Read each section before class and complete the activities in your workbook.",
                ComponentType.Practical => $"This guide takes you through the practical skills for {t}. Each activity is done in class or in a simulated office before you are assessed.",
                _ => $"This guide explains what you must do at your host employer for {t}, and how to record it in your logbook.",
            },
            "",
            "# 2. Learning outcomes",
            $"- Explain the key principles of {t}.",
            $"- Apply {t} procedures correctly in a workplace context.",
            "- Use the correct terminology, templates and legislation.",
            "- Reflect on your own performance and identify improvements.",
            "# 3. Content",
            $"3.1 Introduction. {m.Description} In South African workplaces this is guided by organisational policy and relevant legislation such as POPIA and the Basic Conditions of Employment Act.",
            "3.2 Key concepts. Each concept is explained with a worked example from a typical small or medium business. Make notes in the margin and bring questions to class.",
            "3.3 Good practice. Follow the checklist at the end of this section whenever you complete the task at work.",
            "# 4. Activities",
            "Activity 1: Read the case study and answer the reflection questions (30 minutes).",
            "Activity 2: Work in pairs to complete the template provided by your facilitator (45 minutes).",
            "Activity 3: Discuss with your workplace mentor how this is done at your host employer.",
            "# 5. Glossary",
            "Competent: you have shown, with sufficient evidence, that you meet all the outcomes.",
            "Formative assessment: practice assessment for feedback; does not count towards the final result.",
            "Summative assessment: final assessment that counts towards your competence.",
        };
        if (k == MaterialKind.Resource) body.Insert(0, "Facilitator resource - shared by your facilitator to support class sessions.");
        return SimplePdf.Create($"{m.Code} {m.Title}", $"{p.Name} · {CompLabel(c)} · {title}", body);
    }

    static byte[] AssessmentPdf(Programme p, Module m, ComponentType c, MaterialKind k, string title)
    {
        var t = m.Title.ToLower();
        var summative = k == MaterialKind.Summative;
        var body = new List<string>
        {
            "# Instructions to the learner",
            summative ? "Time: 2 hours. Total: 50 marks. Answer ALL questions. Write offline in blue or black ink, then scan and upload your script."
                      : "This is a formative assessment for practice and feedback. Answer all questions and upload your answers by the due date.",
            "Write your full name and ID number on every page. Sign the declaration at the end.",
            "# Section A",
            $"1. Define the main purpose of {t} in a business. (5)",
            $"2. Describe three steps you would follow when carrying out {t} tasks at work. (10)",
            "3. Explain how the relevant legislation affects this work. Give one example. (10)",
        };
        body.AddRange(c switch
        {
            ComponentType.Practical => ["# Section B - Practical task", $"4. Using the template provided, complete the {t} task described in the brief. Attach your completed work. (20)", "5. Reflect: what would you do differently next time? (5)"],
            ComponentType.Workplace => ["# Section B - Workplace evidence", "4. Attach three examples of work you completed at your host employer, each signed by your supervisor. (20)", "5. Attach your supervisor's report and your reflection. (5)"],
            _ => ["# Section B - Case study", $"4. Read the case study and answer: what went wrong and how should {t} have been handled? (20)", "5. Recommend two improvements for the business. (5)"],
        });
        body.AddRange(["", "# Declaration of authenticity", "I declare that this is my own work. Signature: ______________________  Date: ____________"]);
        return SimplePdf.Create($"{m.Code} {title}", $"{p.Name} · {m.Title} · {CompLabel(c)}", body);
    }

    static byte[] LearnerScript(string learner, Material m) => SimplePdf.Create(
        $"Answer script - {learner}", $"{m.Module?.Code} {m.Module?.Title} · {m.Title}",
        [
            "# Question 1",
            "The purpose is to make sure the business runs smoothly, information is accurate and customers and colleagues get what they need on time.",
            "# Question 2",
            "First I check the procedure manual, then I prepare the template and gather the information. Finally I check my work and ask my supervisor to sign it off.",
            "# Question 3",
            "POPIA means personal information must only be used for its purpose and kept safe. For example, client files are locked away and not left on the desk.",
            "# Question 4",
            "In the case study the staff member did not follow the procedure and did not record the decision. It should have been logged and escalated the same day.",
            "# Question 5",
            "1) Train staff on the procedure. 2) Use a checklist so steps are not skipped.",
            "",
            $"Declaration signed: {learner}",
        ]);

    static byte[] MarkedScript(string learner, Material m, bool competent, string feedback, string assessor) => SimplePdf.Create(
        $"MARKED - {learner}", $"{m.Module?.Code} {m.Title} · assessed by {assessor}",
        [
            "# Assessor marking",
            "Q1: 4/5 - good definition, link to customers.",
            "Q2: 8/10 - clear steps; mention the record-keeping step.",
            competent ? "Q3: 8/10 - correct legislation and example." : "Q3: 3/10 - legislation named but not applied to the example.",
            competent ? "Q4: 16/20 - well analysed." : "Q4: 9/20 - analysis too brief; workplace evidence missing.",
            "Q5: 4/5",
            "",
            $"Result: {(competent ? "COMPETENT" : "NOT YET COMPETENT")}",
            $"Feedback: {feedback}",
            $"Assessor: {assessor}",
        ]);
}
