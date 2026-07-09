using AspiraHub.Models;
using AspiraHub.ViewModels;

namespace AspiraHub.Services
{
    public interface IDegreeService
    {
        Task<List<DegreeProgramOption>> GetActiveProgramsAsync();

        // Same as above but narrowed to one education level, so a
        // "Intermediate" student never sees Bachelor's/Master's programs
        // in the dropdown (and vice versa).
        Task<List<DegreeProgramOption>> GetActiveProgramsByLevelAsync(string educationLevel);

        Task<bool> SaveStep1BAsync(int userId, OnboardingStep1BVM vm);
        Task<DegreeProgram?> GetStudentProgramAsync(int studentId);

        // Used by Step1B's POST handler to re-verify (server-side) that the
        // posted DegreeProgramId is real, belongs to the chosen education
        // level, and that CurrentSemester is within that program's actual
        // total_semesters — a dropdown + [Range] alone can't guarantee this
        // against a hand-crafted request.
        Task<DegreeProgram?> GetProgramByIdAsync(int programId);

        // University catalog — backs the Step 2 dropdown so students can
        // only pick a real, DB-registered university (no free text).
        // Intermediate students are shown Colleges (University.type == "College"),
        // everyone else is shown actual Universities — falls back to the full
        // list if that specific type isn't in the DB yet, so no one is ever
        // stuck with an empty dropdown.
        Task<List<UniversityOption>> GetUniversityOptionsAsync(string? educationLevel);
        Task<University?> GetUniversityByIdAsync(int universityId);
    }
}