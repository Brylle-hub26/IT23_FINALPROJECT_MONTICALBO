using System;
using System.ComponentModel.DataAnnotations;

namespace IT23_FINALPROJECT_MONTICALBO.Models
{
    public class WazuhConfiguration
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [MaxLength(200)]
        public string ServerUrl { get; set; } = "https://wazuh.local:55000";

        public int ApiPort { get; set; } = 55000;

        [Required]
        [MaxLength(100)]
        public string Username { get; set; } = "wazuh-user";

        [MaxLength(255)]
        public string? EncryptedPassword { get; set; }

        public bool IsActive { get; set; } = true;

        public DateTime? LastSyncUtc { get; set; }

        [MaxLength(50)]
        public string? SyncStatus { get; set; } = "Not Run";

        public string? LastErrorMessage { get; set; }

        public bool VerifySsl { get; set; } = false;

        public bool EnableDemoMode { get; set; } = true;
    }
}
