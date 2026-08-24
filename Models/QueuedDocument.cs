namespace RicohAiDocumentPortal.Models;

public class QueuedDocument
{
    public string Text { get; set; } = string.Empty;
    public string FileName { get; set; } = "Uploaded document";
    public string FileType { get; set; } = "UNKNOWN";
    public long FileSize { get; set; }
    public long LastModified { get; set; }
    public string UploadInstanceId { get; set; } = string.Empty;
    public bool FromHistory { get; set; }
}
