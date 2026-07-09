using AspiraHub.Data;
using AspiraHub.Models;
using AspiraHub.ViewModels.Learning;
using Microsoft.EntityFrameworkCore;

namespace AspiraHub.Services
{
    public class LearningService : ILearningService
    {
        private readonly AppDbContext _db;

        public LearningService(AppDbContext db)
        {
            _db = db;
        }

        // ══════════════════════════════════════════════════════════
        // RECOMMENDED COURSES
        // ══════════════════════════════════════════════════════════
        public async Task<RecommendedCoursesVM> GetRecommendedCoursesAsync(int studentId)
        {
            var student = await _db.StudentProfiles.FindAsync(studentId);
            if (student == null) return new RecommendedCoursesVM();

            var studentSkillIds = await _db.StudentSkills
                .Where(ss => ss.student_id == studentId)
                .Select(ss => ss.skill_id)
                .ToListAsync();

            var allSkills = await _db.Skills
                .Where(s => !studentSkillIds.Contains(s.skill_id))
                .ToListAsync();

            var courses = new List<RecommendedCourseVM>();

            foreach (var skill in allSkills.Take(10))
            {
                var matched = await _db.InstituteCourses
                    .Include(c => c.Institute)
                    .Where(c => c.course_name.Contains(skill.skill_name))
                    .FirstOrDefaultAsync();

                if (matched != null)
                {
                    courses.Add(new RecommendedCourseVM
                    {
                        CourseId = matched.course_id,
                        CourseName = matched.course_name,
                        InstituteName = matched.Institute?.name ?? "Unknown Institute",
                        Duration = matched.duration ?? "N/A",
                        Fee = matched.fee ?? "N/A",
                        Reason = $"Builds your missing skill: {skill.skill_name}"
                    });
                }
            }

            return new RecommendedCoursesVM { Courses = courses };
        }

        // ══════════════════════════════════════════════════════════
        // UNIVERSITY RECOMMENDATIONS (legacy)
        // ══════════════════════════════════════════════════════════
        public async Task<UniversityRecsVM> GetUniversityRecommendationsAsync(int studentId)
        {
            var student = await _db.StudentProfiles.FindAsync(studentId);
            if (student == null) return new UniversityRecsVM();

            var allUniversities = await _db.Universities.ToListAsync();
            var matched = new List<UniversityRecVM>();

            string? searchTerm = !string.IsNullOrWhiteSpace(student.goal)
                ? student.goal
                : student.program;

            foreach (var uni in allUniversities)
            {
                bool matches = !string.IsNullOrWhiteSpace(searchTerm) &&
                               !string.IsNullOrWhiteSpace(uni.programs) &&
                               uni.programs.Contains(searchTerm, StringComparison.OrdinalIgnoreCase);

                if (matches)
                {
                    matched.Add(new UniversityRecVM
                    {
                        UniversityId = uni.university_id,
                        Name = uni.name,
                        Location = uni.location ?? "",
                        Ranking = uni.ranking,
                        Type = uni.type ?? "",
                        FeeStructure = uni.fee_structure ?? "",
                        Reason = $"Offers programs related to {searchTerm}"
                    });
                }
            }

            return new UniversityRecsVM { Universities = matched };
        }

        // ══════════════════════════════════════════════════════════
        // UNIVERSITY EXPLORER — search + filters + full DB fields
        // ══════════════════════════════════════════════════════════
        public async Task<UniversityExplorerVM> SearchUniversitiesAsync(UniversitySearchFilter filter)
        {
            var query = _db.Universities.AsQueryable();

            if (!string.IsNullOrWhiteSpace(filter.SearchTerm))
            {
                string term = filter.SearchTerm.Trim();
                query = query.Where(u => u.name.Contains(term)
                                       || (u.programs != null && u.programs.Contains(term))
                                       || (u.location != null && u.location.Contains(term)));
            }

            if (!string.IsNullOrWhiteSpace(filter.City))
                query = query.Where(u => u.location == filter.City);

            if (!string.IsNullOrWhiteSpace(filter.Type))
                query = query.Where(u => u.type == filter.Type);

            if (!string.IsNullOrWhiteSpace(filter.Environment))
                query = query.Where(u => u.environment == filter.Environment);

            if (filter.MaxBudget.HasValue)
                query = query.Where(u => u.avg_fee_per_semester == null || u.avg_fee_per_semester <= filter.MaxBudget);

            var results = await query.OrderBy(u => u.ranking ?? 999).ToListAsync();

            var cities = await _db.Universities
                .Where(u => u.location != null)
                .Select(u => u.location!)
                .Distinct()
                .OrderBy(c => c)
                .ToListAsync();

            var types = await _db.Universities
                .Where(u => u.type != null)
                .Select(u => u.type!)
                .Distinct()
                .OrderBy(t => t)
                .ToListAsync();

            return new UniversityExplorerVM
            {
                Filter = filter,
                AvailableCities = cities,
                AvailableTypes = types,
                Results = results.Select(u => new UniversityCardVM
                {
                    UniversityId = u.university_id,
                    Name = u.name,
                    Location = u.location ?? "N/A",
                    Ranking = u.ranking,
                    Type = u.type ?? "N/A",
                    Environment = u.environment ?? "N/A",
                    AvgFeePerSemester = u.avg_fee_per_semester,
                    FeeStructure = u.fee_structure ?? "",
                    Programs = u.programs ?? "",
                    Website = u.website,
                    Description = u.description,
                    Facilities = u.facilities,
                    AdmissionOpenDate = u.admission_open_date,
                    ContactPhone = u.contact_phone,
                    ContactEmail = u.contact_email,
                    Latitude = u.latitude,
                    Longitude = u.longitude
                }).ToList()
            };
        }

        public async Task<bool> SuggestUniversityAsync(int studentId, SuggestUniversityVM vm)
        {
            if (string.IsNullOrWhiteSpace(vm.UniversityName)) return false;

            _db.UniversitySuggestions.Add(new UniversitySuggestion
            {
                student_id = studentId,
                university_name = vm.UniversityName.Trim(),
                city = vm.City?.Trim(),
                note = vm.Note?.Trim(),
                submitted_at = DateTime.Now,
                status = "Pending"
            });

            await _db.SaveChangesAsync();
            return true;
        }

        // ══════════════════════════════════════════════════════════
        // COURSES / INSTITUTES EXPLORER
        // ══════════════════════════════════════════════════════════
        public async Task<InstituteExplorerVM> SearchInstitutesAsync(InstituteSearchFilter filter)
        {
            var query = _db.Institutes.Include(i => i.Courses).AsQueryable();

            if (!string.IsNullOrWhiteSpace(filter.SearchTerm))
            {
                string term = filter.SearchTerm.Trim();
                query = query.Where(i => i.name.Contains(term)
                                       || i.Courses.Any(c => c.course_name.Contains(term)));
            }

            if (!string.IsNullOrWhiteSpace(filter.City))
                query = query.Where(i => i.city == filter.City);

            if (!string.IsNullOrWhiteSpace(filter.Mode))
                query = query.Where(i => i.mode == filter.Mode);

            if (!string.IsNullOrWhiteSpace(filter.Type))
                query = query.Where(i => i.type == filter.Type);

            var institutes = await query.OrderBy(i => i.name).ToListAsync();

            var cities = await _db.Institutes
                .Where(i => i.city != null)
                .Select(i => i.city!)
                .Distinct()
                .OrderBy(c => c)
                .ToListAsync();

            var types = await _db.Institutes
                .Where(i => i.type != null)
                .Select(i => i.type!)
                .Distinct()
                .OrderBy(t => t)
                .ToListAsync();

            return new InstituteExplorerVM
            {
                Filter = filter,
                AvailableCities = cities,
                AvailableTypes = types,
                Results = institutes.Select(i => new InstituteCardVM
                {
                    InstituteId = i.institute_id,
                    Name = i.name,
                    City = i.city,
                    Mode = i.mode,
                    Type = i.type,
                    Website = i.website,
                    Contact = i.contact,
                    Courses = i.Courses.Select(c => new CourseCardVM
                    {
                        CourseId = c.course_id,
                        CourseName = c.course_name,
                        Duration = c.duration,
                        Fee = c.fee,
                        CertificateCriteria = c.certificate_criteria
                    }).ToList()
                }).ToList()
            };
        }

        // ══════════════════════════════════════════════════════════
        // MY LEARNING PROGRESS
        // ══════════════════════════════════════════════════════════
        public async Task<MyLearningProgressVM> GetMyProgressAsync(int studentId)
        {
            var roadmaps = await _db.Roadmaps
                .Where(r => r.student_id == studentId)
                .ToListAsync();

            var roadmapIds = roadmaps.Select(r => r.roadmap_id).ToList();

            var stepIds = await _db.RoadmapSteps
                .Where(s => roadmapIds.Contains(s.roadmap_id))
                .Select(s => s.step_id)
                .ToListAsync();

            int totalSteps = stepIds.Count;

            int doneSteps = await _db.RoadmapProgresses
                .CountAsync(p => stepIds.Contains(p.step_id)
                               && p.student_id == studentId
                               && p.status == RoadmapStatus.Completed);

            return new MyLearningProgressVM
            {
                CoursesInProgress = 0,
                CoursesCompleted = 0,
                TotalRoadmaps = roadmaps.Count,
                RoadmapStepsTotal = totalSteps,
                RoadmapStepsDone = doneSteps,
                OverallProgressPercent = totalSteps > 0 ? (doneSteps * 100 / totalSteps) : 0
            };
        }
    }
}