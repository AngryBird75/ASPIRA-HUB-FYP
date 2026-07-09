using AspiraHub.Data;
using AspiraHub.Models;
using Microsoft.EntityFrameworkCore;

namespace AspiraHub.Services
{
    // Skills table hi single source of truth hai — Step3 ka dropdown
    // aur server-side validation dono isi se aate hain, koi free text allowed nahi
    public class SkillCatalogService : ISkillCatalogService
    {
        private readonly AppDbContext _db;
        public SkillCatalogService(AppDbContext db) => _db = db;

        public async Task<List<string>> GetAllSkillNamesAsync()
            => await _db.Skills
                .OrderBy(s => s.skill_name)
                .Select(s => s.skill_name)
                .ToListAsync();

        // Mirrors the vw_SkillsByDepartment view's logic: a skill is shown
        // if it's tagged 'General' or matches the program's own category.
        public async Task<List<string>> GetSkillNamesForProgramAsync(int? programId)
        {
            string? category = null;

            if (programId.HasValue)
            {
                category = await _db.DegreePrograms
                    .Where(p => p.program_id == programId.Value)
                    .Select(p => p.category)
                    .FirstOrDefaultAsync();
            }

            // No program selected, or program isn't categorized yet —
            // don't hide anything the student might need.
            if (string.IsNullOrWhiteSpace(category))
                return await GetAllSkillNamesAsync();

            return await _db.Skills
                .Where(s => s.category == "General" || s.category == category)
                .OrderBy(s => s.skill_name)
                .Select(s => s.skill_name)
                .ToListAsync();
        }

        public async Task<Skill?> FindByNameAsync(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return null;
            string normalized = name.Trim().ToLower();
            return await _db.Skills
                .FirstOrDefaultAsync(s => s.skill_name.ToLower() == normalized);
        }
    }
}