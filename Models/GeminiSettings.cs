namespace RicohAiDocumentPortal.Models
{
    public class GeminiSettings
    {
        public string ModelName { get; set; } = "gemini-3.5-flash";
        public string? ApiKey { get; set; }
        public string FallbackModelName { get; set; } = "gemini-3.0-flash-lite";
        public string SecondFallbackModelName { get; set; } = "gemini-2.5-flash";
    }
}