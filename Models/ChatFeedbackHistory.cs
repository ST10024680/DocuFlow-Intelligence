using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;

namespace RicohAiDocumentPortal.Models
{
    [Table("chat_feedback_history")]
    public class ChatFeedbackHistory : BaseModel
    {
        [PrimaryKey("id", false)]
        public string Id { get; set; } = string.Empty;

        [Column("email")]
        public string Email { get; set; } = string.Empty;

        [Column("response")]
        public string? Response { get; set; }

        [Column("score_overall")]
        public decimal? ScoreOverall { get; set; }

        [Column("score_risk")]
        public decimal? ScoreRisk { get; set; }

        [Column("score_completeness")]
        public decimal? ScoreCompleteness { get; set; }

        [Column("red_flags")]
        public string? RedFlags { get; set; }

        [Column("corrections")]
        public string? Corrections { get; set; }

        [Column("grade")]
        public string? Grade { get; set; }

        [Column("confidence")]
        public decimal? Confidence { get; set; }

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
