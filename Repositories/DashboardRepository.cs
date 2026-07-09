using AspiraHub.Data;
using AspiraHub.Models;
using AspiraHub.Services;
using AspiraHub.ViewModels.Dashboard;
using Microsoft.EntityFrameworkCore;

namespace AspiraHub.Repositories
{
    public class DashboardRepository : IDashboardRepository
    {
        private readonly AppDbContext _db;
        private readonly IPlatformSettingsService _settings;

        public DashboardRepository(AppDbContext db, IPlatformSettingsService settings)
        {
            _db = db;
            _settings = settings;
        }

        // ══════════════════════════════════════════════
        // STUDENT DASHBOARD
        // ══════════════════════════════════════════════
        public async Task<StudentDashboardVM> GetStudentDashboardAsync(int userId)
        {
            var user = await _db.Users
                .Include(u => u.StudentProfile)
                .FirstOrDefaultAsync(u => u.user_id == userId);

            if (user == null)
                return new StudentDashboardVM();

            var student = user.StudentProfile;
            if (student == null)
                return new StudentDashboardVM { Name = user.name };

            // Skills
            var skills = await _db.StudentSkills
                .Include(ss => ss.User)
                .Where(ss => ss.student_id == student.student_id)
                .Join(_db.Skills,
                      ss => ss.skill_id,
                      s => s.skill_id,
                      (ss, s) => new StudentSkillVM
                      {
                          SkillName = s.skill_name,
                          ProficiencyLevel = ss.proficiency_level
                      })
                .ToListAsync();

            // Courses
            var coursesInProgress = await _db.StudentCourses
                .CountAsync(sc => sc.student_id == student.student_id
                               && sc.status == "Enrolled");
            var coursesCompleted = await _db.StudentCourses
                .CountAsync(sc => sc.student_id == student.student_id
                               && sc.status == "Completed");

            // Roadmaps
            var roadmaps = await _db.Roadmaps
                .Where(r => r.student_id == student.student_id)
                .ToListAsync();

            int roadmapProgress = 0;
            if (roadmaps.Any())
            {
                var roadmapIds = roadmaps.Select(r => r.roadmap_id).ToList();
                var totalSteps = await _db.RoadmapSteps
                    .CountAsync(rs => roadmapIds.Contains(rs.roadmap_id));
                var doneSteps = await _db.RoadmapProgresses
                    .CountAsync(rp => rp.student_id == student.student_id
                                   && rp.status == "Completed");
                roadmapProgress = totalSteps > 0
                    ? (int)Math.Round((double)doneSteps / totalSteps * 100)
                    : 0;
            }

            // Jobs
            var matchedJobs = await _db.JobMatchings
                .CountAsync(jm => jm.student_id == student.student_id);
            var appliedJobs = await _db.JobApplications
                .CountAsync(ja => ja.student_id == student.student_id);

            // Top matched jobs
            var topJobs = await _db.JobMatchings
                .Where(jm => jm.student_id == student.student_id)
                .OrderByDescending(jm => jm.match_score)
                .Take(3)
                .Include(jm => jm.JobPosting)
                    .ThenInclude(jp => jp.Company)
                .Select(jm => new MatchedJobVM
                {
                    JobId = jm.job_id,
                    Title = jm.JobPosting.title,
                    Company = jm.JobPosting.Company.company_name,
                    Location = jm.JobPosting.location ?? "",
                    MatchScore = jm.match_score ?? 0,
                    JobType = jm.JobPosting.job_type ?? "",
                    Deadline = jm.JobPosting.deadline
                })
                .ToListAsync();

            // Notifications
            var notifs = await _db.Notifications
                .Where(n => n.user_id == userId)
                .OrderByDescending(n => n.created_at)
                .Take(5)
                .ToListAsync();
            var unread = notifs.Count(n => !n.is_read);

            // Announcements
            var announcements = await _db.Announcements
                .Where(a => a.is_active
                         && (a.target_role == null
                          || a.target_role == "Student"
                          || a.target_role == "All")
                         && (a.expires_at == null || a.expires_at > DateTime.Now))
                .OrderByDescending(a => a.published_at)
                .Take(3)
                .ToListAsync();

            return new StudentDashboardVM
            {
                Name = user.name,
                UniqueKey = user.unique_key ?? "",
                EducationLevel = student.education_level ?? "",
                UniversityName = student.university_name ?? "",
                Program = student.program ?? "",
                Interests = student.interests ?? "",
                Goal = student.goal ?? "",
                ProfileCompletion = student.profile_completion,
                ProfilePicture = user.profile_picture,
                Skills = skills,
                CoursesInProgress = coursesInProgress,
                CoursesCompleted = coursesCompleted,
                TotalRoadmaps = roadmaps.Count,
                RoadmapProgress = roadmapProgress,
                MatchedJobs = matchedJobs,
                AppliedJobs = appliedJobs,
                TopMatchedJobs = topJobs,
                UnreadNotifications = unread,
                RecentNotifications = notifs,
                Announcements = announcements
            };
        }

        // ══════════════════════════════════════════════
        // COMPANY DASHBOARD
        // ══════════════════════════════════════════════
        public async Task<CompanyDashboardVM> GetCompanyDashboardAsync(int userId)
        {
            var user = await _db.Users
                .Include(u => u.CompanyProfile)
                .FirstOrDefaultAsync(u => u.user_id == userId);

            if (user?.CompanyProfile == null)
                return new CompanyDashboardVM();

            var company = user.CompanyProfile;

            // Jobs
            var jobs = await _db.JobPostings
                .Where(j => j.company_id == company.company_id)
                .OrderByDescending(j => j.posted_date)
                .ToListAsync();

            var activeJobs = jobs.Count(j => j.status == "Active");
            var totalViews = jobs.Sum(j => j.views_count);
            var totalApplications = jobs.Sum(j => j.applications_count);
            var pendingApplications = await _db.JobApplications
                .Where(ja => jobs.Select(j => j.job_id).Contains(ja.job_id)
                          && ja.status == "Pending")
                .CountAsync();

            // Jobs list VM
            var jobsVM = jobs.Take(10).Select(j => new CompanyJobVM
            {
                JobId = j.job_id,
                Title = j.title,
                Location = j.location ?? "",
                JobType = j.job_type ?? "",
                Status = j.status,
                Views = j.views_count,
                Applications = j.applications_count,
                Deadline = j.deadline,
                PostedDate = j.posted_date
            }).ToList();

            // Recent Applications
            var recentApps = await _db.JobApplications
                .Where(ja => jobs.Select(j => j.job_id).Contains(ja.job_id))
                .OrderByDescending(ja => ja.applied_at)
                .Take(5)
                .Include(ja => ja.Student)
                    .ThenInclude(s => s.User)
                .Include(ja => ja.JobPosting)
                .Select(ja => new RecentApplicationVM
                {
                    ApplicationId = ja.application_id,
                    StudentName = ja.Student.User.name,
                    JobTitle = ja.JobPosting.title,
                    Status = ja.status,
                    AppliedAt = ja.applied_at,
                    ResumeUrl = ja.resume_url
                })
                .ToListAsync();

            // Notifications
            var notifs = await _db.Notifications
                .Where(n => n.user_id == userId)
                .OrderByDescending(n => n.created_at)
                .Take(5)
                .ToListAsync();

            return new CompanyDashboardVM
            {
                CompanyName = company.company_name,
                Industry = company.industry ?? "",
                Location = company.location ?? "",
                LogoUrl = company.logo_url,
                IsVerified = company.is_verified,
                TotalJobs = jobs.Count,
                ActiveJobs = activeJobs,
                TotalApplications = totalApplications,
                PendingApplications = pendingApplications,
                TotalViews = totalViews,
                Jobs = jobsVM,
                RecentApplications = recentApps,
                UnreadNotifications = notifs.Count(n => !n.is_read),
                RecentNotifications = notifs
            };
        }

        // ══════════════════════════════════════════════
        // ADMIN DASHBOARD
        // ══════════════════════════════════════════════
        public async Task<AdminDashboardVM> GetAdminDashboardAsync()
        {
            var totalUsers = await _db.Users.CountAsync();
            var students = await _db.Users.CountAsync(u => u.role == "Student");
            var companies = await _db.Users.CountAsync(u => u.role == "Company");
            var admins = await _db.Users.CountAsync(u => u.role == "Admin");
            var totalJobs = await _db.JobPostings.CountAsync();
            var totalApps = await _db.JobApplications.CountAsync();
            var totalCareers = await _db.Careers.CountAsync();
            var totalSkills = await _db.Skills.CountAsync();
            var activeAnnouncements = await _db.Announcements
                .CountAsync(a => a.is_active);

            // Recent Users
            var recentUsers = await _db.Users
                .OrderByDescending(u => u.created_at)
                .Take(8)
                .Select(u => new RecentUserVM
                {
                    UserId = u.user_id,
                    Name = u.name,
                    Email = u.email,
                    Role = u.role,
                    IsActive = u.is_active,
                    CreatedAt = u.created_at
                })
                .ToListAsync();

            // Recent Jobs
            var recentJobs = await _db.JobPostings
                .OrderByDescending(j => j.posted_date)
                .Take(5)
                .Include(j => j.Company)
                .Select(j => new AdminJobVM
                {
                    JobId = j.job_id,
                    Title = j.title,
                    Company = j.Company.company_name,
                    Status = j.status,
                    Applications = j.applications_count,
                    PostedDate = j.posted_date
                })
                .ToListAsync();

            // Announcements
            var announcements = await _db.Announcements
                .OrderByDescending(a => a.published_at)
                .Take(5)
                .ToListAsync();

            // Admin Logs
            var logs = await _db.AdminLogs
                .OrderByDescending(l => l.created_at)
                .Take(8)
                .ToListAsync();

            // Customer / Business Analytics
            var analytics = await GetAdminAnalyticsAsync(students, companies);

            // Careers & Roadmaps (management feature — mirrors sidebar nav item)
            var templateCountsByCareer = await _db.RoadmapTemplates
                .Where(t => t.career_id != null)
                .GroupBy(t => t.career_id)
                .Select(g => new { CareerId = g.Key, Count = g.Count() })
                .ToListAsync();

            var skillCountsByCareer = await _db.CareerSkills
                .GroupBy(cs => cs.career_id)
                .Select(g => new { CareerId = g.Key, Count = g.Count() })
                .ToListAsync();

            var careers = await _db.Careers
                .OrderByDescending(c => c.career_id)
                .Take(8)
                .Select(c => new AdminCareerVM
                {
                    CareerId = c.career_id,
                    Title = c.title,
                    DemandLevel = c.demand_level ?? "N/A",
                    Scope = c.scope ?? "N/A",
                    AverageSalary = c.average_salary
                })
                .ToListAsync();

            foreach (var c in careers)
            {
                c.RoadmapTemplatesCount = templateCountsByCareer
                    .FirstOrDefault(t => t.CareerId == c.CareerId)?.Count ?? 0;
                c.SkillsCount = skillCountsByCareer
                    .FirstOrDefault(s => s.CareerId == c.CareerId)?.Count ?? 0;
            }

            var totalRoadmapTemplates = await _db.RoadmapTemplates.CountAsync();
            var activeRoadmapTemplates = await _db.RoadmapTemplates.CountAsync(t => t.is_active);

            return new AdminDashboardVM
            {
                TotalUsers = totalUsers,
                TotalStudents = students,
                TotalCompanies = companies,
                TotalJobs = totalJobs,
                TotalApplications = totalApps,
                TotalCareers = totalCareers,
                TotalSkills = totalSkills,
                ActiveAnnouncements = activeAnnouncements,
                RecentUsers = recentUsers,
                RecentJobs = recentJobs,
                Announcements = announcements,
                RecentLogs = logs,
                StudentCount = students,
                CompanyCount = companies,
                AdminCount = admins,
                Analytics = analytics,
                Careers = careers,
                TotalRoadmapTemplates = totalRoadmapTemplates,
                ActiveRoadmapTemplates = activeRoadmapTemplates
            };
        }

        // ══════════════════════════════════════════════
        // ADMIN ANALYTICS — Conversion / Retention / Churn / CPA / CLV
        // ══════════════════════════════════════════════
        private async Task<AdminAnalyticsVM> GetAdminAnalyticsAsync(int totalStudents, int totalCompanies)
        {
            var now = DateTime.Now;
            var periodStart = now.AddDays(-30);

            // ── 1) CONVERSION RATE ──────────────────────────────
            // Conversion Rate (%) = (Users who took the key action / Total Users in that segment) × 100
            // Student "conversion"  = applied to at least 1 job
            // Company "conversion"  = posted at least 1 job
            var convertedStudents = await _db.JobApplications
                .Select(a => a.student_id)
                .Distinct()
                .CountAsync();

            var convertedCompanies = await _db.JobPostings
                .Select(j => j.company_id)
                .Distinct()
                .CountAsync();

            double studentConversion = totalStudents > 0
                ? Math.Round((double)convertedStudents / totalStudents * 100, 2)
                : 0;
            double companyConversion = totalCompanies > 0
                ? Math.Round((double)convertedCompanies / totalCompanies * 100, 2)
                : 0;

            int totalSegmentUsers = totalStudents + totalCompanies;
            int totalConverted = convertedStudents + convertedCompanies;
            double overallConversion = totalSegmentUsers > 0
                ? Math.Round((double)totalConverted / totalSegmentUsers * 100, 2)
                : 0;

            // ── 2) RETENTION & CHURN RATE (last 30 days vs prior) ──
            // Users At Period Start   = accounts created before the last 30-day window began
            // Retained Users          = of those, the ones still active (is_active = true) today
            // Retention Rate (%)      = (Retained Users / Users At Period Start) × 100
            // Churn Rate (%)          = 100 − Retention Rate
            //                         = (Churned Users / Users At Period Start) × 100
            var usersAtPeriodStart = await _db.Users
                .CountAsync(u => u.created_at <= periodStart);

            var retainedUsers = await _db.Users
                .CountAsync(u => u.created_at <= periodStart && u.is_active);

            var churnedUsers = await _db.Users
                .CountAsync(u => u.created_at <= periodStart && !u.is_active);

            double retentionRate = usersAtPeriodStart > 0
                ? Math.Round((double)retainedUsers / usersAtPeriodStart * 100, 2)
                : 100; // no prior cohort yet -> nothing to lose
            double churnRate = usersAtPeriodStart > 0
                ? Math.Round((double)churnedUsers / usersAtPeriodStart * 100, 2)
                : 0;

            // ── 3) NEW CUSTOMERS ACQUIRED (last 30 days) ──
            var newCustomers = await _db.Users.CountAsync(u => u.created_at > periodStart);

            // ── 4) CPA — Cost Per (Customer) Acquisition ──
            // CPA = Total Marketing Spend / Number of New Customers Acquired
            var settings = await _settings.GetSettingsAsync();
            double cpa = newCustomers > 0
                ? Math.Round(settings.MarketingSpend / newCustomers, 2)
                : 0;

            // ── 5) CLV — Customer Lifetime Value ──
            // Avg Customer Lifespan (months) = 1 / Monthly Churn Rate (decimal)
            // CLV = Avg Revenue Per Customer × Avg Customer Lifespan (months)
            double monthlyChurnDecimal = churnRate / 100.0;
            double avgLifespanMonths = monthlyChurnDecimal > 0
                ? Math.Round(1.0 / monthlyChurnDecimal, 2)
                : 0; // churn is 0% -> lifespan effectively undefined/very long
            double clv = avgLifespanMonths > 0
                ? Math.Round(settings.AvgRevenuePerCustomer * avgLifespanMonths, 2)
                : settings.AvgRevenuePerCustomer * 24; // fallback assumption: 24-month lifespan when churn is 0

            // ── 6) 6-MONTH TREND DATA (for charts) ──
            var monthLabels = new List<string>();
            var newStudentsPerMonth = new List<int>();
            var newCompaniesPerMonth = new List<int>();
            var applicationsPerMonth = new List<int>();

            for (int i = 5; i >= 0; i--)
            {
                var monthStart = new DateTime(now.Year, now.Month, 1).AddMonths(-i);
                var monthEnd = monthStart.AddMonths(1);

                monthLabels.Add(monthStart.ToString("MMM yyyy"));

                newStudentsPerMonth.Add(await _db.Users.CountAsync(u =>
                    u.role == "Student" && u.created_at >= monthStart && u.created_at < monthEnd));

                newCompaniesPerMonth.Add(await _db.Users.CountAsync(u =>
                    u.role == "Company" && u.created_at >= monthStart && u.created_at < monthEnd));

                applicationsPerMonth.Add(await _db.JobApplications.CountAsync(a =>
                    a.applied_at >= monthStart && a.applied_at < monthEnd));
            }

            return new AdminAnalyticsVM
            {
                ConversionRate = overallConversion,
                StudentConversionRate = studentConversion,
                CompanyConversionRate = companyConversion,

                RetentionRate = retentionRate,
                ChurnRate = churnRate,

                CPA = cpa,
                CLV = clv,
                AvgCustomerLifespanMonths = avgLifespanMonths,

                TotalStudents = totalStudents,
                TotalCompanies = totalCompanies,
                ConvertedStudents = convertedStudents,
                ConvertedCompanies = convertedCompanies,

                UsersAtPeriodStart = usersAtPeriodStart,
                NewCustomersLast30Days = newCustomers,
                RetainedUsers = retainedUsers,
                ChurnedUsersLast30Days = churnedUsers,

                MarketingSpend = settings.MarketingSpend,
                AvgRevenuePerCustomer = settings.AvgRevenuePerCustomer,

                MonthLabels = monthLabels,
                NewStudentsPerMonth = newStudentsPerMonth,
                NewCompaniesPerMonth = newCompaniesPerMonth,
                ApplicationsPerMonth = applicationsPerMonth
            };
        }

        // ══════════════════════════════════════════════
        // SHARED
        // ══════════════════════════════════════════════
        public async Task<List<Notification>> GetNotificationsAsync(int userId, int take = 5)
            => await _db.Notifications
                .Where(n => n.user_id == userId)
                .OrderByDescending(n => n.created_at)
                .Take(take)
                .ToListAsync();

        public async Task MarkNotificationReadAsync(int notifId, int userId)
        {
            var notif = await _db.Notifications.FindAsync(notifId);
            // Only the owning user may mark their own notification as read.
            if (notif != null && notif.user_id == userId)
            {
                notif.is_read = true;
                await _db.SaveChangesAsync();
            }
        }

        public async Task<int> GetUnreadCountAsync(int userId)
            => await _db.Notifications
                .CountAsync(n => n.user_id == userId && !n.is_read);
    }
}