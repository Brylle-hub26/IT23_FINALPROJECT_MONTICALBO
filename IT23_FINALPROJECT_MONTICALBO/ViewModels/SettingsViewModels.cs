using System;
using System.ComponentModel.DataAnnotations;

namespace IT23_FINALPROJECT_MONTICALBO.ViewModels
{
    public class WazuhSettingsViewModel
    {
        [Required]
        [Display(Name = "Wazuh API Server URL")]
        public string ServerUrl { get; set; } = "https://wazuh.local:55000";

        [Required]
        [Range(1, 65535)]
        [Display(Name = "API Port")]
        public int ApiPort { get; set; } = 55000;

        [Required]
        [Display(Name = "API Username")]
        public string Username { get; set; } = "wazuh-user";

        [DataType(DataType.Password)]
        [Display(Name = "API Password (Leave empty to keep current)")]
        public string? Password { get; set; }

        [Display(Name = "Verify SSL / TLS Certificate")]
        public bool VerifySsl { get; set; }

        [Display(Name = "Enable Demo Mode (Generates realistic sample alerts if Wazuh server is offline)")]
        public bool EnableDemoMode { get; set; } = true;

        public string? SyncStatus { get; set; }
        public DateTime? LastSyncUtc { get; set; }
        public string? LastErrorMessage { get; set; }
    }
}
