using AspiraHub.Models;
using AspiraHub.Repositories;
using AspiraHub.ViewModels;

namespace AspiraHub.Services
{
    public class AuthService : IAuthService
    {
        private readonly IUserRepository _repo;
        private readonly UniqueKeyService _keyService;
        private readonly ISkillCatalogService _skillCatalog;
        private readonly IDegreeService _degree;
        private readonly IEmailService _email;
        private readonly int _otpExpiryMinutes;
        private static readonly Random _rng = new Random();

        public AuthService(IUserRepository repo, UniqueKeyService keyService, ISkillCatalogService skillCatalog, IDegreeService degree, IEmailService email, IConfiguration config)
        {
            _repo = repo;
            _keyService = keyService;
            _skillCatalog = skillCatalog;
            _degree = degree;
            _email = email;
            _otpExpiryMinutes = config.GetValue<int?>("AppSettings:OtpExpiryMinutes") ?? 10;
        }

        // ── Register ──────────────────────────────────────────────────
        public async Task<(bool, string, User?)> RegisterAsync(RegisterVM vm)
        {
            if (await _repo.EmailExistsAsync(vm.Email))
                return (false, "Email already registered.", null);

            var uniqueKey = await _keyService.GenerateAsync();

            var user = new User
            {
                name = vm.FullName,
                email = vm.Email.ToLower().Trim(),
                hashed_password = BCrypt.Net.BCrypt.HashPassword(vm.Password),
                role = vm.Role,
                unique_key = uniqueKey,
                is_active = true,
                created_at = DateTime.Now
            };

            await _repo.CreateAsync(user);

            if (vm.Role == "Student")
            {
                await _repo.CreateStudentProfileAsync(new StudentProfile
                {
                    user_id = user.user_id,
                    profile_completion = 100
                });
            }
            else if (vm.Role == "Company")
            {
                await _repo.CreateCompanyProfileAsync(new CompanyProfile
                {
                    user_id = user.user_id,
                    company_name = vm.FullName
                });
            }

            return (true, uniqueKey, user);
        }

        // ── Login ─────────────────────────────────────────────────────
        public async Task<(bool, string, User?)> LoginAsync(LoginVM vm)
        {
            User? user = null;

            if (!string.IsNullOrEmpty(vm.LoginIdentifier) &&
                vm.LoginIdentifier.StartsWith("ASP-", StringComparison.OrdinalIgnoreCase))
            {
                user = await _repo.GetByUniqueKeyAsync(vm.LoginIdentifier.ToUpper());
            }
            else
            {
                user = await _repo.GetByEmailAsync(vm.LoginIdentifier);
            }

            if (user == null) return (false, "Invalid credentials. Please try again.", null);
            if (!user.is_active) return (false, "Account deactivated. Contact support.", null);
            if (!BCrypt.Net.BCrypt.Verify(vm.Password, user.hashed_password))
                return (false, "Invalid credentials. Please try again.", null);

            return (true, "Login successful.", user);
        }

        // ── Step 1: Education Level ───────────────────────────────────
        public async Task<(bool, string)> SaveStep1Async(int userId, OnboardingStep1VM vm)
        {
            var allowed = new[] { "Intermediate", "Undergraduate", "Graduate" };
            if (!allowed.Contains(vm.EducationLevel)) return (false, "Invalid education level.");

            var profile = await _repo.GetStudentProfileAsync(userId);
            if (profile == null) return (false, "Profile not found.");

            profile.education_level = vm.EducationLevel;
            profile.profile_completion = 20;

            await _repo.UpdateStudentProfileAsync(profile);
            return (true, "Step 1 saved.");
        }

        // ── Step 2: Academic Details ──────────────────────────────────
        public async Task<(bool, string)> SaveStep2Async(int userId, OnboardingStep2VM vm)
        {
            var profile = await _repo.GetStudentProfileAsync(userId);
            if (profile == null) return (false, "Profile not found.");

            // Defense in depth: the controller already checks this, but
            // re-validate here too in case this method is ever called directly.
            var university = await _degree.GetUniversityByIdAsync(vm.UniversityId);
            if (university == null) return (false, "Please select a valid university.");

            profile.university_name = university.name;
            profile.field_of_study = vm.Major.Trim();
            profile.profile_completion = 40;

            // Graduate students skip Step1B (degree program + semester)
            // entirely, so profile.program is never set from there like it
            // is for Intermediate/Undergraduate — it would otherwise show up
            // blank on the dashboard. Since they already hold a completed
            // degree, "Completed" is the accurate, honest label here.
            if (vm.EducationLevel == "Graduate")
                profile.program = "Completed";

            await _repo.UpdateStudentProfileAsync(profile);
            return (true, "Step 2 saved.");
        }

        // ── Step 3: Skills — MAIN FIX ───────────────────────────────────
        // Ab har skill DB ki Skills table se match honi zaroori hai (koi
        // bhi random skill jaise "cooking" reject ho jayegi), aur skills
        // ab StudentSkills table mein actually save bhi hoti hain
        // (pehle yahan sirf profile_completion update ho raha tha).
        public async Task<(bool, string)> SaveStep3Async(int userId, OnboardingStep3VM vm)
        {
            var profile = await _repo.GetStudentProfileAsync(userId);
            if (profile == null) return (false, "Profile not found.");

            if (vm.Skills == null || !vm.Skills.Any())
                return (true, "No skills added — skipped."); // student chose "Skip this step"

            if (vm.Skills.Count > 20)
                return (false, "You can add at most 20 skills.");

            // Reject duplicate skill names (case-insensitive) — the UI already
            // blocks this client-side, but a hand-crafted POST could bypass it.
            var dupe = vm.Skills
                .GroupBy(s => (s.SkillName ?? "").Trim().ToLowerInvariant())
                .FirstOrDefault(g => g.Count() > 1);
            if (dupe != null)
                return (false, $"'{dupe.First().SkillName}' was added more than once.");

            var allowedLevels = new[] { "Beginner", "Intermediate", "Advanced" };
            var toSave = new List<StudentSkill>();

            foreach (var item in vm.Skills)
            {
                if (!allowedLevels.Contains(item.SkillLevel))
                    return (false, $"Invalid skill level for '{item.SkillName}'.");

                var matched = await _skillCatalog.FindByNameAsync(item.SkillName);
                if (matched == null)
                    return (false, $"'{item.SkillName}' is not a recognized skill. Please choose from the suggested list.");

                toSave.Add(new StudentSkill
                {
                    skill_id = matched.skill_id,
                    proficiency_level = item.SkillLevel
                });
            }

            // 🔧 student_id (StudentProfile.student_id) bhejna zaroori hai, user_id nahi
            await _repo.SaveStudentSkillsAsync(profile.student_id, toSave);

            profile.profile_completion = 60;
            await _repo.UpdateStudentProfileAsync(profile);
            return (true, "Step 3 saved.");
        }

        // ── Step 4: Interests ─────────────────────────────────────────
        // Fixed: CustomInterest was collected by the form but never actually
        // saved anywhere — it's now folded into the same comma-separated
        // "interests" field, after being trimmed/sanity-checked. At least
        // one interest (checkbox or custom text) is now required.
        public async Task<(bool, string)> SaveStep4Async(int userId, OnboardingStep4VM vm)
        {
            var allowed = new[] { "Technology", "Business", "Design", "Medicine", "Engineering", "Arts" };
            var picked = vm.Interests?.Where(i => !string.IsNullOrWhiteSpace(i)).ToList() ?? new List<string>();

            if (picked.Any(i => !allowed.Contains(i)))
                return (false, "One or more interests are invalid.");

            string? custom = vm.CustomInterest?.Trim();
            if (!string.IsNullOrEmpty(custom))
            {
                if (custom.Length > 50)
                    return (false, "Custom interest is too long (max 50 characters).");
                if (!System.Text.RegularExpressions.Regex.IsMatch(custom, @"^[A-Za-z][A-Za-z\s&\-]{1,49}$"))
                    return (false, "Please enter a valid custom interest (letters only).");
            }

            if (!picked.Any() && string.IsNullOrEmpty(custom))
                return (false, "Please select at least one interest, or write your own.");

            var profile = await _repo.GetStudentProfileAsync(userId);
            if (profile == null) return (false, "Profile not found.");

            var all = new List<string>(picked);
            if (!string.IsNullOrEmpty(custom)) all.Add(custom);

            profile.interests = string.Join(",", all);
            profile.profile_completion = 80;

            await _repo.UpdateStudentProfileAsync(profile);
            return (true, "Step 4 saved.");
        }

        // ── Step 5: Goals ─────────────────────────────────────────────
        public async Task<(bool, string)> SaveStep5Async(int userId, OnboardingStep5VM vm)
        {
            var allowed = new[] { "Get a Job", "Freelancing", "Higher Education", "Start a Business", "Just Learning" };
            if (!allowed.Contains(vm.Goal))
                return (false, "Invalid goal selected.");

            var profile = await _repo.GetStudentProfileAsync(userId);
            if (profile == null) return (false, "Profile not found.");

            profile.goal = vm.Goal;
            profile.profile_completion = 100;

            await _repo.UpdateStudentProfileAsync(profile);
            return (true, "Onboarding complete!");
        }

        public async Task MarkGraduateProfileCompleteAsync(int userId)
        {
            var profile = await _repo.GetStudentProfileAsync(userId);
            if (profile == null) return;

            profile.profile_completion = 100;
            await _repo.UpdateStudentProfileAsync(profile);
        }

        // ── Forgot / Reset Password ─────────────────────────────────────
        public async Task<(bool, string)> ForgotPasswordAsync(string email)
        {
            var user = await _repo.GetByEmailAsync(email.ToLower().Trim());
            // Don't reveal whether the email exists — same message either way.
            if (user == null) return (true, "If that email is registered, an OTP has been sent.");

            var otp = _rng.Next(0, 1000000).ToString("D6");

            await _repo.CreatePasswordResetAsync(new PasswordReset
            {
                user_id = user.user_id,
                otp_code = otp,
                expires_at = DateTime.Now.AddMinutes(_otpExpiryMinutes),
                used = false,
                created_at = DateTime.Now
            });

            // TODO(optional): swap the plain-text body below for an HTML template.
            await _email.SendAsync(
                user.email,
                "Your Aspira Hub password reset OTP",
                $"Your OTP is {otp}. It expires in {_otpExpiryMinutes} minutes. " +
                "If you didn't request this, you can ignore this email."
            );

            return (true, "If that email is registered, an OTP has been sent.");
        }

        public async Task<(bool, string)> VerifyOtpAsync(string email, string otp)
        {
            var user = await _repo.GetByEmailAsync(email.ToLower().Trim());
            if (user == null) return (false, "Invalid or expired OTP.");

            var reset = await _repo.GetValidResetAsync(user.user_id, otp.Trim());
            if (reset == null) return (false, "Invalid or expired OTP.");

            return (true, "OTP verified.");
        }

        public async Task<(bool, string)> ResetPasswordAsync(string email, string otp, string newPassword)
        {
            var user = await _repo.GetByEmailAsync(email.ToLower().Trim());
            if (user == null) return (false, "Invalid or expired OTP.");

            var reset = await _repo.GetValidResetAsync(user.user_id, otp.Trim());
            if (reset == null) return (false, "Invalid or expired OTP.");

            user.hashed_password = BCrypt.Net.BCrypt.HashPassword(newPassword);
            await _repo.UpdateAsync(user);
            await _repo.MarkResetUsedAsync(reset);

            return (true, "Password reset successful.");
        }
    }
}