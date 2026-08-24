using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using RicohAiDocumentPortal.Models;
using RicohAiDocumentPortal.Services;
using System.Text;
using System.Text.RegularExpressions;

namespace RicohAiDocumentPortal.Pages.DocuWare;

public class UploadModel : PageModel
{
    private readonly DocuWareUploadService _docuWareUploadService;
    private readonly IWebHostEnvironment _environment;
    private readonly ILogger<UploadModel> _logger;

    public UploadModel(DocuWareUploadService docuWareUploadService, IWebHostEnvironment environment, ILogger<UploadModel> logger)
    {
        _docuWareUploadService = docuWareUploadService;
        _environment = environment;
        _logger = logger;
    }

    [BindProperty]
    public DocuWareUploadViewModel Input { get; set; } = new();

    [BindProperty]
    public IFormFile? UploadedFile { get; set; }

    public string? StatusMessage { get; set; }
    public string? ErrorMessage { get; set; }

    public IActionResult OnGet()
    {
        if (!IsAuthenticated())
            return RedirectToPage("/Account/Login");

        return Page();
    }

    public async Task<IActionResult> OnPostLoadCabinetsAsync()
    {
        if (!IsAuthenticated())
            return RedirectToPage("/Account/Login");

        try
        {
            LoadCabinetOptions();
            Input.IsConnected = true;
            StatusMessage = Input.FileCabinetOptions.Any()
                ? $"Connection successful. Loaded {Input.FileCabinetOptions.Count} file cabinet(s). You can now continue to Steps 2 and 3."
                : "Connection successful. No cabinet list was returned, so please enter the File Cabinet ID manually and continue to Steps 2 and 3.";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "DocuWare cabinet loading failed.");
            Input.IsConnected = false;
            ErrorMessage = "Could not load file cabinets. " + ex.Message;
        }

        await Task.CompletedTask;
        return Page();
    }

    public async Task<IActionResult> OnPostPrepareUploadAsync()
    {
        if (!IsAuthenticated())
            return RedirectToPage("/Account/Login");

        try
        {
            LoadCabinetOptions();
            Input.IsConnected = true;

            if (string.IsNullOrWhiteSpace(Input.SelectedFileCabinetId))
            {
                ErrorMessage = "Please select a file cabinet first.";
                return Page();
            }

            string? filePath = null;
            if (UploadedFile != null && UploadedFile.Length > 0)
            {
                var saved = await SaveTempFileAsync(UploadedFile);
                Input.TempFileToken = saved.Token;
                Input.OriginalFileName = saved.FileName;
                Input.ContentType = UploadedFile.ContentType;
                Input.FileSize = UploadedFile.Length;
                filePath = saved.Path;
            }
            else if (!string.IsNullOrWhiteSpace(Input.TempFileToken))
            {
                filePath = ResolveTempFilePath(Input.TempFileToken);
            }

            if (string.IsNullOrWhiteSpace(filePath) || !System.IO.File.Exists(filePath))
            {
                ErrorMessage = "Please choose a document to upload before preparing indexing fields.";
                return Page();
            }

            var fields = _docuWareUploadService.GetIndexFieldNames(Input.Url, Input.Username, Input.Password, Input.SelectedFileCabinetId);
            var extractedPreview = await ExtractLightweightTextAsync(filePath, Input.OriginalFileName ?? Path.GetFileName(filePath));
            Input.IndexFields = _docuWareUploadService.BuildIndexFieldsWithGuesses(fields, Input.OriginalFileName ?? Path.GetFileName(filePath), extractedPreview);

            StatusMessage = "Indexing fields loaded. Review or edit the values before uploading to DocuWare.";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "DocuWare indexing field preparation failed.");
            ErrorMessage = "Could not prepare indexing fields. " + ex.Message;
        }

        return Page();
    }

    public async Task<IActionResult> OnPostUploadDocumentAsync()
    {
        if (!IsAuthenticated())
            return RedirectToPage("/Account/Login");

        try
        {
            LoadCabinetOptions();
            Input.IsConnected = true;

            if (string.IsNullOrWhiteSpace(Input.SelectedFileCabinetId))
            {
                ErrorMessage = "Please select a file cabinet before uploading.";
                return Page();
            }

            string? filePath = null;
            if (UploadedFile != null && UploadedFile.Length > 0)
            {
                var saved = await SaveTempFileAsync(UploadedFile);
                Input.TempFileToken = saved.Token;
                Input.OriginalFileName = saved.FileName;
                Input.ContentType = UploadedFile.ContentType;
                Input.FileSize = UploadedFile.Length;
                filePath = saved.Path;
            }
            else if (!string.IsNullOrWhiteSpace(Input.TempFileToken))
            {
                filePath = ResolveTempFilePath(Input.TempFileToken);
            }

            if (string.IsNullOrWhiteSpace(filePath) || !System.IO.File.Exists(filePath))
            {
                ErrorMessage = "The upload file was not found. Please choose the file again.";
                return Page();
            }

            var documentId = await _docuWareUploadService.UploadDocumentAsync(
                Input.Url,
                Input.Username,
                Input.Password,
                Input.SelectedFileCabinetId,
                filePath,
                Input.IndexFields);

            StatusMessage = documentId.HasValue
                ? $"Document uploaded to DocuWare successfully. New document ID: {documentId.Value}."
                : "Document uploaded to DocuWare successfully.";

            TryDeleteTempFile(filePath);
            Input.TempFileToken = null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "DocuWare document upload failed.");
            ErrorMessage = "Document upload failed: " + ex.Message;
        }

        return Page();
    }

    private void LoadCabinetOptions()
    {
        var cabinets = _docuWareUploadService.GetAccessibleFileCabinets(Input.Url, Input.Username, Input.Password);
        Input.FileCabinetOptions = cabinets.Select(c => new SelectListItem
        {
            Value = c.Id,
            Text = c.Name,
            Selected = c.Id == Input.SelectedFileCabinetId
        }).ToList();
    }

    private bool HasCabinetId()
    {
        return !string.IsNullOrWhiteSpace(Input.SelectedFileCabinetId);
    }

    private async Task<(string Token, string Path, string FileName)> SaveTempFileAsync(IFormFile file)
    {
        var uploadRoot = Path.Combine(_environment.ContentRootPath, "App_Data", "DocuWareUploadTemp");
        Directory.CreateDirectory(uploadRoot);

        var safeName = MakeSafeFileName(file.FileName);
        var token = $"{Guid.NewGuid():N}_{safeName}";
        var path = Path.Combine(uploadRoot, token);

        await using var stream = new FileStream(path, FileMode.Create);
        await file.CopyToAsync(stream);

        return (token, path, safeName);
    }

    private string ResolveTempFilePath(string token)
    {
        var safeToken = Path.GetFileName(token);
        return Path.Combine(_environment.ContentRootPath, "App_Data", "DocuWareUploadTemp", safeToken);
    }

    private static void TryDeleteTempFile(string path)
    {
        try
        {
            if (System.IO.File.Exists(path))
                System.IO.File.Delete(path);
        }
        catch { }
    }

    private static async Task<string> ExtractLightweightTextAsync(string filePath, string fileName)
    {
        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        if (extension is ".txt" or ".csv" or ".json" or ".xml" or ".html" or ".md")
        {
            var text = await System.IO.File.ReadAllTextAsync(filePath);
            return text.Length > 8000 ? text[..8000] : text;
        }

        // This is intentionally lightweight. The user can still manually edit every indexing field.
        var readableName = Path.GetFileNameWithoutExtension(fileName).Replace('_', ' ').Replace('-', ' ');
        return readableName;
    }

    private static string MakeSafeFileName(string fileName)
    {
        var name = Path.GetFileName(fileName);
        foreach (var ch in Path.GetInvalidFileNameChars())
            name = name.Replace(ch, '_');
        return string.IsNullOrWhiteSpace(name) ? "upload.dat" : Regex.Replace(name, "\\s+", "_");
    }

    private bool IsAuthenticated() => HttpContext.Session.GetString("IsAuthenticated") == "true";
}
