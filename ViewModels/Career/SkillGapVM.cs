namespace AspiraHub.ViewModels.Career
{
    public class SkillGapVM
    {
        public int CareerId { get; set; }
        public string CareerTitle { get; set; } = "";
        public int MatchPercent { get; set; }

        public List<SkillStatusVM> HaveSkills { get; set; } = new();

        // Skills the student has SOME level in, but not deep enough for
        // what this career typically expects (e.g. "Beginner" Python for a
        // role where Python is "Critical" — that really wants "Advanced").
        // Previously any level at all counted as fully "have", which hid
        // this distinction entirely.
        public List<SkillStatusVM> PartialSkills { get; set; } = new();

        public List<SkillStatusVM> MissingSkills { get; set; } = new();

        public List<CourseSuggestionVM> SuggestedCourses { get; set; } = new();
    }

    public class SkillStatusVM
    {
        public string SkillName { get; set; } = "";
        public string ImportanceLevel { get; set; } = "";
        public string? CurrentLevel { get; set; }
        public string? GapLevel { get; set; }

        // What level this career typically expects for this skill, derived
        // from importance (Critical→Advanced, High→Intermediate, else
        // Beginner) — shown next to CurrentLevel so the gap is visible at a
        // glance instead of just "you have it / you don't".
        public string? ExpectedLevel { get; set; }
    }

    public class CourseSuggestionVM
    {
        public string SkillName { get; set; } = "";
        public string Text { get; set; } = "";
        public int? CourseId { get; set; }
        public string? CourseName { get; set; }
    }
}