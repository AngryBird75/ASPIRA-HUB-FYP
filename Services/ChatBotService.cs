using AspiraHub.Data;
using AspiraHub.Models;
using Microsoft.EntityFrameworkCore;

namespace AspiraHub.Services
{
    // Free, rule-based assistant. No external AI API/cost — it matches
    // keywords in the message and answers using the caller's own data
    // from the database, scoped to their role (Student / Company / Admin).
    public class ChatBotService : IChatBotService
    {
        private readonly AppDbContext _db;

        public ChatBotService(AppDbContext db)
        {
            _db = db;
        }

        public async Task<List<ChatMessage>> GetHistoryAsync(int userId)
            => await _db.ChatMessages
                .Where(c => c.user_id == userId)
                .OrderBy(c => c.sent_at)
                .ToListAsync();

        public async Task<ChatMessage> SendMessageAsync(int userId, string role, string userMessage)
        {
            // Save what the user said first.
            _db.ChatMessages.Add(new ChatMessage
            {
                user_id = userId,
                role = "user",
                message = userMessage,
                sent_at = DateTime.Now
            });
            await _db.SaveChangesAsync();

            string reply = role switch
            {
                "Student" => await BuildStudentReplyAsync(userId, userMessage),
                "Company" => await BuildCompanyReplyAsync(userId, userMessage),
                "Admin" => await BuildAdminReplyAsync(userMessage),
                _ => "I'm not sure how to help with that yet."
            };

            var botMsg = new ChatMessage
            {
                user_id = userId,
                role = "bot",
                message = reply,
                sent_at = DateTime.Now
            };
            _db.ChatMessages.Add(botMsg);
            await _db.SaveChangesAsync();

            return botMsg;
        }

        // ── Student ──────────────────────────────────────────────────
        private async Task<string> BuildStudentReplyAsync(int userId, string msg)
        {
            var text = msg.ToLower();
            var profile = await _db.StudentProfiles.FirstOrDefaultAsync(p => p.user_id == userId);
            if (profile == null) return "I couldn't find your student profile. Please complete onboarding first.";

            if (Contains(text, "roadmap", "progress"))
            {
                var roadmaps = await _db.Roadmaps.Where(r => r.student_id == profile.student_id).ToListAsync();
                if (!roadmaps.Any()) return "You don't have a roadmap yet — head to the Roadmap page to generate one for a career you're targeting.";

                var roadmapIds = roadmaps.Select(r => r.roadmap_id).ToList();
                int total = await _db.RoadmapSteps.CountAsync(s => roadmapIds.Contains(s.roadmap_id));
                int done = await _db.RoadmapProgresses.CountAsync(p => p.student_id == profile.student_id && p.status == RoadmapStatus.Completed);
                int pct = total > 0 ? (int)Math.Round((double)done / total * 100) : 0;

                return $"You have {roadmaps.Count} roadmap(s), {done}/{total} steps completed ({pct}% overall). Keep going!";
            }

            if (Contains(text, "skill"))
            {
                var skillNames = await _db.StudentSkills
                    .Where(s => s.student_id == profile.student_id)
                    .Join(_db.Skills, ss => ss.skill_id, s => s.skill_id, (ss, s) => s.skill_name)
                    .ToListAsync();

                return skillNames.Any()
                    ? $"Your listed skills: {string.Join(", ", skillNames)}."
                    : "You haven't added any skills yet — add them from your profile so we can match you to careers and courses.";
            }

            if (Contains(text, "job", "internship", "vacancy"))
            {
                int openJobs = await _db.JobPostings.CountAsync(j => j.status == "Active");
                int myApps = await _db.JobApplications.CountAsync(a => a.student_id == profile.student_id);
                return $"There are currently {openJobs} open job posting(s) on Aspira Hub. You've applied to {myApps} so far — check the Jobs page to browse and apply.";
            }

            if (Contains(text, "course", "recommend", "learn"))
                return "Check the Learning page — it recommends courses based on your skill gaps and interests, pulled straight from our institute catalog.";

            if (Contains(text, "university", "college", "admission"))
                return "Visit the University Recommendations section — it suggests universities that offer programs matching your goal.";

            if (Contains(text, "hello", "hi", "hey", "salam", "assalam"))
                return $"Hi {(await _db.Users.FindAsync(userId))?.name ?? "there"}! Ask me about your roadmap, skills, courses, or job postings.";

            return "I can help with your roadmap progress, skills, course recommendations, university suggestions, or job postings. Try asking about one of those!";
        }

        // ── Company ──────────────────────────────────────────────────
        private async Task<string> BuildCompanyReplyAsync(int userId, string msg)
        {
            var text = msg.ToLower();
            var company = await _db.CompanyProfiles.FirstOrDefaultAsync(c => c.user_id == userId);
            if (company == null) return "I couldn't find your company profile.";

            if (Contains(text, "applicant", "candidate", "application"))
            {
                var myJobIds = await _db.JobPostings
                    .Where(j => j.company_id == company.company_id)
                    .Select(j => j.job_id)
                    .ToListAsync();

                int total = await _db.JobApplications.CountAsync(a => myJobIds.Contains(a.job_id));
                int pending = await _db.JobApplications.CountAsync(a => myJobIds.Contains(a.job_id) && a.status == "Pending");

                return $"You have {total} total application(s) across your job posting(s), {pending} still pending review.";
            }

            if (Contains(text, "job", "posting", "vacancy"))
            {
                int open = await _db.JobPostings.CountAsync(j => j.company_id == company.company_id && j.status == "Active");
                int closed = await _db.JobPostings.CountAsync(j => j.company_id == company.company_id && j.status != "Active");
                return $"You currently have {open} open and {closed} closed job posting(s). Post a new one from the Jobs page.";
            }

            if (Contains(text, "hello", "hi", "hey"))
                return "Hi! Ask me about your job postings or candidate applications.";

            return "I can help with your job postings and candidate applications. Try asking 'how many applicants do I have?'";
        }

        // ── Admin ────────────────────────────────────────────────────
        private async Task<string> BuildAdminReplyAsync(string msg)
        {
            var text = msg.ToLower();

            if (Contains(text, "user", "student", "company", "how many"))
            {
                int students = await _db.StudentProfiles.CountAsync();
                int companies = await _db.CompanyProfiles.CountAsync();
                return $"Platform totals — Students: {students}, Companies: {companies}.";
            }

            if (Contains(text, "job", "posting"))
            {
                int open = await _db.JobPostings.CountAsync(j => j.status == "Active");
                return $"There are currently {open} open job posting(s) across the platform.";
            }

            if (Contains(text, "hello", "hi", "hey"))
                return "Hi! Ask me about platform stats — users, companies, or job postings.";

            return "I can share platform stats: total students, companies, or open job postings. Try asking 'how many students do we have?'";
        }

        private static bool Contains(string text, params string[] keywords)
            => keywords.Any(k => text.Contains(k));
    }
}
