namespace AspiraHub.ViewModels.Dashboard
{
    public class StudentProfileEditVM
    {
        public string Name { get; set; } = "";
        public string Email { get; set; } = "";
        public string? Phone { get; set; }
        public string? City { get; set; }
        public string? Bio { get; set; }
        public string EducationLevel { get; set; } = "";
        public string? Program { get; set; }
        public string? UniversityName { get; set; }
        public string? FieldOfStudy { get; set; }
        public string? Interests { get; set; }
        public string? Goal { get; set; }
        public string? ResumeUrl { get; set; }
        public string? LinkedinUrl { get; set; }
        public int ProfileCompletion { get; set; }
        public string UniqueKey { get; set; } = "";

        public List<StudentSkillRowVM> Skills { get; set; } = new();
        public List<string> SkillCatalog { get; set; } = new();
    }

    public class StudentSkillRowVM
    {
        public int SkillId { get; set; }
        public string SkillName { get; set; } = "";
        public string ProficiencyLevel { get; set; } = "";
    }
}
