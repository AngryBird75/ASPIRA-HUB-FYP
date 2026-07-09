namespace AspiraHub.ViewModels.Dashboard
{
    public class AdminCompaniesListVM
    {
        public List<AdminCompanyRowVM> Companies { get; set; } = new();
        public string Search { get; set; } = "";
        public string VerifiedFilter { get; set; } = "All"; // All / Verified / Unverified
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 15;
        public int TotalCount { get; set; }
        public int TotalPages => PageSize > 0 ? (int)Math.Ceiling(TotalCount / (double)PageSize) : 1;
    }

    public class AdminCompanyRowVM
    {
        public int CompanyId { get; set; }
        public int UserId { get; set; }
        public string CompanyName { get; set; } = "";
        public string Email { get; set; } = "";
        public string? Industry { get; set; }
        public string? Location { get; set; }
        public string? LogoUrl { get; set; }
        public bool IsVerified { get; set; }
        public bool IsActive { get; set; }
        public int JobsCount { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class AdminCompanyDetailVM
    {
        public int CompanyId { get; set; }
        public int UserId { get; set; }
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
        public bool IsActive { get; set; }
        public DateTime CreatedAt { get; set; }
        public string UniqueKey { get; set; } = "";

        public List<AdminCompanyJobRowVM> Jobs { get; set; } = new();
    }

    public class AdminCompanyJobRowVM
    {
        public int JobId { get; set; }
        public string Title { get; set; } = "";
        public string Status { get; set; } = "";
        public int Applications { get; set; }
        public int Views { get; set; }
        public DateTime PostedDate { get; set; }
    }
}
