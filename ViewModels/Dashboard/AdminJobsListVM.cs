namespace AspiraHub.ViewModels.Dashboard
{
    public class AdminJobsListVM
    {
        public List<AdminJobRowVM> Jobs { get; set; } = new();
        public string Search { get; set; } = "";
        public string StatusFilter { get; set; } = "All";
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 15;
        public int TotalCount { get; set; }
        public int TotalPages => PageSize > 0 ? (int)Math.Ceiling(TotalCount / (double)PageSize) : 1;
    }

    public class AdminJobRowVM
    {
        public int JobId { get; set; }
        public string Title { get; set; } = "";
        public string Company { get; set; } = "";
        public string JobType { get; set; } = "";
        public string Location { get; set; } = "";
        public string Status { get; set; } = "";
        public int Views { get; set; }
        public int Applications { get; set; }
        public DateTime PostedDate { get; set; }
        public DateTime? Deadline { get; set; }
    }
}
