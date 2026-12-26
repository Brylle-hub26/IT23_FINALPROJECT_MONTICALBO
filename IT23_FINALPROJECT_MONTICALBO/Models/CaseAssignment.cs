using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace IT23_FINALPROJECT_MONTICALBO.Models
{
    public class CaseAssignment
    {
        [Key]
        public int AssignmentId { get; set; }

        [Required]
        public int CaseId { get; set; }

        [ForeignKey("CaseId")]
        public virtual Case? Case { get; set; }

        [Required]
        public string AssignedToUserId { get; set; } = string.Empty;

        [ForeignKey("AssignedToUserId")]
        public virtual ApplicationUser? AssignedToUser { get; set; }

        [Required]
        public string AssignedByUserId { get; set; } = string.Empty;

        [ForeignKey("AssignedByUserId")]
        public virtual ApplicationUser? AssignedByUser { get; set; }

        public DateTime AssignedAtUtc { get; set; } = DateTime.UtcNow;

        public DateTime? UnassignedAtUtc { get; set; }

        [MaxLength(250)]
        public string? Notes { get; set; }

        public bool IsCurrent { get; set; } = true;
    }
}
