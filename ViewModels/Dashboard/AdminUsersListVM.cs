namespace AspiraHub.ViewModels.Dashboard
{
    public class AdminUsersListVM
    {
        public List<AdminUserRowVM> Users { get; set; } = new();
        public string Search { get; set; } = "";
        public string RoleFilter { get; set; } = "All";
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 15;
        public int TotalCount { get; set; }
        public int TotalPages => PageSize > 0 ? (int)Math.Ceiling(TotalCount / (double)PageSize) : 1;
    }

    public class AdminUserRowVM
    {
        public int UserId { get; set; }
        public string Name { get; set; } = "";
        public string Email { get; set; } = "";
        public string Role { get; set; } = "";
        public bool IsActive { get; set; }
        public DateTime CreatedAt { get; set; }
        public string UniqueKey { get; set; } = "";
    }
}
