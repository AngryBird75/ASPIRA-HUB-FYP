using System.Text.Json;

namespace AspiraHub.Services
{
    // Simple, dependency-free persistence for the two admin-editable
    // assumptions (marketing spend + avg revenue/customer) used by the
    // Admin Analytics panel. Stored as a small JSON file under App_Data
    // so no database migration is required to get the feature working.
    public class PlatformSettingsService : IPlatformSettingsService
    {
        private readonly string _filePath;
        private static readonly SemaphoreSlim _lock = new(1, 1);

        public PlatformSettingsService(IWebHostEnvironment env)
        {
            var dataDir = Path.Combine(env.ContentRootPath, "App_Data");
            Directory.CreateDirectory(dataDir);
            _filePath = Path.Combine(dataDir, "platform_settings.json");
        }

        public async Task<PlatformSettings> GetSettingsAsync()
        {
            await _lock.WaitAsync();
            try
            {
                if (!File.Exists(_filePath))
                    return new PlatformSettings();

                var json = await File.ReadAllTextAsync(_filePath);
                if (string.IsNullOrWhiteSpace(json))
                    return new PlatformSettings();

                return JsonSerializer.Deserialize<PlatformSettings>(json) ?? new PlatformSettings();
            }
            catch
            {
                return new PlatformSettings();
            }
            finally
            {
                _lock.Release();
            }
        }

        public async Task SaveSettingsAsync(PlatformSettings settings)
        {
            await _lock.WaitAsync();
            try
            {
                var json = JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true });
                await File.WriteAllTextAsync(_filePath, json);
            }
            finally
            {
                _lock.Release();
            }
        }
    }
}
