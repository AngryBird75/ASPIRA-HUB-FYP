using AspiraHub.Data;
using AspiraHub.Models;
using AspiraHub.ViewModels.Roadmap;
using Microsoft.EntityFrameworkCore;

namespace AspiraHub.Services
{
    public class RoadmapService : IRoadmapService
    {
        private readonly AppDbContext _db;
        private static readonly int[] AllowedDurations = { 3, 6, 9, 12, 18, 24 };
        private readonly ILogger<RoadmapService> _logger;
        public RoadmapService(AppDbContext db, ILogger<RoadmapService> logger)
        {
            _db = db;
            _logger = logger;
        }

        // Only shows careers that are actually relevant to THIS student —
        // matched against their own interests, their field of study/program,
        // and any skills they already have — instead of dumping every career
        // in the system into one dropdown regardless of their background.
        // If nothing matches yet (e.g. a brand-new profile with no interests
        // or skills set), falls back to the full list so the student is never
        // left with an empty dropdown.
        public async Task<List<CareerOptionForRoadmap>> GetCareerOptionsAsync(int studentId)
        {
            var allCareers = await _db.Careers.OrderBy(c => c.title).ToListAsync();

            var student = await _db.StudentProfiles
                .FirstOrDefaultAsync(s => s.student_id == studentId);

            var studentSkillIds = await _db.StudentSkills
                .Where(ss => ss.student_id == studentId)
                .Select(ss => ss.skill_id)
                .ToListAsync();

            var studentInterests = (student?.interests ?? "")
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(i => i.ToLowerInvariant())
                .ToList();

            string fieldText = (((student?.program ?? "") + " " + (student?.field_of_study ?? "")))
                .Trim().ToLowerInvariant();

            var allCareerSkills = await _db.CareerSkills.Include(cs => cs.Skill).ToListAsync();

            var options = new List<CareerOptionForRoadmap>();

            foreach (var c in allCareers)
            {
                var careerSkills = allCareerSkills.Where(cs => cs.career_id == c.career_id).ToList();

                bool sharesExistingSkill = careerSkills.Any(cs => studentSkillIds.Contains(cs.skill_id));

                var skillCategories = careerSkills
                    .Select(cs => cs.Skill?.category)
                    .Where(cat => !string.IsNullOrWhiteSpace(cat))
                    .Select(cat => cat!.ToLowerInvariant())
                    .Distinct()
                    .ToList();

                bool matchesInterest = studentInterests.Any() && skillCategories.Any(cat =>
                    studentInterests.Any(i => cat.Contains(i) || i.Contains(cat)));

                bool matchesField = !string.IsNullOrWhiteSpace(fieldText) &&
                    skillCategories.Any(cat => fieldText.Contains(cat));

                options.Add(new CareerOptionForRoadmap
                {
                    CareerId = c.career_id,
                    Title = c.title,
                    MatchesYourInterests = sharesExistingSkill || matchesInterest || matchesField
                });
            }

            var relevant = options.Where(o => o.MatchesYourInterests).ToList();
            return relevant.Any() ? relevant : options;
        }

        // ══════════════════════════════════════════════════════════
        // GENERATE ROADMAP
        // ══════════════════════════════════════════════════════════
        public async Task<int> GenerateRoadmapAsync(int studentId, GenerateRoadmapVM vm)
        {
            if (studentId == 0) return 0;
            if (!AllowedDurations.Contains(vm.DurationMonths)) return 0;
            if (vm.RoadmapType is not ("Career" or "Education" or "Mixed")) return 0;

            // A career goal is required for Career/Mixed roadmaps, but an
            // Education-only roadmap is allowed to have none selected.
            if (vm.CareerId == 0 && vm.RoadmapType != "Education") return 0;

            var student = await _db.StudentProfiles
                .FirstOrDefaultAsync(s => s.student_id == studentId);

            if (student == null) return 0;

            Career? career = null;
            if (vm.CareerId != 0)
            {
                career = await _db.Careers.FindAsync(vm.CareerId);
                if (career == null) return 0;
            }

            int? careerIdForDedup = career?.career_id;
            var existing = await _db.Roadmaps
                .FirstOrDefaultAsync(r => r.student_id == studentId
                                       && r.career_id == careerIdForDedup
                                       && r.type == vm.RoadmapType
                                       && r.status == "Active");
            if (existing != null) return existing.roadmap_id;

            var newRoadmap = new Roadmap
            {
                student_id = studentId,
                career_id = career?.career_id,
                title = career != null
                    ? $"{career.title} Roadmap ({vm.RoadmapType})"
                    : $"{(string.IsNullOrWhiteSpace(student.program) ? "My" : student.program)} Education Roadmap",
                type = vm.RoadmapType,
                status = "Active",
                created_at = DateTime.Now,
                duration_months = vm.DurationMonths,
                target_end_date = DateTime.Now.AddMonths(vm.DurationMonths)
            };

            _db.Roadmaps.Add(newRoadmap);
            await _db.SaveChangesAsync();

            var stepsToCreate = await BuildPersonalizedSteps(student, career, vm.RoadmapType);

            int order = 1;
            foreach (var step in stepsToCreate)
            {
                if (!RoadmapPhaseGrouper.TryGetPhaseName(step.Title, out var phaseName, out var matched) || !matched)
                {
                    _logger.LogWarning(
                        "Roadmap step '{Title}' (roadmap {RoadmapId}) didn't match any known phase pattern — " +
                        "will default to '{DefaultPhase}' (always unlocked) when displayed.",
                        step.Title, newRoadmap.roadmap_id, RoadmapPhaseGrouper.PhaseName.GettingStarted);
                }

                _db.RoadmapSteps.Add(new RoadmapStep
                {
                    roadmap_id = newRoadmap.roadmap_id,
                    step_title = step.Title,
                    description = step.Description,
                    step_order = order
                });
                order++;
            }
            await _db.SaveChangesAsync();

            var createdSteps = await _db.RoadmapSteps
                .Where(s => s.roadmap_id == newRoadmap.roadmap_id)
                .ToListAsync();

            foreach (var step in createdSteps)
            {
                _db.RoadmapProgresses.Add(new RoadmapProgress
                {
                    step_id = step.step_id,
                    student_id = studentId,
                    status = RoadmapStatus.Pending
                });
            }
            await _db.SaveChangesAsync();

            return newRoadmap.roadmap_id;
        }

        // ══════════════════════════════════════════════════════════
        // STEP BUILDER
        // ══════════════════════════════════════════════════════════
        private async Task<List<RoadmapStepDraft>> BuildPersonalizedSteps(
            StudentProfile student, Career? career, string roadmapType)
        {
            var steps = new List<RoadmapStepDraft>();

            bool wantsEducation = roadmapType is "Education" or "Mixed";
            bool wantsCareer = roadmapType is "Career" or "Mixed";

            // "Getting Started" is always the first step, for every student regardless
            // of degree/subject/career. It shows the student's OWN data — goal,
            // interests, skills already on their profile — instead of generic
            // "you can do this" text. This is what anchors the rest of the roadmap.
            steps.Add(await BuildGettingStartedStep(student, career, roadmapType));

            if (roadmapType == "Mixed" && student.degree_program_id.HasValue && career != null)
            {
                // Instead of one big disconnected "Skill Building" list dumped on top
                // of a separate academic list, spread the missing career skills across
                // the student's REMAINING semesters, attached to the matching semester —
                // so it's always "is semester itna academic + itni si extra skill",
                // right up to the final semester.
                var interleaved = await BuildInterleavedMixedTrack(student, career);
                if (interleaved != null)
                {
                    steps.AddRange(interleaved);
                    return steps;
                }
                // No semester milestone data for this program yet — fall through
                // to the old separate-tracks behavior below.
            }

            if (wantsEducation)
            {
                var eduSteps = await BuildEducationTrack(student);
                steps.AddRange(eduSteps);
            }

            if (wantsCareer && career != null)
            {
                var careerSteps = await BuildCareerTrack(student, career);
                steps.AddRange(careerSteps);
            }

            // steps.Count == 1 means only the Getting Started step exists —
            // no education or career steps got generated.
            if (steps.Count == 1)
            {
                if (career != null)
                {
                    steps.Add(new RoadmapStepDraft(
                        "Explore This Career",
                        $"Start by researching what a {career.title} does day-to-day, " +
                        "and revisit this roadmap once your profile has more details."));
                }
                else
                {
                    steps.Add(new RoadmapStepDraft(
                        "Complete Your Profile",
                        "Add your degree program and current semester in your profile so we can build a personalized academic roadmap."));
                }
            }

            return steps;
        }

        // ══════════════════════════════════════════════════════════
        // GETTING STARTED — same, subject-agnostic overview for every
        // student. Pulls straight from the student's own profile data
        // (goal, interests, skills) instead of generic capability text.
        // ══════════════════════════════════════════════════════════
        private async Task<RoadmapStepDraft> BuildGettingStartedStep(
            StudentProfile student, Career? career, string roadmapType)
        {
            var skillNames = await (
                from ss in _db.StudentSkills
                join sk in _db.Skills on ss.skill_id equals sk.skill_id
                where ss.student_id == student.student_id
                select sk.skill_name
            ).ToListAsync();

            var parts = new List<string>();

            parts.Add(roadmapType switch
            {
                "Education" => $"This roadmap focuses on your academic progress" +
                    (!string.IsNullOrWhiteSpace(student.program) ? $" in {student.program}" : "") + ".",
                "Career" => $"This roadmap is built around your career goal: becoming a {career?.title ?? "your chosen career"}.",
                _ => $"This roadmap covers both your academic progress and becoming a {career?.title ?? "your chosen career"}."
            });

            parts.Add(!string.IsNullOrWhiteSpace(student.goal)
                ? $"Your stated goal: \"{student.goal}\"."
                : "You haven't set a goal in your profile yet — add one so this overview can reflect it.");

            if (!string.IsNullOrWhiteSpace(student.interests))
                parts.Add($"Your interests: {student.interests}.");

            parts.Add(skillNames.Any()
                ? $"Skills already on your profile ({skillNames.Count}): {string.Join(", ", skillNames)}."
                : "You haven't added any skills to your profile yet — that's a good first move before the steps below.");

            parts.Add("The steps below are built on top of this — follow them in order.");

            return new RoadmapStepDraft(
                RoadmapPhaseGrouper.PhaseName.GettingStarted,
                string.Join(" ", parts));
        }

        // ══════════════════════════════════════════════════════════
        // EDUCATION TRACK
        // ══════════════════════════════════════════════════════════
        private async Task<List<RoadmapStepDraft>> BuildEducationTrack(StudentProfile student)
        {
            var steps = new List<RoadmapStepDraft>();
            bool isIntermediate = student.education_level == "Intermediate";
            string unitLabel = isIntermediate ? "Year" : "Semester";

            if (student.degree_program_id.HasValue)
            {
                int fromUnit = student.current_semester ?? 1;

                var milestones = await _db.SemesterMilestones
                    .Where(m => m.program_id == student.degree_program_id.Value
                             && m.semester_number >= fromUnit
                             && m.is_active)
                    .OrderBy(m => m.semester_number)
                    .ToListAsync();

                if (milestones.Any())
                {
                    foreach (var m in milestones)
                    {
                        steps.Add(new RoadmapStepDraft(
                            $"{unitLabel} {m.semester_number}: {m.title}",
                            m.description ?? ""));
                    }
                    return steps;
                }
            }

            string level = student.education_level ?? "your current level";
            string programHint = !string.IsNullOrWhiteSpace(student.program) ? $" in {student.program}" : "";
            string uniHint = !string.IsNullOrWhiteSpace(student.university_name) ? $" at {student.university_name}" : "";

            steps.Add(new RoadmapStepDraft(
                "Complete Your Academic Requirements",
                $"Finish the remaining coursework for {level}{programHint}{uniHint}. " +
                "Add your program in your profile to get a detailed, " +
                $"{unitLabel.ToLower()}-by-{unitLabel.ToLower()} academic plan here."));

            return steps;
        }

        // ══════════════════════════════════════════════════════════
        // MIXED, SEMESTER-BY-SEMESTER PLAN
        // Spreads the missing career skills across the student's remaining
        // semesters and attaches them to the matching semester, instead of
        // one big separate "Skill Building" list disconnected from academics.
        // Returns null when there's no semester milestone data for this
        // program, so the caller falls back to the old separate-tracks flow.
        // ══════════════════════════════════════════════════════════
        private async Task<List<RoadmapStepDraft>?> BuildInterleavedMixedTrack(StudentProfile student, Career career)
        {
            bool isIntermediate = student.education_level == "Intermediate";
            string unitLabel = isIntermediate ? "Year" : "Semester";
            int fromUnit = student.current_semester ?? 1;

            var milestones = await _db.SemesterMilestones
                .Where(m => m.program_id == student.degree_program_id!.Value
                         && m.semester_number >= fromUnit
                         && m.is_active)
                .OrderBy(m => m.semester_number)
                .ToListAsync();

            if (!milestones.Any()) return null;

            var steps = new List<RoadmapStepDraft>();

            var requiredSkills = await _db.CareerSkills
                .Where(cs => cs.career_id == career.career_id)
                .Include(cs => cs.Skill)
                .ToListAsync();

            var studentSkillRecords = await _db.StudentSkills
                .Where(ss => ss.student_id == student.student_id)
                .ToListAsync();

            var studentSkillIds = studentSkillRecords.Select(s => s.skill_id).ToHashSet();
            var fullyMetSkillIds = GetFullyMetSkillIds(studentSkillRecords, requiredSkills);

            var missingSkills = new List<CareerSkill>();

            if (!requiredSkills.Any())
            {
                steps.Add(new RoadmapStepDraft(
                    $"Research {career.title} Requirements",
                    "We don't have detailed skill requirements for this career yet. " +
                    "Talk to professionals in this field or check job postings to learn what's expected."));
            }
            else
            {
                // "Missing" now also includes skills the student has at some
                // level but not deep enough for what this career typically
                // expects — a shallow skill still needs a "Learn X" step.
                missingSkills = requiredSkills
                    .Where(r => !fullyMetSkillIds.Contains(r.skill_id))
                    .OrderByDescending(r => ImportanceWeight(r.importance_level))
                    .ToList();

                int haveCount = requiredSkills.Count - missingSkills.Count;

                if (!studentSkillIds.Any())
                {
                    steps.Add(new RoadmapStepDraft(
                        "Add Your Skills to Your Profile",
                        "You haven't listed any skills yet. Add them in your profile so this roadmap " +
                        $"can tell you exactly which of the {requiredSkills.Count} skills {career.title} needs you're missing."));
                }
                else if (haveCount > 0)
                {
                    var haveNames = requiredSkills
                        .Where(r => fullyMetSkillIds.Contains(r.skill_id))
                        .Select(r => r.Skill.skill_name);

                    steps.Add(new RoadmapStepDraft(
                        "Skills You Already Bring",
                        $"You already have {haveCount} of {requiredSkills.Count} skills " +
                        $"{career.title} requires: {string.Join(", ", haveNames)}. The rest are spread across your remaining semesters below."));
                }

                if (!missingSkills.Any() && studentSkillIds.Any())
                {
                    steps.Add(new RoadmapStepDraft(
                        "You're Skill-Ready",
                        $"You already meet the listed skill requirements for {career.title}. Focus on portfolio polish and applying below."));
                }

                // Honest heads-up when this career is a big stretch from the student's
                // own field — doesn't block the choice, just sets expectations up front.
                if (requiredSkills.Count > 0 && (double)missingSkills.Count / requiredSkills.Count >= 0.7)
                {
                    string fieldRef = !string.IsNullOrWhiteSpace(student.program)
                        ? student.program
                        : (student.field_of_study ?? "your current field");

                    steps.Add(new RoadmapStepDraft(
                        "A Quick Heads-Up",
                        $"{career.title} needs skills that mostly aren't part of a typical {fieldRef} curriculum. " +
                        "That doesn't mean you can't pursue it — it means most of this will be learned outside your " +
                        "regular coursework, alongside your degree. The steps below spread that extra work across your " +
                        "remaining semesters so it stays manageable — a little each semester, instead of all at once."));
                }
            }

            // ── Spread the missing skills across the remaining semesters ──
            int numUnits = milestones.Count;
            var skillBuckets = new List<List<CareerSkill>>();
            for (int i = 0; i < numUnits; i++) skillBuckets.Add(new List<CareerSkill>());

            int perUnit = missingSkills.Any() ? (int)Math.Ceiling(missingSkills.Count / (double)numUnits) : 0;
            for (int i = 0; i < missingSkills.Count; i++)
            {
                int bucketIndex = Math.Min(i / Math.Max(perUnit, 1), numUnits - 1);
                skillBuckets[bucketIndex].Add(missingSkills[i]);
            }

            for (int i = 0; i < milestones.Count; i++)
            {
                var m = milestones[i];
                string unitTitle = $"{unitLabel} {m.semester_number}";

                steps.Add(new RoadmapStepDraft(
                    $"{unitTitle}: {m.title}",
                    m.description ?? ""));

                foreach (var skill in skillBuckets[i])
                {
                    string importance = skill.importance_level ?? "Medium";
                    string skillLine = studentSkillIds.Contains(skill.skill_id)
                        ? $"Alongside your {unitTitle} coursework, deepen this {importance.ToLower()}-importance skill for {career.title} — you already know some of it, but this career expects more depth."
                        : $"Alongside your {unitTitle} coursework, work on this {importance.ToLower()}-importance skill for {career.title}.";

                    steps.Add(new RoadmapStepDraft(
                        $"{unitTitle}: Learn {skill.Skill.skill_name}",
                        skillLine));
                }
            }

            // ── After the last semester: portfolio + job readiness ──
            if (requiredSkills.Any())
            {
                string? interestHint = GetInterestHint(student.interests);
                string projectLine = missingSkills.Any()
                    ? "Apply the skills you picked up across your semesters in 1-2 real projects you can show employers."
                    : $"You already meet the listed skill requirements for {career.title} — focus on 1-2 solid projects.";
                if (interestHint != null)
                    projectLine += $" Since you're interested in {interestHint}, try building something in that space.";

                steps.Add(new RoadmapStepDraft("Build a Portfolio Project", projectLine));

                string internshipLine = $"Look for {career.title} internships — Gujranwala has active openings at local software houses.";
                if (!string.IsNullOrWhiteSpace(student.university_name))
                    internshipLine += $" Check {student.university_name}'s career office and alumni network first.";
                steps.Add(new RoadmapStepDraft("Find an Internship", internshipLine));

                string applyLine = $"Once you're through your final semester, begin applying for {career.title} positions.";
                if (!string.IsNullOrWhiteSpace(student.goal))
                    applyLine += $" Keep your stated goal in mind — \"{student.goal}\".";
                steps.Add(new RoadmapStepDraft("Start Applying for Jobs", applyLine));
            }

            return steps;
        }

        // ══════════════════════════════════════════════════════════
        // CAREER TRACK
        // ══════════════════════════════════════════════════════════
        private async Task<List<RoadmapStepDraft>> BuildCareerTrack(StudentProfile student, Career career)
        {
            var steps = new List<RoadmapStepDraft>();

            var requiredSkills = await _db.CareerSkills
                .Where(cs => cs.career_id == career.career_id)
                .Include(cs => cs.Skill)
                .ToListAsync();

            if (!requiredSkills.Any())
            {
                steps.Add(new RoadmapStepDraft(
                    $"Research {career.title} Requirements",
                    "We don't have detailed skill requirements for this career yet. " +
                    "Talk to professionals in this field or check job postings to learn what's expected."));
                return steps;
            }

            var studentSkillRecords = await _db.StudentSkills
                .Where(ss => ss.student_id == student.student_id)
                .ToListAsync();

            var studentSkillIds = studentSkillRecords.Select(s => s.skill_id).ToHashSet();
            var fullyMetSkillIds = GetFullyMetSkillIds(studentSkillRecords, requiredSkills);

            // "Missing" now also includes skills the student has at some
            // level but not deep enough for what this career typically
            // expects — a shallow skill still needs a "Learn X" step.
            var missingSkills = requiredSkills
                .Where(r => !fullyMetSkillIds.Contains(r.skill_id))
                .OrderByDescending(r => ImportanceWeight(r.importance_level))
                .ToList();

            int haveCount = requiredSkills.Count - missingSkills.Count;

            if (!studentSkillIds.Any())
            {
                steps.Add(new RoadmapStepDraft(
                    "Add Your Skills to Your Profile",
                    "You haven't listed any skills yet. Add them in your profile so this roadmap " +
                    $"can tell you exactly which of the {requiredSkills.Count} skills {career.title} needs you're missing."));
            }
            else if (haveCount > 0)
            {
                var haveNames = requiredSkills
                    .Where(r => fullyMetSkillIds.Contains(r.skill_id))
                    .Select(r => r.Skill.skill_name);

                steps.Add(new RoadmapStepDraft(
                    "Skills You Already Bring",
                    $"You already have {haveCount} of {requiredSkills.Count} skills " +
                    $"{career.title} requires: {string.Join(", ", haveNames)}. Focus your time on the gaps below."));
            }

            foreach (var skill in missingSkills)
            {
                string importance = skill.importance_level ?? "Medium";
                string skillLine = studentSkillIds.Contains(skill.skill_id)
                    ? $"You already know some of this — but it's a {importance.ToLower()}-importance skill for {career.title} that expects more depth than you currently have."
                    : $"This is a {importance.ToLower()}-importance skill for {career.title} that isn't on your profile yet.";

                steps.Add(new RoadmapStepDraft(
                    $"Learn {skill.Skill.skill_name}",
                    skillLine));
            }

            string? interestHint = GetInterestHint(student.interests);

            if (missingSkills.Any())
            {
                var topGaps = missingSkills.Take(2).Select(s => s.Skill.skill_name);
                string projectLine = $"Apply your {string.Join(" and ", topGaps)} skills in 1-2 real projects you can show employers.";
                if (interestHint != null)
                    projectLine += $" Since you're interested in {interestHint}, try building something in that space — it stands out more than a generic project.";

                steps.Add(new RoadmapStepDraft("Build a Portfolio Project", projectLine));
            }
            else if (studentSkillIds.Any())
            {
                steps.Add(new RoadmapStepDraft(
                    "You're Skill-Ready",
                    $"You already meet the listed skill requirements for {career.title}. Focus on portfolio polish and applying."));
            }

            string internshipLine = $"Look for {career.title} internships — Gujranwala has active openings at local software houses.";
            if (!string.IsNullOrWhiteSpace(student.university_name))
                internshipLine += $" Check {student.university_name}'s career office and alumni network first — referrals from your own university carry weight.";

            steps.Add(new RoadmapStepDraft("Find an Internship", internshipLine));

            string applyLine = $"Once your skill gaps are covered, begin applying for {career.title} positions.";
            if (!string.IsNullOrWhiteSpace(student.goal))
                applyLine += $" Keep your stated goal in mind — \"{student.goal}\" — and prioritize roles that move you toward it.";

            steps.Add(new RoadmapStepDraft("Start Applying for Jobs", applyLine));

            return steps;
        }

        private static int ImportanceWeight(string? importanceLevel) => importanceLevel switch
        {
            "Critical" => 4,
            "High" => 3,
            "Medium" => 2,
            "Low" => 1,
            _ => 2
        };

        // A career's importance_level doubles as a rough stand-in for how
        // deep a student needs to be in that skill, since there's no
        // separate "required proficiency" column on CareerSkills. Mirrors
        // the same logic used in Skill Gap Analysis (CareerService).
        private static string ExpectedDepthFor(string? importanceLevel) => importanceLevel switch
        {
            "Critical" => "Advanced",
            "High" => "Intermediate",
            _ => "Beginner"
        };

        private static int ProficiencyRank(string? level) => level switch
        {
            "Advanced" => 3,
            "Intermediate" => 2,
            "Beginner" => 1,
            _ => 0
        };

        // A required skill only counts as "fully met" if the student's own
        // proficiency is at least as deep as this career typically expects
        // for that skill's importance. Simply "having the skill at some
        // level" used to be enough — meaning two students in the exact same
        // program, one Beginner and one Advanced in the same skill, got
        // identical roadmaps for it. Now a shallow skill is treated the
        // same as a missing one: it still generates a "Learn X" step,
        // genuinely personalizing the roadmap to each student's real depth.
        private static HashSet<int> GetFullyMetSkillIds(List<StudentSkill> studentSkills, List<CareerSkill> requiredSkills)
        {
            var levelMap = studentSkills
                .GroupBy(s => s.skill_id)
                .ToDictionary(g => g.Key, g => g.First().proficiency_level);

            var result = new HashSet<int>();
            foreach (var req in requiredSkills)
            {
                if (levelMap.TryGetValue(req.skill_id, out var level) &&
                    ProficiencyRank(level) >= ProficiencyRank(ExpectedDepthFor(req.importance_level)))
                {
                    result.Add(req.skill_id);
                }
            }
            return result;
        }

        private static string? GetInterestHint(string? interests)
        {
            if (string.IsNullOrWhiteSpace(interests)) return null;

            var parts = interests
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Where(p => !string.IsNullOrWhiteSpace(p))
                .ToList();

            if (!parts.Any()) return null;

            return parts.Count == 1 ? parts[0] : string.Join(" or ", parts.Take(2));
        }

        // ══════════════════════════════════════════════════════════
        // MY ROADMAPS
        // ══════════════════════════════════════════════════════════
        public async Task<RoadmapListVM> GetMyRoadmapsAsync(int studentId)
        {
            var roadmaps = await _db.Roadmaps
                .Where(r => r.student_id == studentId)
                .OrderByDescending(r => r.created_at)
                .ToListAsync();

            var cards = new List<RoadmapCardVM>();

            foreach (var r in roadmaps)
            {
                var (total, completed) = await GetStepCounts(r.roadmap_id, studentId);

                cards.Add(new RoadmapCardVM
                {
                    RoadmapId = r.roadmap_id,
                    Title = r.title,
                    Type = r.type,
                    Status = r.status,
                    TotalSteps = total,
                    CompletedSteps = completed,
                    ProgressPercent = total > 0 ? (completed * 100 / total) : 0,
                    CreatedAt = r.created_at,
                    DurationMonths = r.duration_months,
                    TargetEndDate = r.target_end_date
                });
            }

            return new RoadmapListVM { Roadmaps = cards };
        }

        // ══════════════════════════════════════════════════════════
        // ROADMAP DETAIL — Academic & Career tracks unlock independently
        // ══════════════════════════════════════════════════════════
        public async Task<RoadmapDetailVM?> GetRoadmapDetailAsync(int roadmapId, int studentId)
        {
            var roadmap = await _db.Roadmaps
                .FirstOrDefaultAsync(r => r.roadmap_id == roadmapId && r.student_id == studentId);

            if (roadmap == null) return null;

            var profile = await _db.StudentProfiles.FirstOrDefaultAsync(p => p.student_id == studentId);

            var topSkills = await (
                from ss in _db.StudentSkills
                join sk in _db.Skills on ss.skill_id equals sk.skill_id
                where ss.student_id == studentId
                orderby (ss.proficiency_level == "Advanced" ? 3 : ss.proficiency_level == "Intermediate" ? 2 : 1) descending
                select sk.skill_name
            ).Take(6).ToListAsync();

            string careerTitle = roadmap.career_id.HasValue
                ? (await _db.Careers.Where(c => c.career_id == roadmap.career_id.Value).Select(c => c.title).FirstOrDefaultAsync()) ?? ""
                : "";

            var steps = await _db.RoadmapSteps
                .Where(s => s.roadmap_id == roadmapId)
                .OrderBy(s => s.step_order)
                .ToListAsync();

            var progressMap = await _db.RoadmapProgresses
                .Where(p => p.student_id == studentId &&
                            steps.Select(s => s.step_id).Contains(p.step_id))
                .ToDictionaryAsync(p => p.step_id, p => p.status);

            var stepVMs = steps.Select(s => new RoadmapStepVM
            {
                StepId = s.step_id,
                StepTitle = s.step_title,
                Description = s.description,
                StepOrder = s.step_order,
                ResourceUrl = s.resource_url,
                ProgressStatus = progressMap.GetValueOrDefault(s.step_id, RoadmapStatus.Pending)
            }).ToList();

            int total = stepVMs.Count;
            int completed = stepVMs.Count(s => s.ProgressStatus == RoadmapStatus.Completed);

            var grouped = stepVMs
                .GroupBy(s => RoadmapPhaseGrouper.GetPhaseName(s.StepTitle))
                .ToDictionary(g => g.Key, g => g.OrderBy(s => s.StepOrder).ToList());

            var phases = new List<RoadmapPhaseVM>();

            // Academic aur Career tracks ab independently unlock hote hain —
            // "Mixed" roadmap mein ek track dusre ko lock nahi karega.
            var previousCompleteByTrack = new Dictionary<string, bool>
            {
                [RoadmapPhaseGrouper.Track.Academic] = true,
                [RoadmapPhaseGrouper.Track.Career] = true,
                [RoadmapPhaseGrouper.Track.Neutral] = true
            };
            int stepsSoFar = 0;

            // Phases are no longer a fixed list — semester phases are generated
            // dynamically ("Semester 3", "Semester 4"...), so we sort whatever
            // phases actually exist on this roadmap by their order key.
            var orderedPhaseNames = grouped.Keys.OrderBy(p => RoadmapPhaseGrouper.GetOrderKey(p)).ToList();

            foreach (var phaseName in orderedPhaseNames)
            {
                if (!grouped.TryGetValue(phaseName, out var stepsInPhase) || !stepsInPhase.Any())
                    continue;

                string track = RoadmapPhaseGrouper.GetTrack(phaseName);
                bool allDone = stepsInPhase.All(s => s.ProgressStatus == RoadmapStatus.Completed);
                bool unlocked = previousCompleteByTrack[track];
                string status = allDone ? "Completed" : (unlocked ? "Active" : "Locked");

                stepsSoFar += stepsInPhase.Count;
                DateTime? phaseTarget = total > 0
                    ? roadmap.created_at.AddDays(roadmap.duration_months * 30.0 * stepsSoFar / total)
                    : null;

                phases.Add(new RoadmapPhaseVM
                {
                    PhaseName = phaseName,
                    PhaseStatus = status,
                    Description = RoadmapPhaseGrouper.GetDescription(phaseName),
                    Icon = RoadmapPhaseGrouper.GetIcon(phaseName),
                    TargetDate = phaseTarget,
                    Steps = stepsInPhase
                });

                if (!allDone) previousCompleteByTrack[track] = false;
            }

            return new RoadmapDetailVM
            {
                RoadmapId = roadmap.roadmap_id,
                Title = roadmap.title,
                Type = roadmap.type,
                Status = roadmap.status,
                ProgressPercent = total > 0 ? (completed * 100 / total) : 0,
                DurationMonths = roadmap.duration_months,
                TargetEndDate = roadmap.target_end_date,
                Steps = stepVMs,
                Phases = phases,
                EducationLevel = profile?.education_level ?? "",
                Program = profile?.program ?? "",
                UniversityName = profile?.university_name ?? "",
                TopSkills = topSkills,
                Interests = profile?.interests ?? "",
                Goal = profile?.goal ?? "",
                CareerTitle = careerTitle
            };
        }

        // ══════════════════════════════════════════════════════════
        // STEP STATUS UPDATE — locking guard is now track-aware
        // ══════════════════════════════════════════════════════════
        public async Task<bool> UpdateStepStatusAsync(int stepId, int studentId, string newStatus)
        {
            if (!RoadmapStatus.All.Contains(newStatus)) return false;

            var step = await _db.RoadmapSteps.FindAsync(stepId);
            if (step == null) return false;

            var existingProgress = await _db.RoadmapProgresses
                .FirstOrDefaultAsync(p => p.step_id == stepId && p.student_id == studentId);

            if (existingProgress?.status == RoadmapStatus.Completed) return false;

            var allSteps = await _db.RoadmapSteps
                .Where(s => s.roadmap_id == step.roadmap_id)
                .ToListAsync();

            var progressMap = await _db.RoadmapProgresses
                .Where(p => p.student_id == studentId && allSteps.Select(s => s.step_id).Contains(p.step_id))
                .ToDictionaryAsync(p => p.step_id, p => p.status);

            string myPhaseName = RoadmapPhaseGrouper.GetPhaseName(step.step_title);
            string myTrack = RoadmapPhaseGrouper.GetTrack(myPhaseName);
            int myPhaseIndex = RoadmapPhaseGrouper.GetOrderKey(myPhaseName);

            foreach (var s in allSteps)
            {
                string sPhaseName = RoadmapPhaseGrouper.GetPhaseName(s.step_title);

                // Different track (Academic vs Career) — doesn't block each other.
                if (RoadmapPhaseGrouper.GetTrack(sPhaseName) != myTrack) continue;

                int sIndex = RoadmapPhaseGrouper.GetOrderKey(sPhaseName);
                if (sIndex < myPhaseIndex)
                {
                    string prevStatus = progressMap.GetValueOrDefault(s.step_id, RoadmapStatus.Pending);
                    if (prevStatus != RoadmapStatus.Completed) return false;
                }
            }

            if (existingProgress == null)
            {
                existingProgress = new RoadmapProgress { step_id = stepId, student_id = studentId };
                _db.RoadmapProgresses.Add(existingProgress);
            }

            existingProgress.status = newStatus;
            existingProgress.completed_at = newStatus == RoadmapStatus.Completed ? DateTime.Now : null;

            await _db.SaveChangesAsync();

            // If this was a "Learn X" step and it just got marked Completed,
            // add X to the student's actual skill list. Without this,
            // finishing a roadmap step never showed up anywhere else — not
            // in Skill Gap Analysis, not in job matching, nothing — even
            // though the whole point of the step was learning that skill.
            if (newStatus == RoadmapStatus.Completed)
            {
                int learnIdx = step.step_title.IndexOf("Learn ", StringComparison.Ordinal);
                if (learnIdx >= 0)
                {
                    string skillName = step.step_title.Substring(learnIdx + "Learn ".Length).Trim();

                    var matchedSkill = await _db.Skills
                        .FirstOrDefaultAsync(sk => sk.skill_name == skillName);

                    if (matchedSkill != null)
                    {
                        bool alreadyHasIt = await _db.StudentSkills
                            .AnyAsync(ss => ss.student_id == studentId && ss.skill_id == matchedSkill.skill_id);

                        if (!alreadyHasIt)
                        {
                            _db.StudentSkills.Add(new StudentSkill
                            {
                                student_id = studentId,
                                skill_id = matchedSkill.skill_id,
                                proficiency_level = "Beginner"
                            });
                            await _db.SaveChangesAsync();
                        }
                    }
                }
            }

            var roadmap = await _db.Roadmaps.FindAsync(step.roadmap_id);
            if (roadmap != null)
            {
                roadmap.updated_at = DateTime.Now;
                var (total, completedCount) = await GetStepCounts(roadmap.roadmap_id, studentId);
                if (total > 0 && total == completedCount)
                    roadmap.status = "Completed";
                else if (roadmap.status == "Completed")
                    roadmap.status = "Active";

                await _db.SaveChangesAsync();
            }

            return true;
        }

        // ══════════════════════════════════════════════════════════
        // DELETE / PAUSE / RESUME / RENAME
        // ══════════════════════════════════════════════════════════
        public async Task<bool> DeleteRoadmapAsync(int roadmapId, int studentId)
        {
            var roadmap = await _db.Roadmaps
                .FirstOrDefaultAsync(r => r.roadmap_id == roadmapId && r.student_id == studentId);

            if (roadmap == null) return false;

            var steps = await _db.RoadmapSteps
                .Where(s => s.roadmap_id == roadmapId)
                .ToListAsync();

            var stepIds = steps.Select(s => s.step_id).ToList();

            var progressRecords = await _db.RoadmapProgresses
                .Where(p => stepIds.Contains(p.step_id))
                .ToListAsync();

            _db.RoadmapProgresses.RemoveRange(progressRecords);
            _db.RoadmapSteps.RemoveRange(steps);
            _db.Roadmaps.Remove(roadmap);

            await _db.SaveChangesAsync();
            return true;
        }

        public async Task<bool> PauseRoadmapAsync(int roadmapId, int studentId)
        {
            var roadmap = await _db.Roadmaps
                .FirstOrDefaultAsync(r => r.roadmap_id == roadmapId && r.student_id == studentId);

            if (roadmap == null) return false;

            roadmap.status = "Paused";
            roadmap.updated_at = DateTime.Now;
            await _db.SaveChangesAsync();
            return true;
        }

        public async Task<bool> ResumeRoadmapAsync(int roadmapId, int studentId)
        {
            var roadmap = await _db.Roadmaps
                .FirstOrDefaultAsync(r => r.roadmap_id == roadmapId && r.student_id == studentId);

            if (roadmap == null) return false;

            roadmap.status = "Active";
            roadmap.updated_at = DateTime.Now;
            await _db.SaveChangesAsync();
            return true;
        }

        public async Task<bool> UpdateRoadmapTitleAsync(int roadmapId, int studentId, string newTitle)
        {
            var roadmap = await _db.Roadmaps
                .FirstOrDefaultAsync(r => r.roadmap_id == roadmapId && r.student_id == studentId);

            if (roadmap == null) return false;

            roadmap.title = newTitle;
            roadmap.updated_at = DateTime.Now;
            await _db.SaveChangesAsync();
            return true;
        }

        // ══════════════════════════════════════════════════════════
        // REPORT
        // ══════════════════════════════════════════════════════════
        public async Task<RoadmapReportVM> GenerateReportAsync(int studentId)
        {
            var roadmaps = await _db.Roadmaps
                .Where(r => r.student_id == studentId)
                .ToListAsync();

            var breakdown = new List<RoadmapCardVM>();
            int totalStepsAll = 0;
            int completedStepsAll = 0;

            foreach (var r in roadmaps)
            {
                var (total, completed) = await GetStepCounts(r.roadmap_id, studentId);

                totalStepsAll += total;
                completedStepsAll += completed;

                breakdown.Add(new RoadmapCardVM
                {
                    RoadmapId = r.roadmap_id,
                    Title = r.title,
                    Type = r.type,
                    Status = r.status,
                    TotalSteps = total,
                    CompletedSteps = completed,
                    ProgressPercent = total > 0 ? (completed * 100 / total) : 0,
                    CreatedAt = r.created_at,
                    DurationMonths = r.duration_months,
                    TargetEndDate = r.target_end_date
                });
            }

            return new RoadmapReportVM
            {
                TotalRoadmaps = roadmaps.Count,
                ActiveRoadmaps = roadmaps.Count(r => r.status == "Active"),
                CompletedRoadmaps = roadmaps.Count(r => r.status == "Completed"),
                PausedRoadmaps = roadmaps.Count(r => r.status == "Paused"),
                TotalStepsAcrossAll = totalStepsAll,
                CompletedStepsAcrossAll = completedStepsAll,
                OverallProgressPercent = totalStepsAll > 0
                    ? (completedStepsAll * 100 / totalStepsAll)
                    : 0,
                RoadmapBreakdown = breakdown
            };
        }

        // ══════════════════════════════════════════════════════════
        // STEP RESOURCES
        // ══════════════════════════════════════════════════════════
        public async Task<StepResourcesVM> GetStepResourcesAsync(int stepId, int studentId)
        {
            var step = await _db.RoadmapSteps.FindAsync(stepId);
            if (step == null) return new StepResourcesVM();

            var vm = new StepResourcesVM { StepTitle = step.step_title };

            // Titles can now be plain ("Learn JavaScript") or semester-prefixed
            // ("Semester 3: Learn JavaScript"), so look for "Learn " anywhere,
            // not just at the very start.
            int learnIdx = step.step_title.IndexOf("Learn ", StringComparison.Ordinal);

            if (learnIdx >= 0)
            {
                string skillName = step.step_title.Substring(learnIdx + "Learn ".Length).Trim();

                var courses = await _db.InstituteCourses
                    .Include(c => c.Institute)
                    .Where(c => c.course_name.Contains(skillName))
                    .ToListAsync();

                vm.Courses = courses.Select(c => new CourseResourceVM
                {
                    CourseName = c.course_name,
                    InstituteName = c.Institute?.name ?? "Unknown Institute",
                    Duration = c.duration ?? "N/A",
                    Fee = c.fee ?? "N/A",
                    Website = c.Institute?.website
                }).ToList();
            }
            else if (step.step_title.StartsWith("Semester") || step.step_title.StartsWith("Year") ||
                     step.step_title == "Complete Your Academic Requirements")
            {
                var student = await _db.StudentProfiles
                    .FirstOrDefaultAsync(s => s.student_id == studentId);

                var allUnis = await _db.Universities
                    .Where(u => u.type != "College")
                    .ToListAsync();
                string? term = student?.field_of_study ?? student?.program;

                var matched = !string.IsNullOrWhiteSpace(term)
                    ? allUnis.Where(u => !string.IsNullOrWhiteSpace(u.programs) &&
                                          u.programs.Contains(term, StringComparison.OrdinalIgnoreCase)).ToList()
                    : new List<University>();

                if (!matched.Any())
                    matched = allUnis.OrderBy(u => u.ranking ?? 99).Take(3).ToList();

                vm.Universities = matched.Select(u => new UniversityResourceVM
                {
                    Name = u.name,
                    Location = u.location ?? "N/A",
                    Ranking = u.ranking,
                    Website = u.website
                }).ToList();
            }

            return vm;
        }

        // ══════════════════════════════════════════════════════════
        // NOTIFICATIONS
        // ══════════════════════════════════════════════════════════
        public async Task CheckAndCreateNotificationsAsync(int studentId)
        {
            var student = await _db.StudentProfiles.FirstOrDefaultAsync(s => s.student_id == studentId);
            if (student == null) return;
            int userId = student.user_id;

            var roadmaps = await _db.Roadmaps
                .Where(r => r.student_id == studentId && r.status == "Active")
                .ToListAsync();

            foreach (var r in roadmaps)
            {
                if (r.target_end_date.HasValue)
                {
                    int daysLeft = (int)Math.Ceiling((r.target_end_date.Value - DateTime.Now).TotalDays);

                    if (daysLeft < 0)
                    {
                        await CreateNotificationIfNotExists(userId, "RoadmapOverdue", r.roadmap_id,
                            $"⏰ Overdue: {r.title}",
                            $"Your roadmap \"{r.title}\" has passed its target end date. Update your progress or extend the duration.");
                    }
                    else if (daysLeft <= 7)
                    {
                        await CreateNotificationIfNotExists(userId, "RoadmapDeadline", r.roadmap_id,
                            $"⏳ {daysLeft} days left: {r.title}",
                            $"\"{r.title}\" is due in {daysLeft} day{(daysLeft == 1 ? "" : "s")}. Stay on track!");
                    }
                }

                var detail = await GetRoadmapDetailAsync(r.roadmap_id, studentId);
                var activePhase = detail?.Phases.FirstOrDefault(p => p.PhaseStatus == "Active");

                if (activePhase?.TargetDate.HasValue == true)
                {
                    int phaseDays = (int)Math.Ceiling((activePhase.TargetDate.Value - DateTime.Now).TotalDays);
                    if (phaseDays >= 0 && phaseDays <= 5)
                    {
                        await CreateNotificationIfNotExists(userId, "PhaseDeadline", r.roadmap_id,
                            $"📌 {activePhase.PhaseName} due soon",
                            $"The \"{activePhase.PhaseName}\" phase ({r.title}) is targeted for around {activePhase.TargetDate.Value:MMM d}.");
                    }
                }
            }
        }

        private async Task CreateNotificationIfNotExists(int userId, string type, int refId, string title, string body)
        {
            bool exists = await _db.Notifications.AnyAsync(n =>
                n.user_id == userId && n.type == type && n.ref_id == refId &&
                !n.is_read && n.created_at >= DateTime.Now.AddDays(-3));

            if (exists) return;

            _db.Notifications.Add(new Notification
            {
                user_id = userId,
                type = type,
                title = title,
                body = body,
                ref_id = refId,
                is_read = false,
                created_at = DateTime.Now
            });
            await _db.SaveChangesAsync();
        }

        // ══════════════════════════════════════════════════════════
        // PRIVATE HELPER
        // ══════════════════════════════════════════════════════════
        private async Task<(int total, int completed)> GetStepCounts(int roadmapId, int studentId)
        {
            var stepIds = await _db.RoadmapSteps
                .Where(s => s.roadmap_id == roadmapId)
                .Select(s => s.step_id)
                .ToListAsync();

            int total = stepIds.Count;

            int completed = await _db.RoadmapProgresses
                .CountAsync(p => stepIds.Contains(p.step_id) &&
                                 p.student_id == studentId &&
                                 p.status == RoadmapStatus.Completed);

            return (total, completed);
        }
    }

    internal record RoadmapStepDraft(string Title, string Description);
}