using System.ComponentModel.DataAnnotations;

namespace AspiraHub.ViewModels.Learning
{
    public class RecommendedCoursesVM
    {
        public List<RecommendedCourseVM> Courses { get; set; } = new();
    }

    public class RecommendedCourseVM
    {
        public int CourseId { get; set; }
        public string CourseName { get; set; } = "";
        public string InstituteName { get; set; } = "";
        public string Duration { get; set; } = "";
        public string Fee { get; set; } = "";
        public string Reason { get; set; } = "";
    }

    public class UniversityRecsVM
    {
        public List<UniversityRecVM> Universities { get; set; } = new();
    }

    public class UniversityRecVM
    {
        public int UniversityId { get; set; }
        public string Name { get; set; } = "";
        public string Location { get; set; } = "";
        public int? Ranking { get; set; }
        public string Type { get; set; } = "";
        public string FeeStructure { get; set; } = "";
        public string Reason { get; set; } = "";
    }

    public class MyLearningProgressVM
    {
        public int CoursesInProgress { get; set; }
        public int CoursesCompleted { get; set; }
        public int TotalRoadmaps { get; set; }
        public int RoadmapStepsTotal { get; set; }
        public int RoadmapStepsDone { get; set; }
        public int OverallProgressPercent { get; set; }
    }

    // ── University Explorer ──────────────────────────────
    public class UniversityExplorerVM
    {
        public UniversitySearchFilter Filter { get; set; } = new();
        public List<UniversityCardVM> Results { get; set; } = new();
        public List<string> AvailableCities { get; set; } = new();
        public List<string> AvailableTypes { get; set; } = new();
    }

    public class UniversitySearchFilter
    {
        public string? SearchTerm { get; set; }
        public string? City { get; set; }
        public string? Type { get; set; }
        public string? Environment { get; set; }
        public int? MaxBudget { get; set; }
    }

    public class UniversityCardVM
    {
        public int UniversityId { get; set; }
        public string Name { get; set; } = "";
        public string Location { get; set; } = "";
        public int? Ranking { get; set; }
        public string Type { get; set; } = "";
        public string Environment { get; set; } = "";
        public int? AvgFeePerSemester { get; set; }
        public string FeeStructure { get; set; } = "";
        public string Programs { get; set; } = "";
        public string? Website { get; set; }

        public string? Description { get; set; }
        public string? Facilities { get; set; }
        public DateTime? AdmissionOpenDate { get; set; }
        public string? ContactPhone { get; set; }
        public string? ContactEmail { get; set; }
        public double? Latitude { get; set; }
        public double? Longitude { get; set; }
        public string? MapLink => (Latitude.HasValue && Longitude.HasValue)
            ? $"https://www.google.com/maps?q={Latitude},{Longitude}"
            : null;
    }

    public class SuggestUniversityVM
    {
        [Required(ErrorMessage = "Please enter the university name.")]
        [MaxLength(200)]
        public string UniversityName { get; set; } = "";

        [MaxLength(100)]
        public string? City { get; set; }

        [MaxLength(500)]
        public string? Note { get; set; }
    }

    // ── Institute / Courses Explorer ──────────────────────
    public class InstituteExplorerVM
    {
        public InstituteSearchFilter Filter { get; set; } = new();
        public List<InstituteCardVM> Results { get; set; } = new();
        public List<string> AvailableCities { get; set; } = new();
        public List<string> AvailableTypes { get; set; } = new();
    }

    public class InstituteSearchFilter
    {
        public string? SearchTerm { get; set; }
        public string? City { get; set; }
        public string? Mode { get; set; }
        public string? Type { get; set; }
    }

    public class InstituteCardVM
    {
        public int InstituteId { get; set; }
        public string Name { get; set; } = "";
        public string? City { get; set; }
        public string? Mode { get; set; }
        public string? Type { get; set; }
        public string? Website { get; set; }
        public string? Contact { get; set; }
        public List<CourseCardVM> Courses { get; set; } = new();
    }

    public class CourseCardVM
    {
        public int CourseId { get; set; }
        public string CourseName { get; set; } = "";
        public string? Duration { get; set; }
        public string? Fee { get; set; }
        public string? CertificateCriteria { get; set; }
    }
}