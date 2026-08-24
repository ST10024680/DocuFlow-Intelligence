using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using RicohAiDocumentPortal.Helpers;
using RicohAiDocumentPortal.Models;
using RicohAiDocumentPortal.Services;
using System.Text.Json;

namespace RicohAiDocumentPortal.Pages.Dashboard;

public class IndexModel : PageModel
{
    private readonly IUserService _userService;
    private const string DashboardDocumentKey = "DashboardDocument";
    private const string DashboardDocumentBatchKey = "DashboardDocumentBatch";
    private const string DashboardFeedbackBatchIndexKey = "DashboardFeedbackBatchIndex";
    private const string DashboardFeedbackBatchUploadIdKey = "DashboardFeedbackBatchUploadId";
    private const string DashboardChatBatchIndexKey = "DashboardChatBatchIndex";
    private const string DashboardChatBatchUploadIdKey = "DashboardChatBatchUploadId";
    private const string DashboardRecentSnapshotKey = "DashboardRecentSnapshot";

    // Store only a plain DTO in session. Supabase BaseModel instances contain
    // internal dictionaries keyed by Supabase attributes, and System.Text.Json
    // cannot serialize those dictionaries during multi-document uploads.
    private sealed class RecentDocumentSnapshot
    {
        public string Id { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string ExtractedText { get; set; } = string.Empty;
        public string? Metadata { get; set; }
        public bool IsHiddenFromUser { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public IndexModel(IUserService userService)
    {
        _userService = userService;
    }

    [BindProperty]
    public string? SummaryText { get; set; }

    [BindProperty]
    public string? FileName { get; set; }

    [BindProperty]
    public string? FileType { get; set; }

    [BindProperty]
    public long FileSize { get; set; }

    [BindProperty]
    public bool FromHistory { get; set; }

    [BindProperty]
    public string? UploadInstanceId { get; set; }

    [BindProperty]
    public string? BatchDocumentsJson { get; set; }

    public List<DocumentHistory> RecentDocuments { get; set; } = new();

    public async Task<IActionResult> OnGetAsync()
    {
        if (AuthHelper.RedirectIfNotAuthenticated(this) is { } redirect)
            return redirect;

        var email = HttpContext.Session.GetString("UserEmail");
        if (!string.IsNullOrWhiteSpace(email))
            RecentDocuments = MergeSessionRecentDocuments(await _userService.GetRecentDocumentsAsync(email));
        else
            RecentDocuments = MergeSessionRecentDocuments(new List<DocumentHistory>());

        return Page();
    }

    public async Task<IActionResult> OnPostStoreDocumentAsync()
    {
        if (string.IsNullOrWhiteSpace(SummaryText))
            return new JsonResult(new { success = false, message = "No document text provided." });

        HttpContext.Session.Remove(DashboardDocumentBatchKey);
        HttpContext.Session.Remove(DashboardFeedbackBatchIndexKey);
        HttpContext.Session.Remove(DashboardFeedbackBatchUploadIdKey);
        HttpContext.Session.Remove(DashboardChatBatchIndexKey);
        HttpContext.Session.Remove(DashboardChatBatchUploadIdKey);
        HttpContext.Session.SetString(DashboardDocumentKey, SummaryText);

        var email = HttpContext.Session.GetString("UserEmail");

        if (string.IsNullOrWhiteSpace(email))
            return new JsonResult(new { success = false, message = "User session expired." });

        if (string.IsNullOrWhiteSpace(FileName))
            return new JsonResult(new { success = false, message = "File name is missing." });

        var metadata = new DocumentMetadata
        {
            FileName = FileName,
            FileType = FileType ?? "Unknown",
            FileSize = FileSize,
            UploadInstanceId = string.IsNullOrWhiteSpace(UploadInstanceId) ? Guid.NewGuid().ToString("N") : UploadInstanceId
        };

        if (!FromHistory)
            await _userService.SaveDocumentAsync(email, SummaryText, metadata);

        RememberRecentDocuments(new[]
        {
            new QueuedDocument
            {
                Text = SummaryText,
                FileName = metadata.FileName,
                FileType = metadata.FileType,
                FileSize = metadata.FileSize,
                UploadInstanceId = metadata.UploadInstanceId,
                FromHistory = FromHistory
            }
        });

        return new JsonResult(new { success = true });
    }

    public async Task<IActionResult> OnPostStoreDocumentBatchAsync()
    {
        if (string.IsNullOrWhiteSpace(BatchDocumentsJson))
            return new JsonResult(new { success = false, message = "No batch document data was provided." });

        List<QueuedDocument>? documents;
        try
        {
            documents = JsonSerializer.Deserialize<List<QueuedDocument>>(BatchDocumentsJson, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });
        }
        catch
        {
            return new JsonResult(new { success = false, message = "The uploaded document batch could not be read." });
        }

        documents = documents?
            .Where(d => d != null && !string.IsNullOrWhiteSpace(d.Text))
            .Select((d, index) => new QueuedDocument
            {
                Text = d.Text,
                FileName = string.IsNullOrWhiteSpace(d.FileName) ? $"Uploaded document {index + 1}" : d.FileName,
                FileType = string.IsNullOrWhiteSpace(d.FileType) ? "UNKNOWN" : d.FileType,
                FileSize = d.FileSize,
                LastModified = d.LastModified,
                UploadInstanceId = string.IsNullOrWhiteSpace(d.UploadInstanceId) ? Guid.NewGuid().ToString("N") : d.UploadInstanceId,
                FromHistory = d.FromHistory
            })
            .Take(10)
            .ToList();

        if (documents == null || documents.Count == 0)
            return new JsonResult(new { success = false, message = "No readable document text was available for the batch." });

        var email = HttpContext.Session.GetString("UserEmail");
        if (string.IsNullOrWhiteSpace(email))
            return new JsonResult(new { success = false, message = "User session expired." });

        HttpContext.Session.SetString(DashboardDocumentBatchKey, JsonSerializer.Serialize(documents));
        HttpContext.Session.SetString(DashboardFeedbackBatchIndexKey, "0");
        HttpContext.Session.SetString(DashboardFeedbackBatchUploadIdKey, documents[0].UploadInstanceId ?? string.Empty);
        HttpContext.Session.SetString(DashboardChatBatchIndexKey, "0");
        HttpContext.Session.SetString(DashboardChatBatchUploadIdKey, documents[0].UploadInstanceId ?? string.Empty);
        HttpContext.Session.SetString(DashboardDocumentKey, documents[0].Text);

        foreach (var doc in documents.Where(d => !d.FromHistory))
        {
            var metadata = new DocumentMetadata
            {
                FileName = doc.FileName,
                FileType = doc.FileType,
                FileSize = doc.FileSize,
                UploadInstanceId = doc.UploadInstanceId
            };

            await _userService.SaveDocumentAsync(email, doc.Text, metadata);
        }

        RememberRecentDocuments(documents);

        return new JsonResult(new { success = true, count = documents.Count });
    }

    private void RememberRecentDocuments(IEnumerable<QueuedDocument> documents)
    {
        var snapshot = LoadRecentSnapshotDocuments();
        var now = DateTime.Now;
        var newItems = documents
            .Where(d => d != null && !string.IsNullOrWhiteSpace(d.Text))
            .Select((d, index) => new DocumentHistory
            {
                Id = string.Empty,
                ExtractedText = d.Text,
                Metadata = JsonSerializer.Serialize(new DocumentMetadata
                {
                    FileName = string.IsNullOrWhiteSpace(d.FileName) ? $"Uploaded document {index + 1}" : d.FileName,
                    FileType = string.IsNullOrWhiteSpace(d.FileType) ? "UNKNOWN" : d.FileType,
                    FileSize = d.FileSize,
                    UploadInstanceId = string.IsNullOrWhiteSpace(d.UploadInstanceId) ? Guid.NewGuid().ToString("N") : d.UploadInstanceId
                }),
                IsHiddenFromUser = false,
                CreatedAt = now.AddMilliseconds(-index)
            })
            .ToList();

        var merged = MergeRecentDocumentLists(newItems, snapshot).Take(20).ToList();
        var safeSnapshot = merged.Select(ToRecentDocumentSnapshot).ToList();
        HttpContext.Session.SetString(DashboardRecentSnapshotKey, JsonSerializer.Serialize(safeSnapshot));
    }

    private List<DocumentHistory> MergeSessionRecentDocuments(List<DocumentHistory> databaseItems)
    {
        var sessionItems = LoadRecentSnapshotDocuments();
        return MergeRecentDocumentLists(sessionItems, databaseItems).Take(20).ToList();
    }

    private List<DocumentHistory> LoadRecentSnapshotDocuments()
    {
        var json = HttpContext.Session.GetString(DashboardRecentSnapshotKey);
        if (string.IsNullOrWhiteSpace(json)) return new List<DocumentHistory>();

        try
        {
            var snapshots = JsonSerializer.Deserialize<List<RecentDocumentSnapshot>>(json, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            }) ?? new List<RecentDocumentSnapshot>();

            return snapshots.Select(FromRecentDocumentSnapshot).ToList();
        }
        catch
        {
            return new List<DocumentHistory>();
        }
    }

    private static RecentDocumentSnapshot ToRecentDocumentSnapshot(DocumentHistory item) => new()
    {
        Id = item.Id ?? string.Empty,
        Email = item.Email ?? string.Empty,
        ExtractedText = item.ExtractedText ?? string.Empty,
        Metadata = item.Metadata,
        IsHiddenFromUser = item.IsHiddenFromUser,
        CreatedAt = item.CreatedAt == default ? DateTime.Now : item.CreatedAt
    };

    private static DocumentHistory FromRecentDocumentSnapshot(RecentDocumentSnapshot item) => new()
    {
        Id = item.Id ?? string.Empty,
        Email = item.Email ?? string.Empty,
        ExtractedText = item.ExtractedText ?? string.Empty,
        Metadata = item.Metadata,
        IsHiddenFromUser = item.IsHiddenFromUser,
        CreatedAt = item.CreatedAt == default ? DateTime.Now : item.CreatedAt
    };

    private static List<DocumentHistory> MergeRecentDocumentLists(IEnumerable<DocumentHistory> primary, IEnumerable<DocumentHistory> secondary)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var merged = new List<DocumentHistory>();

        foreach (var item in primary.Concat(secondary).Where(d => d != null && !d.IsHiddenFromUser).OrderByDescending(d => d.CreatedAt))
        {
            var key = GetRecentDocumentKey(item);
            if (string.IsNullOrWhiteSpace(key))
                key = $"{item.CreatedAt:O}:{item.Metadata}:{item.ExtractedText?.Length ?? 0}";

            if (seen.Add(key))
                merged.Add(item);
        }

        return merged;
    }

    private static string GetRecentDocumentKey(DocumentHistory item)
    {
        if (!string.IsNullOrWhiteSpace(item.Metadata))
        {
            try
            {
                var metadata = JsonSerializer.Deserialize<DocumentMetadata>(item.Metadata, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });

                if (!string.IsNullOrWhiteSpace(metadata?.UploadInstanceId))
                    return "upload:" + metadata.UploadInstanceId;

                if (!string.IsNullOrWhiteSpace(metadata?.FileName))
                    return $"file:{metadata.FileName}:{metadata.FileSize}";
            }
            catch
            {
                return item.Metadata ?? string.Empty;
            }
        }

        if (!string.IsNullOrWhiteSpace(item.Id)) return "id:" + item.Id;
        return item.Metadata ?? string.Empty;
    }

    public async Task<IActionResult> OnPostHideDocumentAsync(string id)
    {
        var email = HttpContext.Session.GetString("UserEmail");
        if (string.IsNullOrWhiteSpace(email))
            return new JsonResult(new { success = false, message = "User session expired." }) { StatusCode = 401 };

        var success = await _userService.HideDocumentHistoryAsync(id, email);
        return new JsonResult(new
        {
            success,
            message = success ? "History item removed from your view." : "Could not remove this history item."
        });
    }

    public IActionResult OnPostSendToChat()
    {
        var stored = HttpContext.Session.GetString(DashboardDocumentKey);
        if (!string.IsNullOrWhiteSpace(stored))
            TempData["PreloadedDocument"] = stored;

        return RedirectToPage("/Document/Chat");
    }

    public IActionResult OnPostSendToFeedback()
    {
        var stored = HttpContext.Session.GetString(DashboardDocumentKey);
        if (!string.IsNullOrWhiteSpace(stored))
            TempData["PreloadedDocument"] = stored;

        return RedirectToPage("/Document/Feedback");
    }
}