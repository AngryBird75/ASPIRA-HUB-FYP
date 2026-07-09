using AspiraHub.Models;

namespace AspiraHub.Services
{
    public interface ISkillCatalogService
    {
        Task<List<string>> GetAllSkillNamesAsync();

        // Skills relevant to a specific degree program's category, plus
        // any 'General' skills. Falls back to the full catalog when the
        // program has no category set (or programId is null) so nothing
        // gets hidden for programs we haven't categorized yet.
        Task<List<string>> GetSkillNamesForProgramAsync(int? programId);

        Task<Skill?> FindByNameAsync(string name);
    }
}