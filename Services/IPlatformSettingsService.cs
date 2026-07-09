namespace AspiraHub.Services
{
    // Holds admin-editable business assumptions that feed the
    // CPA / CLV formulas (there is no real billing/marketing-spend
    // table in the schema, so the admin supplies these two numbers
    // and everything else is computed live from real platform data).
    public class PlatformSettings
    {
        public double MarketingSpend { get; set; } = 50000;      // total acquisition spend (PKR) for the period
        public double AvgRevenuePerCustomer { get; set; } = 2500; // avg revenue per paying customer (PKR)
    }

    public interface IPlatformSettingsService
    {
        Task<PlatformSettings> GetSettingsAsync();
        Task SaveSettingsAsync(PlatformSettings settings);
    }
}
