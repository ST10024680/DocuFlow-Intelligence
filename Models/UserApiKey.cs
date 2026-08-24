using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;

namespace RicohAiDocumentPortal.Models
{
    [Table("user_api_keys")]
    public class UserApiKey : BaseModel
    {
        [PrimaryKey("id", false)]
        public string? Id { get; set; }

        [Column("email")]
        public string Email { get; set; } = string.Empty;

        [Column("model")]
        public string Model { get; set; } = string.Empty;

        [Column("api_key")]
        public string ApiKey { get; set; } = string.Empty;

        [Column("is_active")]
        public bool IsActive { get; set; } = true;

        [Column("created_at")]
        public DateTime CreatedAt { get; set; }

        [Column("updated_at")]
        public DateTime UpdatedAt { get; set; }
    }

    public sealed class AiModelPreference
    {
        public string Model { get; set; } = "gemini";
        public string? ApiKey { get; set; }
        public bool IsActive { get; set; }

        public bool UsesGroq => Model.StartsWith("openai/gpt-oss", StringComparison.OrdinalIgnoreCase)
            || Model.Contains("groq", StringComparison.OrdinalIgnoreCase);

        public string DisplayName => Model switch
        {
            "gemini" => "Gemini 3.5 / 3.0 / 2.5",
            "openai/gpt-oss-120b" => "Groq GPT-OSS 120B",
            _ => Model
        };
    }
}
