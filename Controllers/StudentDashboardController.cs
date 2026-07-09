using AspiraHub.Data;
using AspiraHub.Repositories;
using AspiraHub.Services;
using AspiraHub.ViewModels.Dashboard;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AspiraHub.Controllers
{
    public class StudentDashboardController : Controller
    {
        private readonly IDashboardRepository _repo;
        private readonly AppDbContext _db;
        private readonly ISkillCatalogService _skillCatalog;

        public StudentDashboardController(IDashboardRepository repo, AppDbContext db, ISkillCatalogService skillCatalog)
        {
            _repo = repo;
            _db = db;
            _skillCatalog = skillCatalog;
        }

        public async Task<IActionResult> Index()
        {
            if (!IsStudent()) return RedirectToAction("Login", "Auth");

            var vm = await _repo.GetStudentDashboardAsync(GetUserId());
            return View(vm);
        }

        public class IdRequest { public int Id { get; set; } }

        [HttpPost]
        public async Task<IActionResult> MarkNotificationRead([FromBody] IdRequest req)
        {
            if (!IsStudent()) return Unauthorized();
            if (req == null) return Json(new { success = false });

            await _repo.MarkNotificationReadAsync(req.Id, GetUserId());
            return Json(new { success = true });
        }

        // ══════════════════════════════════════════════
        // PROFILE / SETTINGS
        // ══════════════════════════════════════════════
        public async Task<IActionResult> Profile()
        {
            if (!IsStudent()) return RedirectToAction("Login", "Auth");

            var vm = await BuildProfileVMAsync();
            if (vm == null) return RedirectToAction("Index");

            return View(vm);
        }

        [HttpPost]
        public async Task<IActionResult> Profile(StudentProfileEditVM form)
        {
            if (!IsStudent()) return RedirectToAction("Login", "Auth");

            var user = await _db.Users.Include(u => u.StudentProfile).FirstOrDefaultAsync(u => u.user_id == GetUserId());
            if (user?.StudentProfile == null) return RedirectToAction("Index");

            var p = user.StudentProfile;
            p.phone = form.Phone;
            p.city = form.City;
            p.bio = form.Bio;
            p.field_of_study = form.FieldOfStudy;
            p.interests = form.Interests;
            p.goal = form.Goal;
            p.resume_url = form.ResumeUrl;
            p.linkedin_url = form.LinkedinUrl;

            // Recompute a simple profile completion score
            var fields = new[] { p.phone, p.city, p.bio, p.education_level, p.program, p.university_name,
                                  p.field_of_study, p.interests, p.goal, p.resume_url, p.linkedin_url };
            int filled = fields.Count(f => !string.IsNullOrWhiteSpace(f));
            bool hasSkills = await _db.StudentSkills.AnyAsync(s => s.student_id == p.student_id);
            p.profile_completion = (int)Math.Round((filled + (hasSkills ? 1 : 0)) * 100.0 / (fields.Length + 1));

            await _db.SaveChangesAsync();

            TempData["ProfileSaved"] = "Profile updated successfully.";
            return RedirectToAction("Profile");
        }

        public class AddSkillRequest { public string SkillName { get; set; } = ""; public string SkillLevel { get; set; } = ""; }

        [HttpPost]
        public async Task<IActionResult> AddSkill([FromBody] AddSkillRequest req)
        {
            if (!IsStudent()) return Unauthorized();
            if (req == null || string.IsNullOrWhiteSpace(req.SkillName))
                return Json(new { success = false, message = "Skill name is required." });

            var allowedLevels = new[] { "Beginner", "Intermediate", "Advanced" };
            if (!allowedLevels.Contains(req.SkillLevel))
                return Json(new { success = false, message = "Invalid skill level." });

            var studentId = await GetStudentIdAsync();
            if (studentId == 0) return Json(new { success = false, message = "Profile not found." });

            var skill = await _skillCatalog.FindByNameAsync(req.SkillName);
            if (skill == null)
                return Json(new { success = false, message = $"'{req.SkillName}' is not a recognized skill." });

            bool exists = await _db.StudentSkills.AnyAsync(ss => ss.student_id == studentId && ss.skill_id == skill.skill_id);
            if (exists)
                return Json(new { success = false, message = "You already have this skill." });

            _db.StudentSkills.Add(new Models.StudentSkill
            {
                student_id = studentId,
                skill_id = skill.skill_id,
                proficiency_level = req.SkillLevel,
                category = skill.category
            });
            await _db.SaveChangesAsync();

            return Json(new { success = true, skillId = skill.skill_id, skillName = skill.skill_name, level = req.SkillLevel });
        }

        public class SkillIdRequest { public int SkillId { get; set; } }

        [HttpPost]
        public async Task<IActionResult> RemoveSkill([FromBody] SkillIdRequest req)
        {
            if (!IsStudent()) return Unauthorized();
            if (req == null) return Json(new { success = false });

            var studentId = await GetStudentIdAsync();
            if (studentId == 0) return Json(new { success = false, message = "Profile not found." });

            var row = await _db.StudentSkills.FirstOrDefaultAsync(ss => ss.student_id == studentId && ss.skill_id == req.SkillId);
            if (row == null) return Json(new { success = false, message = "Skill not found." });

            _db.StudentSkills.Remove(row);
            await _db.SaveChangesAsync();

            return Json(new { success = true });
        }

        // ══════════════════════════════════════════════
        private async Task<StudentProfileEditVM?> BuildProfileVMAsync()
        {
            var user = await _db.Users.Include(u => u.StudentProfile).FirstOrDefaultAsync(u => u.user_id == GetUserId());
            if (user?.StudentProfile == null) return null;

            var p = user.StudentProfile;

            var skills = await (
                from ss in _db.StudentSkills
                join sk in _db.Skills on ss.skill_id equals sk.skill_id
                where ss.student_id == p.student_id
                select new StudentSkillRowVM { SkillId = sk.skill_id, SkillName = sk.skill_name, ProficiencyLevel = ss.proficiency_level }
            ).ToListAsync();

            var catalog = await _skillCatalog.GetSkillNamesForProgramAsync(p.degree_program_id);

            return new StudentProfileEditVM
            {
                Name = user.name,
                Email = user.email,
                Phone = p.phone,
                City = p.city,
                Bio = p.bio,
                EducationLevel = p.education_level ?? "",
                Program = p.program,
                UniversityName = p.university_name,
                FieldOfStudy = p.field_of_study,
                Interests = p.interests,
                Goal = p.goal,
                ResumeUrl = p.resume_url,
                LinkedinUrl = p.linkedin_url,
                ProfileCompletion = p.profile_completion,
                UniqueKey = user.unique_key,
                Skills = skills,
                SkillCatalog = catalog
            };
        }

        private bool IsStudent()
            => HttpContext.Session.GetString("Role") == "Student";

        private int GetUserId()
            => HttpContext.Session.GetInt32("UserId") ?? 0;

        private async Task<int> GetStudentIdAsync()
        {
            int userId = GetUserId();
            if (userId == 0) return 0;
            return await _db.StudentProfiles.Where(s => s.user_id == userId).Select(s => s.student_id).FirstOrDefaultAsync();
        }
    }
}
