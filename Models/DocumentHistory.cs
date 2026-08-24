using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;

namespace RicohAiDocumentPortal.Models
{
    [Table("document_history")]
    public class DocumentHistory : BaseModel
    {
        [PrimaryKey("id", false)]
        public string Id { get; set; } = string.Empty;

        [Column("email")]
        public string Email { get; set; } = string.Empty;

        [Column("extracted_text")]
        public string ExtractedText { get; set; } = string.Empty;

        [Column("metadata")]
        public string? Metadata { get; set; }

        [Column("hidden_by_user")]
        public bool IsHiddenFromUser { get; set; } = false;

        [Column("hidden_at")]
        public DateTime? HiddenAt { get; set; }


        [Column("admin_reviewed")]
        public bool AdminReviewed { get; set; } = false;

        [Column("admin_reviewed_at")]
        public DateTime? AdminReviewedAt { get; set; }

        [Column("created_at")]
        public DateTime CreatedAt { get; set; }
    }
}
