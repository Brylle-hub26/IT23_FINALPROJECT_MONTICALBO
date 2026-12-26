using System.Collections.Generic;
using System.Threading.Tasks;
using IT23_FINALPROJECT_MONTICALBO.Models;

namespace IT23_FINALPROJECT_MONTICALBO.Services
{
    public class WazuhImportResult
    {
        public bool Success { get; set; }
        public int ImportedCount { get; set; }
        public int DuplicatesSkipped { get; set; }
        public string Message { get; set; } = string.Empty;
        public List<string> Details { get; set; } = new List<string>();
    }

    public interface IWazuhService
    {
        Task<WazuhConfiguration> GetConfigurationAsync();
        Task SaveConfigurationAsync(WazuhConfiguration config);
        Task<bool> TestConnectionAsync();
        Task<WazuhImportResult> ImportAlertsAsync(string? initiatedByUserId);
    }
}
