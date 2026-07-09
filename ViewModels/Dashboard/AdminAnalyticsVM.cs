namespace AspiraHub.ViewModels.Dashboard
{
    // Business/customer-analytics block shown on the Admin Dashboard.
    // Every value here is computed live from real data in DashboardRepository,
    // except MarketingSpend & AvgRevenuePerCustomer which the admin supplies
    // (there's no billing/ad-spend table in the schema).
    public class AdminAnalyticsVM
    {
        // ── KPI values ─────────────────────────────
        public double ConversionRate { get; set; }          // %
        public double StudentConversionRate { get; set; }   // %
        public double CompanyConversionRate { get; set; }   // %

        public double RetentionRate { get; set; }           // %
        public double ChurnRate { get; set; }                // %

        public double CPA { get; set; }                      // currency
        public double CLV { get; set; }                      // currency
        public double AvgCustomerLifespanMonths { get; set; }

        // ── Supporting raw numbers (shown under each formula) ──
        public int TotalStudents { get; set; }
        public int TotalCompanies { get; set; }
        public int ConvertedStudents { get; set; }   // applied to >=1 job
        public int ConvertedCompanies { get; set; }  // posted >=1 job

        public int UsersAtPeriodStart { get; set; }
        public int NewCustomersLast30Days { get; set; }
        public int RetainedUsers { get; set; }
        public int ChurnedUsersLast30Days { get; set; }

        // ── Editable assumptions ──
        public double MarketingSpend { get; set; }
        public double AvgRevenuePerCustomer { get; set; }

        // ── Chart data (last 6 months) ──
        public List<string> MonthLabels { get; set; } = new();
        public List<int> NewStudentsPerMonth { get; set; } = new();
        public List<int> NewCompaniesPerMonth { get; set; } = new();
        public List<int> ApplicationsPerMonth { get; set; } = new();
    }
}
