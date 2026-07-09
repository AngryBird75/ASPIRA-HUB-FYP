using AspiraHub.Data;
using AspiraHub.Models;
using AspiraHub.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace AspiraHub.Services
{
    public class DegreeService : IDegreeService
    {
        private readonly AppDbContext _db;

        public DegreeService(AppDbContext db)
        {
            _db = db;
        }

        public async Task<List<DegreeProgramOption>> GetActiveProgramsAsync()
        {
            return await _db.DegreePrograms
                .Where(p => p.is_active)
                .OrderBy(p => p.education_level)
                .ThenBy(p => p.program_name)
                .Select(p => new DegreeProgramOption
                {
                    ProgramId = p.program_id,
                    ProgramName = p.program_name,
                    FullName = p.full_name ?? p.program_name,
                    TotalSemesters = p.total_semesters
                })
                .ToListAsync();
        }

        public async Task<List<DegreeProgramOption>> GetActiveProgramsByLevelAsync(string educationLevel)
        {
            return await _db.DegreePrograms
                .Where(p => p.is_active && p.education_level == educationLevel)
                .OrderBy(p => p.program_name)
                .Select(p => new DegreeProgramOption
                {
                    ProgramId = p.program_id,
                    ProgramName = p.program_name,
                    FullName = p.full_name ?? p.program_name,
                    TotalSemesters = p.total_semesters
                })
                .ToListAsync();
        }

        public async Task<DegreeProgram?> GetProgramByIdAsync(int programId)
            => await _db.DegreePrograms.FirstOrDefaultAsync(p => p.program_id == programId && p.is_active);

        public async Task<bool> SaveStep1BAsync(int userId, OnboardingStep1BVM vm)
        {
            var profile = await _db.StudentProfiles
                .FirstOrDefaultAsync(s => s.user_id == userId);

            if (profile == null) return false;

            // Defense in depth: re-verify the program is real and the
            // semester is actually within range, even if the controller
            // already checked (in case this is ever called from elsewhere).
            var program = await _db.DegreePrograms
                .FirstOrDefaultAsync(p => p.program_id == vm.DegreeProgramId && p.is_active);

            if (program == null) return false;
            if (vm.CurrentSemester < 1 || vm.CurrentSemester > program.total_semesters) return false;

            profile.degree_program_id = vm.DegreeProgramId;
            profile.current_semester = vm.CurrentSemester;
            profile.program = program.program_name;

            await _db.SaveChangesAsync();
            return true;
        }

        public async Task<DegreeProgram?> GetStudentProgramAsync(int studentId)
        {
            var profile = await _db.StudentProfiles.FindAsync(studentId);
            if (profile?.degree_program_id == null) return null;

            return await _db.DegreePrograms.FindAsync(profile.degree_program_id.Value);
        }

        public async Task<List<UniversityOption>> GetUniversityOptionsAsync(string? educationLevel)
        {
            string wantedType = educationLevel == "Intermediate" ? "College" : "University";

            var filtered = await _db.Universities
                .Where(u => u.type == wantedType)
                .OrderBy(u => u.name)
                .Select(u => new UniversityOption { UniversityId = u.university_id, Name = u.name })
                .ToListAsync();

            if (filtered.Any()) return filtered;

            // Fallback — that type isn't in the DB yet, don't leave the student
            // with an empty dropdown they can't get past.
            return await _db.Universities
                .OrderBy(u => u.name)
                .Select(u => new UniversityOption { UniversityId = u.university_id, Name = u.name })
                .ToListAsync();
        }

        public async Task<University?> GetUniversityByIdAsync(int universityId)
            => await _db.Universities.FindAsync(universityId);
    }
}