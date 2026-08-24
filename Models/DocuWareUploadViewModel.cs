using Microsoft.AspNetCore.Mvc.Rendering;
using System.ComponentModel.DataAnnotations;

namespace RicohAiDocumentPortal.Models;

public class DocuWareUploadViewModel
{
    [Required]
    public string Url { get; set; } = string.Empty;

    [Required]
    public string Username { get; set; } = string.Empty;

    [Required]
    public string Password { get; set; } = string.Empty;

    public string? SelectedFileCabinetId { get; set; }
    public List<SelectListItem> FileCabinetOptions { get; set; } = new();

    public List<DocuWareIndexFieldValue> IndexFields { get; set; } = new();

    public string? TempFileToken { get; set; }
    public string? OriginalFileName { get; set; }
    public string? ContentType { get; set; }
    public long FileSize { get; set; }

    public bool IsConnected { get; set; }

    public bool CabinetsLoaded => FileCabinetOptions.Any();
    public bool FieldsLoaded => IndexFields.Any();
}

public class DocuWareIndexFieldValue
{
    public string FieldName { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
}
