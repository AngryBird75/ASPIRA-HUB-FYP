using AspiraHub.ViewModels.Learning;

namespace AspiraHub.Services
{
    public interface ILearningService
    {
        Task<RecommendedCoursesVM> GetRecommendedCoursesAsync(int studentId);
        Task<UniversityRecsVM> GetUniversityRecommendationsAsync(int studentId);
        Task<MyLearningProgressVM> GetMyProgressAsync(int studentId);
        Task<UniversityExplorerVM> SearchUniversitiesAsync(UniversitySearchFilter filter);
        Task<bool> SuggestUniversityAsync(int studentId, SuggestUniversityVM vm);
        Task<InstituteExplorerVM> SearchInstitutesAsync(InstituteSearchFilter filter);
    }
}