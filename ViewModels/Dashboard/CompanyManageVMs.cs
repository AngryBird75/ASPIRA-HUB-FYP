namespace AspiraHub.ViewModels.Dashboard
{
    // ── My Job Posts ──────────────────────────────────
    public class CompanyJobsListVM
    {
        public List<CompanyJobVM> Jobs { get; set; } = new();
        public string Search { get; set; } = "";
        public string StatusFilter { get; set; } = "All";
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 10;
        public int TotalCount { get; set; }
        public int TotalPages => PageSize > 0 ? (int)Math.Ceiling(TotalCount / (double)PageSize) : 1;
        public bool IsVerified { get; set; }
    }

    // ── Post / Edit Job ───────────────────────────────
    public class JobPostFormVM
    {
        public int? JobId { get; set; } // null = create, set = edit
        public string Title { get; set; } = "";
        public string? Description { get; set; }
        public string? Location { get; set; }
        public string? IndustryType { get; set; }
        public string? JobType { get; set; } // Internship / Full-time / Part-time
        public string? Salary { get; set; }
        public string? JobTime { get; set; }
        public string? Experience { get; set; }
        public string? ContactEmail { get; set; }
        public string? Website { get; set; }
        public DateTime? Deadline { get; set; }
        public List<int> SelectedSkillIds { get; set; } = new();

        public List<SkillOptionVM> AllSkills { get; set; } = new();
        public bool IsVerified { get; set; }
    }

    public class SkillOptionVM
    {
        public int SkillId { get; set; }
        public string Name { get; set; } = "";
        public string? Category { get; set; }
        public bool Selected { get; set; }
    }

    // ── Applications ──────────────────────────────────
    public class CompanyApplicationsListVM
    {
        public List<CompanyApplicationRowVM> Applications { get; set; } = new();
        public List<CompanyJobFilterOptionVM> JobOptions { get; set; } = new();
        public int? JobIdFilter { get; set; }
        public string StatusFilter { get; set; } = "All";
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 15;
        public int TotalCount { get; set; }
        public int TotalPages => PageSize > 0 ? (int)Math.Ceiling(TotalCount / (double)PageSize) : 1;
    }

    public class CompanyJobFilterOptionVM
    {
        public int JobId { get; set; }
        public string Title { get; set; } = "";
    }

    public class CompanyApplicationRowVM
    {
        public int ApplicationId { get; set; }
        public int JobId { get; set; }
        public string JobTitle { get; set; } = "";
        public string StudentName { get; set; } = "";
        public string StudentEmail { get; set; } = "";
        public string Status { get; set; } = "";
        public string? ResumeUrl { get; set; }
        public string? CoverLetter { get; set; }
        public DateTime AppliedAt { get; set; }
    }

    // ── Company Profile ───────────────────────────────
    public class CompanyProfileEditVM
    {
        public string CompanyName { get; set; } = "";
        public string Email { get; set; } = "";
        public string? Industry { get; set; }
        public string? Location { get; set; }
        public string? Description { get; set; }
        public string? Website { get; set; }
        public string? LogoUrl { get; set; }
        public string? EmployeeCount { get; set; }
        public int? FoundedYear { get; set; }
        public bool IsVerified { get; set; }
        public DateTime CreatedAt { get; set; }
        public string UniqueKey { get; set; } = "";
    }

    // ── Notifications ─────────────────────────────────
    public class CompanyNotificationsVM
    {
        public List<Models.Notification> Notifications { get; set; } = new();
        public int UnreadCount { get; set; }
    }
}
