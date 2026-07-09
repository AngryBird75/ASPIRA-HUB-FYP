using AspiraHub.Repositories;
using AspiraHub.Data;
using AspiraHub.Models;
using AspiraHub.Services;
using AspiraHub.ViewModels.Dashboard;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AspiraHub.Controllers
{
    public class AdminDashboardController : Controller
    {
        private readonly IDashboardRepository _repo;
        private readonly AppDbContext _db;
        private readonly IPlatformSettingsService _settings;

        public AdminDashboardController(IDashboardRepository repo, AppDbContext db, IPlatformSettingsService settings)
        {
            _repo = repo;
            _db = db;
            _settings = settings;
        }

        public async Task<IActionResult> Index()
        {
            if (!IsAdmin()) return RedirectToAction("Login", "Auth");

            var vm = await _repo.GetAdminDashboardAsync();
            return View(vm);
        }

        public class UserIdRequest { public int UserId { get; set; } }

        // Toggle User Active/Inactive
        [HttpPost]
        public async Task<IActionResult> ToggleUser([FromBody] UserIdRequest req)
        {
            if (!IsAdmin()) return Unauthorized();
            if (req == null) return Json(new { success = false, message = "Invalid request" });

            var user = await _db.Users.FindAsync(req.UserId);
            if (user == null) return Json(new { success = false, message = "User not found" });

            user.is_active = !user.is_active;
            await _db.SaveChangesAsync();

            // Log
            _db.AdminLogs.Add(new AdminLog
            {
                admin_id = GetUserId(),
                action = user.is_active ? "Activated User" : "Deactivated User",
                target_table = "Users",
                target_id = req.UserId,
                details = $"User {user.name} ({user.role}) status changed",
                created_at = DateTime.Now
            });
            await _db.SaveChangesAsync();

            return Json(new { success = true, isActive = user.is_active });
        }

        public class AddAnnouncementRequest
        {
            public string Title { get; set; } = "";
            public string Content { get; set; } = "";
            public string TargetRole { get; set; } = "";
        }

        // Add Announcement
        [HttpPost]
        public async Task<IActionResult> AddAnnouncement([FromBody] AddAnnouncementRequest req)
        {
            if (!IsAdmin()) return Unauthorized();
            if (req == null || string.IsNullOrWhiteSpace(req.Title))
                return Json(new { success = false, message = "Title is required" });

            _db.Announcements.Add(new Announcement
            {
                admin_id = GetUserId(),
                title = req.Title,
                content = req.Content,
                // The "All Users" option in the form sends an empty string,
                // but the DB's CK_Announcements_Role constraint only allows
                // 'Student' / 'Company' / NULL — not "". NULL is what the
                // rest of the app already treats as "all users" (see the
                // `ann.target_role ?? "All"` display logic).
                target_role = string.IsNullOrWhiteSpace(req.TargetRole) ? null : req.TargetRole,
                is_active = true,
                published_at = DateTime.Now
            });
            await _db.SaveChangesAsync();

            return Json(new { success = true });
        }

        public class IdRequest { public int Id { get; set; } }

        // Delete Announcement
        [HttpPost]
        public async Task<IActionResult> DeleteAnnouncement([FromBody] IdRequest req)
        {
            if (!IsAdmin()) return Unauthorized();
            if (req == null) return Json(new { success = false, message = "Invalid request" });

            var ann = await _db.Announcements.FindAsync(req.Id);
            if (ann != null)
            {
                ann.is_active = false;
                await _db.SaveChangesAsync();
            }
            return Json(new { success = true });
        }

        public class MetricsSettingsRequest
        {
            public double MarketingSpend { get; set; }
            public double AvgRevenuePerCustomer { get; set; }
        }

        // Update the assumptions used by the CPA / CLV formulas
        // (Marketing Spend + Avg Revenue per Customer)
        [HttpPost]
        public async Task<IActionResult> UpdateMetricsSettings([FromBody] MetricsSettingsRequest request)
        {
            if (!IsAdmin()) return Unauthorized();
            if (request == null) return Json(new { success = false, message = "Invalid request" });

            if (request.MarketingSpend < 0 || request.AvgRevenuePerCustomer < 0)
                return Json(new { success = false, message = "Values cannot be negative" });

            await _settings.SaveSettingsAsync(new PlatformSettings
            {
                MarketingSpend = request.MarketingSpend,
                AvgRevenuePerCustomer = request.AvgRevenuePerCustomer
            });

            _db.AdminLogs.Add(new AdminLog
            {
                admin_id = GetUserId(),
                action = "Updated Analytics Assumptions",
                target_table = "PlatformSettings",
                details = $"Marketing Spend = {request.MarketingSpend}, Avg Revenue/Customer = {request.AvgRevenuePerCustomer}",
                created_at = DateTime.Now
            });
            await _db.SaveChangesAsync();

            return Json(new { success = true });
        }

        // ══════════════════════════════════════════════
        // USERS MANAGEMENT PAGE
        // ══════════════════════════════════════════════
        public async Task<IActionResult> Users(string? search, string? role, int page = 1)
        {
            if (!IsAdmin()) return RedirectToAction("Login", "Auth");

            const int pageSize = 15;
            var query = _db.Users.AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
            {
                var s = search.Trim().ToLower();
                query = query.Where(u => u.name.ToLower().Contains(s) || u.email.ToLower().Contains(s));
            }
            if (!string.IsNullOrWhiteSpace(role) && role != "All")
            {
                query = query.Where(u => u.role == role);
            }

            int totalCount = await query.CountAsync();

            var users = await query
                .OrderByDescending(u => u.created_at)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(u => new AdminUserRowVM
                {
                    UserId = u.user_id,
                    Name = u.name,
                    Email = u.email,
                    Role = u.role,
                    IsActive = u.is_active,
                    CreatedAt = u.created_at,
                    UniqueKey = u.unique_key
                })
                .ToListAsync();

            var vm = new AdminUsersListVM
            {
                Users = users,
                Search = search ?? "",
                RoleFilter = role ?? "All",
                Page = page,
                PageSize = pageSize,
                TotalCount = totalCount
            };

            return View(vm);
        }

        public class ChangeRoleRequest { public int UserId { get; set; } public string NewRole { get; set; } = ""; }

        // Change a user's role (Student / Company / Admin)
        [HttpPost]
        public async Task<IActionResult> ChangeUserRole([FromBody] ChangeRoleRequest req)
        {
            if (!IsAdmin()) return Unauthorized();
            if (req == null || req.NewRole is not ("Student" or "Company" or "Admin"))
                return Json(new { success = false, message = "Invalid role" });

            var user = await _db.Users.FindAsync(req.UserId);
            if (user == null) return Json(new { success = false, message = "User not found" });

            var oldRole = user.role;
            var newRole = req.NewRole;
            if (oldRole == newRole) return Json(new { success = true });

            user.role = newRole;
            await _db.SaveChangesAsync();

            _db.AdminLogs.Add(new AdminLog
            {
                admin_id = GetUserId(),
                action = "Changed User Role",
                target_table = "Users",
                target_id = req.UserId,
                details = $"{user.name}: {oldRole} → {newRole}",
                created_at = DateTime.Now
            });
            await _db.SaveChangesAsync();

            return Json(new { success = true });
        }

        // Permanently delete a user and all their dependent data
        [HttpPost]
        public async Task<IActionResult> DeleteUser([FromBody] UserIdRequest req)
        {
            if (!IsAdmin()) return Unauthorized();
            if (req == null) return Json(new { success = false, message = "Invalid request" });

            int userId = req.UserId;

            if (userId == GetUserId())
                return Json(new { success = false, message = "You cannot delete your own account while logged in." });

            var user = await _db.Users
                .Include(u => u.StudentProfile)
                .Include(u => u.CompanyProfile)
                .FirstOrDefaultAsync(u => u.user_id == userId);

            if (user == null) return Json(new { success = false, message = "User not found" });

            var name = user.name;
            var role = user.role;

            using var tx = await _db.Database.BeginTransactionAsync();
            try
            {
                if (user.StudentProfile != null)
                {
                    int sid = user.StudentProfile.student_id;
                    var roadmapIds = await _db.Roadmaps.Where(r => r.student_id == sid).Select(r => r.roadmap_id).ToListAsync();

                    _db.RoadmapProgresses.RemoveRange(_db.RoadmapProgresses.Where(rp => rp.student_id == sid));
                    _db.RoadmapSteps.RemoveRange(_db.RoadmapSteps.Where(rs => roadmapIds.Contains(rs.roadmap_id)));
                    _db.Roadmaps.RemoveRange(_db.Roadmaps.Where(r => r.student_id == sid));
                    _db.JobApplications.RemoveRange(_db.JobApplications.Where(a => a.student_id == sid));
                    _db.JobMatchings.RemoveRange(_db.JobMatchings.Where(m => m.student_id == sid));
                    _db.StudentSkills.RemoveRange(_db.StudentSkills.Where(ss => ss.student_id == sid));
                    _db.StudentCourses.RemoveRange(_db.StudentCourses.Where(sc => sc.student_id == sid));
                    _db.SkillGapAnalyses.RemoveRange(_db.SkillGapAnalyses.Where(g => g.student_id == sid));
                    _db.CareerComparisons.RemoveRange(_db.CareerComparisons.Where(c => c.student_id == sid));
                }

                if (user.CompanyProfile != null)
                {
                    int cid = user.CompanyProfile.company_id;
                    var jobIds = await _db.JobPostings.Where(j => j.company_id == cid).Select(j => j.job_id).ToListAsync();

                    _db.JobApplications.RemoveRange(_db.JobApplications.Where(a => jobIds.Contains(a.job_id)));
                    _db.JobSkills.RemoveRange(_db.JobSkills.Where(js => jobIds.Contains(js.job_id)));
                    _db.JobMatchings.RemoveRange(_db.JobMatchings.Where(m => jobIds.Contains(m.job_id)));
                    _db.JobPostings.RemoveRange(_db.JobPostings.Where(j => j.company_id == cid));
                }

                _db.SavedItems.RemoveRange(_db.SavedItems.Where(si => si.user_id == userId));
                _db.Notifications.RemoveRange(_db.Notifications.Where(n => n.user_id == userId));
                _db.ChatMessages.RemoveRange(_db.ChatMessages.Where(c => c.user_id == userId));
                _db.PasswordResets.RemoveRange(_db.PasswordResets.Where(p => p.user_id == userId));

                _db.Users.Remove(user);
                await _db.SaveChangesAsync();

                _db.AdminLogs.Add(new AdminLog
                {
                    admin_id = GetUserId(),
                    action = "Deleted User",
                    target_table = "Users",
                    target_id = userId,
                    details = $"Permanently deleted {name} ({role}) and all related data",
                    created_at = DateTime.Now
                });
                await _db.SaveChangesAsync();

                await tx.CommitAsync();
                return Json(new { success = true });
            }
            catch (Exception)
            {
                await tx.RollbackAsync();
                return Json(new { success = false, message = "Could not delete this user — please try again or deactivate the account instead." });
            }
        }

        // ══════════════════════════════════════════════
        // COMPANIES MANAGEMENT PAGE
        // ══════════════════════════════════════════════
        public async Task<IActionResult> Companies(string? search, string? verified, int page = 1)
        {
            if (!IsAdmin()) return RedirectToAction("Login", "Auth");

            const int pageSize = 15;
            var query = _db.CompanyProfiles.Include(c => c.User).AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
            {
                var s = search.Trim().ToLower();
                query = query.Where(c => c.company_name.ToLower().Contains(s)
                                       || c.User.email.ToLower().Contains(s));
            }
            if (verified == "Verified") query = query.Where(c => c.is_verified);
            else if (verified == "Unverified") query = query.Where(c => !c.is_verified);

            int totalCount = await query.CountAsync();

            var companies = await query
                .OrderByDescending(c => c.User.created_at)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(c => new AdminCompanyRowVM
                {
                    CompanyId = c.company_id,
                    UserId = c.user_id,
                    CompanyName = c.company_name,
                    Email = c.User.email,
                    Industry = c.industry,
                    Location = c.location,
                    LogoUrl = c.logo_url,
                    IsVerified = c.is_verified,
                    IsActive = c.User.is_active,
                    CreatedAt = c.User.created_at,
                    JobsCount = _db.JobPostings.Count(j => j.company_id == c.company_id)
                })
                .ToListAsync();

            var vm = new AdminCompaniesListVM
            {
                Companies = companies,
                Search = search ?? "",
                VerifiedFilter = verified ?? "All",
                Page = page,
                PageSize = pageSize,
                TotalCount = totalCount
            };

            return View(vm);
        }

        // Click on a company opens its full detail page
        public async Task<IActionResult> CompanyDetail(int id)
        {
            if (!IsAdmin()) return RedirectToAction("Login", "Auth");

            var company = await _db.CompanyProfiles.Include(c => c.User)
                .FirstOrDefaultAsync(c => c.company_id == id);
            if (company == null) return NotFound();

            var jobs = await _db.JobPostings
                .Where(j => j.company_id == id)
                .OrderByDescending(j => j.posted_date)
                .Select(j => new AdminCompanyJobRowVM
                {
                    JobId = j.job_id,
                    Title = j.title,
                    Status = j.status,
                    Applications = j.applications_count,
                    Views = j.views_count,
                    PostedDate = j.posted_date
                })
                .ToListAsync();

            var vm = new AdminCompanyDetailVM
            {
                CompanyId = company.company_id,
                UserId = company.user_id,
                CompanyName = company.company_name,
                Email = company.User.email,
                Industry = company.industry,
                Location = company.location,
                Description = company.description,
                Website = company.website,
                LogoUrl = company.logo_url,
                EmployeeCount = company.employee_count,
                FoundedYear = company.founded_year,
                IsVerified = company.is_verified,
                IsActive = company.User.is_active,
                CreatedAt = company.User.created_at,
                UniqueKey = company.User.unique_key,
                Jobs = jobs
            };

            return View(vm);
        }

        public class CompanyIdRequest { public int CompanyId { get; set; } }

        // Toggle a company's verified badge (Verify / Unverify)
        [HttpPost]
        public async Task<IActionResult> ToggleVerifyCompany([FromBody] CompanyIdRequest req)
        {
            if (!IsAdmin()) return Unauthorized();
            if (req == null) return Json(new { success = false, message = "Invalid request" });

            var company = await _db.CompanyProfiles.FindAsync(req.CompanyId);
            if (company == null) return Json(new { success = false, message = "Company not found" });

            company.is_verified = !company.is_verified;
            await _db.SaveChangesAsync();

            _db.AdminLogs.Add(new AdminLog
            {
                admin_id = GetUserId(),
                action = company.is_verified ? "Verified Company" : "Unverified Company",
                target_table = "CompanyProfiles",
                target_id = req.CompanyId,
                details = $"Company '{company.company_name}' verification → {company.is_verified}",
                created_at = DateTime.Now
            });
            await _db.SaveChangesAsync();

            return Json(new { success = true, isVerified = company.is_verified });
        }

        // ══════════════════════════════════════════════
        // JOBS MANAGEMENT PAGE
        // ══════════════════════════════════════════════
        public async Task<IActionResult> Jobs(string? search, string? status, int page = 1)
        {
            if (!IsAdmin()) return RedirectToAction("Login", "Auth");

            const int pageSize = 15;
            var query = _db.JobPostings.Include(j => j.Company).AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
            {
                var s = search.Trim().ToLower();
                query = query.Where(j => j.title.ToLower().Contains(s)
                                       || j.Company.company_name.ToLower().Contains(s));
            }
            if (!string.IsNullOrWhiteSpace(status) && status != "All")
            {
                query = query.Where(j => j.status == status);
            }

            int totalCount = await query.CountAsync();

            var jobs = await query
                .OrderByDescending(j => j.posted_date)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(j => new AdminJobRowVM
                {
                    JobId = j.job_id,
                    Title = j.title,
                    Company = j.Company.company_name,
                    JobType = j.job_type ?? "",
                    Location = j.location ?? "",
                    Status = j.status,
                    Views = j.views_count,
                    Applications = j.applications_count,
                    PostedDate = j.posted_date,
                    Deadline = j.deadline
                })
                .ToListAsync();

            var vm = new AdminJobsListVM
            {
                Jobs = jobs,
                Search = search ?? "",
                StatusFilter = status ?? "All",
                Page = page,
                PageSize = pageSize,
                TotalCount = totalCount
            };

            return View(vm);
        }

        public class JobIdRequest { public int JobId { get; set; } }

        // Toggle a job posting between Active / Closed
        [HttpPost]
        public async Task<IActionResult> ToggleJobStatus([FromBody] JobIdRequest req)
        {
            if (!IsAdmin()) return Unauthorized();
            if (req == null) return Json(new { success = false, message = "Invalid request" });

            var job = await _db.JobPostings.FindAsync(req.JobId);
            if (job == null) return Json(new { success = false, message = "Job not found" });

            job.status = job.status == "Active" ? "Closed" : "Active";
            await _db.SaveChangesAsync();

            _db.AdminLogs.Add(new AdminLog
            {
                admin_id = GetUserId(),
                action = job.status == "Active" ? "Reactivated Job" : "Closed Job",
                target_table = "JobPostings",
                target_id = req.JobId,
                details = $"Job '{job.title}' status → {job.status}",
                created_at = DateTime.Now
            });
            await _db.SaveChangesAsync();

            return Json(new { success = true, status = job.status });
        }

        // Permanently delete a job posting (and its applications/matches via DB cascade)
        [HttpPost]
        public async Task<IActionResult> DeleteJob([FromBody] JobIdRequest req)
        {
            if (!IsAdmin()) return Unauthorized();
            if (req == null) return Json(new { success = false, message = "Invalid request" });

            var job = await _db.JobPostings.FindAsync(req.JobId);
            if (job == null) return Json(new { success = false, message = "Job not found" });

            var title = job.title;

            try
            {
                _db.JobPostings.Remove(job);
                await _db.SaveChangesAsync();

                _db.AdminLogs.Add(new AdminLog
                {
                    admin_id = GetUserId(),
                    action = "Deleted Job",
                    target_table = "JobPostings",
                    target_id = req.JobId,
                    details = $"Deleted job posting '{title}'",
                    created_at = DateTime.Now
                });
                await _db.SaveChangesAsync();

                return Json(new { success = true });
            }
            catch (Exception)
            {
                return Json(new { success = false, message = "Could not delete this job posting — please try again." });
            }
        }

        private bool IsAdmin()
            => HttpContext.Session.GetString("Role") == "Admin";

        private int GetUserId()
            => HttpContext.Session.GetInt32("UserId") ?? 0;
    }
}