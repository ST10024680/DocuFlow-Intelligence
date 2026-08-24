using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System.Text.Json;
using RicohAiDocumentPortal.Helpers;
using RicohAiDocumentPortal.Models;

namespace RicohAiDocumentPortal.Pages.Document;

public class FeedbackResultModel : PageModel
{
    public AnalyzeDocumentResponse? Result { get; set; }
    public string OriginalDocumentText { get; set; } = string.Empty;
    public bool HasDocumentBatch { get; set; }
    public int BatchIndex { get; set; }
    public int BatchTotal { get; set; }
    public string BatchFileName { get; set; } = string.Empty;
    public string BatchUploadInstanceId { get; set; } = string.Empty;
    public bool HasNextBatchDocument => HasDocumentBatch && BatchIndex < BatchTotal - 1;

    private const string DashboardDocumentKey = "DashboardDocument";
    private const string DashboardDocumentBatchKey = "DashboardDocumentBatch";
    private const string DashboardFeedbackBatchIndexKey = "DashboardFeedbackBatchIndex";
    private const string DashboardFeedbackBatchUploadIdKey = "DashboardFeedbackBatchUploadId";
    private const string DashboardFeedbackCompletedIndexKey = "DashboardFeedbackCompletedIndex";

    public IActionResult OnGet()
    {
        Response.Headers["Cache-Control"] = "no-store, no-cache, max-age=0, must-revalidate";
        Response.Headers["Pragma"] = "no-cache";
        Response.Headers["Expires"] = "0";

        var redirect = AuthHelper.RedirectIfNotAuthenticated(this);
        if (redirect is not null) return redirect;

        var json = TempData["FeedbackResult"] as string;
        if (!string.IsNullOrEmpty(json))
        {
            Result = System.Text.Json.JsonSerializer.Deserialize<AnalyzeDocumentResponse>(json,
                new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        }

        OriginalDocumentText = TempData["FeedbackSourceDocument"] as string ?? HttpContext.Session.GetString("FeedbackSourceDocument") ?? string.Empty;
        LoadBatchState();

        return Page();
    }

    public IActionResult OnPostNextBatchAsync(int? nextIndex, int? currentIndex, string? currentUploadInstanceId)
    {
        var redirect = AuthHelper.RedirectIfNotAuthenticated(this);
        if (redirect is not null) return redirect;

        var documents = GetQueuedDocuments();
        if (documents.Count == 0)
            return RedirectToPage("/Dashboard/Index");

        var resolvedCurrentIndex = ResolveBatchIndex(documents, currentIndex, currentUploadInstanceId);
        var targetIndex = nextIndex.HasValue
            ? Math.Clamp(nextIndex.Value, 0, documents.Count - 1)
            : Math.Min(resolvedCurrentIndex + 1, documents.Count - 1);

        // The Next button tells us the exact next document to load. Do not re-infer from
        // repeated/similar document text, because that was making document 3 appear as 2/3.
        if (targetIndex <= resolvedCurrentIndex && resolvedCurrentIndex < documents.Count - 1)
            targetIndex = resolvedCurrentIndex + 1;

        HttpContext.Session.SetString(DashboardFeedbackBatchIndexKey, targetIndex.ToString());
        HttpContext.Session.SetString(DashboardFeedbackBatchUploadIdKey, documents[targetIndex].UploadInstanceId ?? string.Empty);
        HttpContext.Session.SetString(DashboardDocumentKey, documents[targetIndex].Text);
        HttpContext.Session.SetString("FeedbackSourceDocument", documents[targetIndex].Text);
        TempData["PreloadedDocument"] = documents[targetIndex].Text;

        return RedirectToPage("/Document/Feedback", new
        {
            batchIndex = targetIndex,
            batchUploadInstanceId = documents[targetIndex].UploadInstanceId ?? string.Empty
        });
    }

    public IActionResult OnPostFinishBatch()
    {
        HttpContext.Session.Remove(DashboardDocumentBatchKey);
        HttpContext.Session.Remove(DashboardFeedbackBatchIndexKey);
        HttpContext.Session.Remove(DashboardFeedbackBatchUploadIdKey);
        HttpContext.Session.Remove(DashboardFeedbackCompletedIndexKey);
        return RedirectToPage("/Dashboard/Index");
    }

    private List<QueuedDocument> GetQueuedDocuments()
    {
        var json = HttpContext.Session.GetString(DashboardDocumentBatchKey);
        if (string.IsNullOrWhiteSpace(json)) return new List<QueuedDocument>();

        try
        {
            return JsonSerializer.Deserialize<List<QueuedDocument>>(json, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            })?.Where(d => d != null && !string.IsNullOrWhiteSpace(d.Text)).ToList() ?? new List<QueuedDocument>();
        }
        catch
        {
            return new List<QueuedDocument>();
        }
    }

    private int GetCurrentBatchIndex(int total)
    {
        if (total <= 0) return 0;
        var indexText = HttpContext.Session.GetString(DashboardFeedbackBatchIndexKey);
        if (int.TryParse(indexText, out var parsedIndex))
            return Math.Clamp(parsedIndex, 0, total - 1);

        var documents = GetQueuedDocuments();
        var activeUploadId = HttpContext.Session.GetString(DashboardFeedbackBatchUploadIdKey);
        if (!string.IsNullOrWhiteSpace(activeUploadId) && documents.Count > 0)
        {
            var uploadIndex = documents.FindIndex(d => string.Equals(d.UploadInstanceId, activeUploadId, StringComparison.OrdinalIgnoreCase));
            if (uploadIndex >= 0) return Math.Clamp(uploadIndex, 0, total - 1);
        }

        return 0;
    }

    private int ResolveBatchIndex(List<QueuedDocument> documents, int? currentIndex, string? uploadInstanceId)
    {
        if (documents.Count <= 0) return 0;

        var sessionIndex = GetCurrentBatchIndex(documents.Count);
        var candidates = new List<int> { sessionIndex };

        if (currentIndex.HasValue)
            candidates.Add(Math.Clamp(currentIndex.Value, 0, documents.Count - 1));

        if (!string.IsNullOrWhiteSpace(uploadInstanceId))
        {
            var uploadMatch = documents.FindIndex(d => string.Equals(d.UploadInstanceId, uploadInstanceId, StringComparison.OrdinalIgnoreCase));
            if (uploadMatch >= 0) candidates.Add(uploadMatch);
        }

        return candidates
            .Where(i => i >= sessionIndex && i >= 0 && i < documents.Count)
            .DefaultIfEmpty(sessionIndex)
            .Max();
    }

    private void LoadBatchState()
    {
        var documents = GetQueuedDocuments();
        if (documents.Count <= 1) return;

        // The result page represents the document that was just analyzed.
        // Use the completed index written during the Feedback POST first, then TempData, then session.
        // Do not infer from document text here because repeated PDF text/file names caused 3/3 to render as 2/3.
        var index = -1;

        var completedIndexText = HttpContext.Session.GetString(DashboardFeedbackCompletedIndexKey);
        if (int.TryParse(completedIndexText, out var completedIndex))
            index = completedIndex;

        var explicitIndexText = TempData["FeedbackBatchIndex"] as string;
        if (int.TryParse(explicitIndexText, out var explicitIndex))
            index = explicitIndex;

        if (index < 0)
            index = GetCurrentBatchIndex(documents.Count);

        index = Math.Clamp(index, 0, documents.Count - 1);

        HasDocumentBatch = true;
        BatchIndex = index;
        BatchTotal = documents.Count;
        BatchFileName = documents[index].FileName;
        BatchUploadInstanceId = documents[index].UploadInstanceId ?? string.Empty;
    }

    private static string NormalizeBatchText(string? value)
    {
        return string.IsNullOrWhiteSpace(value)
            ? string.Empty
            : value.Replace("\r\n", "\n").Replace("\r", "\n").Trim();
    }
}
