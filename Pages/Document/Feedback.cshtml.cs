using Microsoft.Extensions.Options;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System.Text.Json;
using RicohAiDocumentPortal.Helpers;
using RicohAiDocumentPortal.Models;
using RicohAiDocumentPortal.Services;

namespace RicohAiDocumentPortal.Pages.Document;

public class FeedbackModel : PageModel
{
    private readonly IDocumentAnalysisService _analysisService;
    private readonly IUserService _userService;
    private readonly GeminiSettings _settings;
    private const string DashboardDocumentBatchKey = "DashboardDocumentBatch";
    private const string DashboardFeedbackBatchIndexKey = "DashboardFeedbackBatchIndex";
    private const string DashboardFeedbackBatchUploadIdKey = "DashboardFeedbackBatchUploadId";
    private const string DashboardFeedbackCompletedIndexKey = "DashboardFeedbackCompletedIndex";

    public FeedbackModel(IDocumentAnalysisService analysisService, IUserService userService, IOptions<GeminiSettings> settings)
    {
        _analysisService = analysisService;
        _userService = userService;
        _settings = settings.Value;
    }

    [BindProperty]
    public InputModel Input { get; set; } = new InputModel();

    [BindProperty]
    public int? CurrentBatchIndex { get; set; }

    [BindProperty]
    public string? CurrentBatchUploadInstanceId { get; set; }

    public class InputModel
    {
        public string FileName { get; set; } = string.Empty;
        public string DocumentText { get; set; } = string.Empty;
    }

    public AnalyzeDocumentResponse? Result { get; set; }
    public List<ChatFeedbackHistory> RecentFeedbackHistory { get; set; } = new();
    public string ActiveAiModel { get; set; } = "gemini";
    public string ActiveAiModelLabel { get; set; } = "Gemini 3.5 / 3.0 / 2.5";
    public bool HasDocumentBatch { get; set; }
    public int BatchIndex { get; set; }
    public int BatchTotal { get; set; }
    public string BatchFileName { get; set; } = string.Empty;

    public List<string> LoadingModels
    {
        get
        {
            var model = UserService.NormalizeAiModel(ActiveAiModel);
            if (model == "openai/gpt-oss-120b")
                return new List<string> { "Groq GPT-OSS 120B" };

            return new List<string>
            {
                string.IsNullOrWhiteSpace(_settings.ModelName) ? "Gemini 3.5 primary" : $"Gemini 3.5 primary ({_settings.ModelName})",
                string.IsNullOrWhiteSpace(_settings.FallbackModelName) ? string.Empty : $"Gemini 3.0 fallback ({_settings.FallbackModelName})",
                string.IsNullOrWhiteSpace(_settings.SecondFallbackModelName) ? string.Empty : $"Gemini 2.5 fallback ({_settings.SecondFallbackModelName})"
            }.Where(x => !string.IsNullOrWhiteSpace(x)).ToList();
        }
    }

    public async Task<IActionResult> OnGetAsync(int? batchIndex = null, string? batchUploadInstanceId = null)
    {
        Response.Headers["Cache-Control"] = "no-store, no-cache, max-age=0, must-revalidate";
        Response.Headers["Pragma"] = "no-cache";
        Response.Headers["Expires"] = "0";

        var redirect = AuthHelper.RedirectIfNotAuthenticated(this);
        if (redirect is not null) return redirect;

        if (!TryLoadBatchDocumentIntoInput(batchIndex, batchUploadInstanceId))
        {
            if (TempData["PreloadedDocument"] is string preloaded && !string.IsNullOrWhiteSpace(preloaded))
                Input.DocumentText = preloaded;
            else
                Input.DocumentText = HttpContext.Session.GetString("DashboardDocument") ?? string.Empty;
        }

        await LoadFeedbackPageDataAsync();

        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var redirect = AuthHelper.RedirectIfNotAuthenticated(this);
        if (redirect is not null) return redirect;

        if (string.IsNullOrWhiteSpace(Input.DocumentText))
        {
            TempData["ErrorMessage"] = "Document text is required.";
            RefreshBatchState();
            await LoadFeedbackPageDataAsync();
            return Page();
        }

        var documents = GetQueuedDocuments();
        if (documents.Count > 1)
        {
            var currentIndex = ResolvePostedBatchIndex(documents, Input.DocumentText);
            HttpContext.Session.SetString(DashboardFeedbackBatchIndexKey, currentIndex.ToString());
            HttpContext.Session.SetString(DashboardFeedbackBatchUploadIdKey, documents[currentIndex].UploadInstanceId ?? string.Empty);
            HttpContext.Session.SetString(DashboardFeedbackCompletedIndexKey, currentIndex.ToString());
            TempData["FeedbackBatchIndex"] = currentIndex.ToString();
            TempData["FeedbackBatchUploadInstanceId"] = documents[currentIndex].UploadInstanceId ?? string.Empty;
        }

        Result = await _analysisService.AnalyzeAsync(Input.FileName, Input.DocumentText);
        HttpContext.Session.SetString("FeedbackSourceDocument", Input.DocumentText);
        TempData["FeedbackSourceDocument"] = Input.DocumentText;

        // Save feedback result to chat_feedback_history
        var email = HttpContext.Session.GetString("UserEmail");
        if (!string.IsNullOrWhiteSpace(email) && Result != null)
            await _userService.SaveFeedbackAsync(email, Result);

        TempData["FeedbackResult"] = System.Text.Json.JsonSerializer.Serialize(Result);
        return RedirectToPage("/Document/FeedbackResult");
    }

    public async Task<IActionResult> OnPostHideFeedbackHistoryAsync(string id)
    {
        var email = HttpContext.Session.GetString("UserEmail");
        if (string.IsNullOrWhiteSpace(email))
            return new JsonResult(new { success = false, message = "User session expired." }) { StatusCode = 401 };

        var success = await _userService.DeleteFeedbackResponseAsync(id, email);
        return new JsonResult(new
        {
            success,
            message = success ? "Feedback history removed from your view." : "Could not remove this feedback history."
        });
    }

    private int ResolvePostedBatchIndex(List<QueuedDocument> documents, string? documentText)
    {
        if (documents.Count <= 0) return 0;

        // Deterministic multi-document feedback cursor.
        // The Feedback page is loaded by the server with the current queued document, and the form
        // hidden CurrentBatchIndex is rewritten from that server value immediately before submit.
        // Do not infer from filename/text because repeated PDFs can share names or extracted text,
        // which caused document 3/3 to render as 2/3.
        if (CurrentBatchIndex.HasValue)
            return Math.Clamp(CurrentBatchIndex.Value, 0, documents.Count - 1);

        var sessionIndex = GetCurrentBatchIndex(documents.Count);
        return Math.Clamp(sessionIndex, 0, documents.Count - 1);
    }

    private static string NormalizeBatchText(string? value)
    {
        return string.IsNullOrWhiteSpace(value)
            ? string.Empty
            : value.Replace("\r\n", "\n").Replace("\r", "\n").Trim();
    }

    private void SyncBatchIndexWithDocumentText(string? documentText)
    {
        if (string.IsNullOrWhiteSpace(documentText)) return;

        var documents = GetQueuedDocuments();
        if (documents.Count <= 1) return;

        var matchedIndex = documents.FindIndex(d => string.Equals(d.Text, documentText, StringComparison.Ordinal));
        if (matchedIndex >= 0)
            HttpContext.Session.SetString(DashboardFeedbackBatchIndexKey, matchedIndex.ToString());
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

    private void RefreshBatchState()
    {
        var documents = GetQueuedDocuments();
        if (documents.Count <= 1) return;

        var index = GetCurrentBatchIndex(documents.Count);
        HttpContext.Session.SetString(DashboardFeedbackBatchIndexKey, index.ToString());
        HttpContext.Session.SetString(DashboardFeedbackBatchUploadIdKey, documents[index].UploadInstanceId ?? string.Empty);

        HasDocumentBatch = true;
        BatchIndex = index;
        BatchTotal = documents.Count;
        BatchFileName = documents[index].FileName;
        CurrentBatchIndex = index;
        CurrentBatchUploadInstanceId = documents[index].UploadInstanceId;
    }

    private bool TryLoadBatchDocumentIntoInput(int? requestedIndex = null, string? requestedUploadInstanceId = null)
    {
        var documents = GetQueuedDocuments();
        if (documents.Count == 0) return false;

        // The feedback queue must be deterministic: explicit query/index from the Next button wins,
        // then explicit upload id, then session. This prevents document 1/2 from repeating.
        var index = requestedIndex.HasValue ? Math.Clamp(requestedIndex.Value, 0, documents.Count - 1) : -1;

        if (index < 0 && !string.IsNullOrWhiteSpace(requestedUploadInstanceId))
        {
            index = documents.FindIndex(d => string.Equals(d.UploadInstanceId, requestedUploadInstanceId, StringComparison.OrdinalIgnoreCase));
        }

        if (index < 0)
        {
            var indexText = HttpContext.Session.GetString(DashboardFeedbackBatchIndexKey);
            index = int.TryParse(indexText, out var parsedIndex) ? parsedIndex : -1;
        }

        if (index < 0)
        {
            var activeUploadId = HttpContext.Session.GetString(DashboardFeedbackBatchUploadIdKey);
            if (!string.IsNullOrWhiteSpace(activeUploadId))
                index = documents.FindIndex(d => string.Equals(d.UploadInstanceId, activeUploadId, StringComparison.OrdinalIgnoreCase));
        }

        if (index < 0) index = 0;
        index = Math.Clamp(index, 0, documents.Count - 1);
        HttpContext.Session.SetString(DashboardFeedbackBatchIndexKey, index.ToString());
        HttpContext.Session.SetString(DashboardFeedbackBatchUploadIdKey, documents[index].UploadInstanceId ?? string.Empty);

        var current = documents[index];
        Input.DocumentText = current.Text;
        Input.FileName = current.FileName;
        HasDocumentBatch = documents.Count > 1;
        BatchIndex = index;
        BatchTotal = documents.Count;
        BatchFileName = current.FileName;
        CurrentBatchIndex = index;
        CurrentBatchUploadInstanceId = current.UploadInstanceId;
        return true;
    }

    private async Task LoadFeedbackPageDataAsync()
    {
        await LoadSelectedAiModelAsync();
        await LoadFeedbackHistoryAsync();
    }

    private async Task LoadSelectedAiModelAsync()
    {
        var sessionModel = HttpContext.Session.GetString("SelectedAiModel");
        if (!string.IsNullOrWhiteSpace(sessionModel))
        {
            ActiveAiModel = UserService.NormalizeAiModel(sessionModel);
            ActiveAiModelLabel = GetAiModelDisplayName(ActiveAiModel);
            return;
        }

        var email = HttpContext.Session.GetString("UserEmail");
        if (!string.IsNullOrWhiteSpace(email))
        {
            try
            {
                var preference = await _userService.GetActiveAiModelPreferenceAsync(email);
                ActiveAiModel = UserService.NormalizeAiModel(preference?.Model);
                HttpContext.Session.SetString("SelectedAiModel", ActiveAiModel);
            }
            catch
            {
                ActiveAiModel = "gemini";
            }
        }

        ActiveAiModelLabel = GetAiModelDisplayName(ActiveAiModel);
    }

    public static string GetAiModelDisplayName(string? model)
    {
        return UserService.NormalizeAiModel(model) switch
        {
            "openai/gpt-oss-120b" => "Groq GPT-OSS 120B",
            _ => "Gemini 3.5 / 3.0 / 2.5"
        };
    }

    private async Task LoadFeedbackHistoryAsync()
    {
        var email = HttpContext.Session.GetString("UserEmail");
        if (string.IsNullOrWhiteSpace(email))
            return;

        RecentFeedbackHistory = (await _userService.GetFeedbackHistoryAsync(email))
            .OrderByDescending(x => x.CreatedAt)
            .Take(10)
            .ToList();
    }

    public string GetFeedbackTitle(ChatFeedbackHistory feedback) =>
        !string.IsNullOrWhiteSpace(feedback.Grade)
            ? $"Grade {feedback.Grade} feedback"
            : "Saved feedback";

    public string GetFeedbackDate(ChatFeedbackHistory feedback) =>
        feedback.CreatedAt == default ? "Date unavailable" : feedback.CreatedAt.ToLocalTime().ToString("dd MMM yyyy, HH:mm");

    public string GetFeedbackPreview(ChatFeedbackHistory feedback)
    {
        var text = UserService.ConvertHtmlToFriendlyText(feedback.Response ?? feedback.Corrections ?? "No feedback response saved yet.");
        if (string.IsNullOrWhiteSpace(text)) return "No feedback response saved yet.";
        text = System.Text.RegularExpressions.Regex.Replace(text.Trim(), @"\s+", " ");
        return text.Length <= 120 ? text : text[..120].TrimEnd() + "...";
    }

    public object BuildFeedbackClientModel(ChatFeedbackHistory feedback) => new
    {
        id = feedback.Id,
        title = GetFeedbackTitle(feedback),
        date = GetFeedbackDate(feedback),
        preview = GetFeedbackPreview(feedback),
        response = UserService.ConvertHtmlToFriendlyText(feedback.Response),
        corrections = UserService.ConvertHtmlToFriendlyText(feedback.Corrections),
        grade = feedback.Grade ?? "Not graded",
        overall = feedback.ScoreOverall?.ToString("0.##") ?? "—",
        risk = feedback.ScoreRisk?.ToString("0.##") ?? "—",
        completeness = feedback.ScoreCompleteness?.ToString("0.##") ?? "—",
        confidence = feedback.Confidence?.ToString("0.##") ?? "—"
    };
}