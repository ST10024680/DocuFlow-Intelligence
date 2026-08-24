using System.Text.Json.Serialization;

namespace RicohAiDocumentPortal.Models
{
    public class DocumentMetadata
    {

        [JsonPropertyName("file_name")]
        public string FileName { get; set; } = string.Empty;

        [JsonPropertyName("file_type")]
        public string FileType { get; set; } = string.Empty;

        [JsonPropertyName("file_size")]
        public long FileSize { get; set; }

        [JsonPropertyName("upload_instance_id")]
        public string UploadInstanceId { get; set; } = string.Empty;
    }
}
