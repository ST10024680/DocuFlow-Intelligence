using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;

namespace RicohAiDocumentPortal.Models
{
    [Table("users")]
    public class User : BaseModel
    {
        [PrimaryKey("email", false)]
        public string Email { get; set; } = string.Empty;

        [Column("name")]
        public string? Name { get; set; }

        [Column("surname")]
        public string? Surname { get; set; }

        [Column("token")]
        public string? Token { get; set; }

        [Column("theme")]
        public string Theme { get; set; } = "light";

        [Column("payment_package")]
        public string? PaymentPackage { get; set; }

        [Column("created_at")]
        public DateTime CreatedAt { get; set; }
    }
}
