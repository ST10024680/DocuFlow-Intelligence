using Microsoft.Extensions.Options;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using RicohAiDocumentPortal.Helpers;
using RicohAiDocumentPortal.Models;
using RicohAiDocumentPortal.Services;

namespace RicohAiDocumentPortal.Pages.Document;

public class ChatModel : PageModel
{
    private readonly IDocumentChatService _chatService;
    private readonly IUserService _userService;
    private readonly GeminiSettings _settings;
    private const string ChatHistoryKey = "ChatHistory";
    private const string ChatDocumentKey = "ChatDocument";
    private const string DashboardDocumentKey = "DashboardDocument";
    private const string DashboardDocumentBatchKey = "DashboardDocumentBatch";
    private const string DashboardChatBatchIndexKey = "DashboardChatBatchIndex";
    private const string DashboardChatBatchUploadIdKey = "DashboardChatBatchUploadId";

    public ChatModel(IDocumentChatService chatService, IUserService userService, IOptions<GeminiSettings> settings)
    {
        _chatService = chatService;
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
        public string DocumentText { get; set; } = string.Empty;
        public string Question { get; set; } = string.Empty;
    }

    public List<ChatMessage> Messages { get; set; } = new List<ChatMessage>();
    public List<HistoryOfChat> RecentChatHistory { get; set; } = new List<HistoryOfChat>();
    public string ActiveAiModel { get; set; } = "gemini";
    public string ActiveAiModelLabel { get; set; } = "Gemini 3.5 / 3.0 / 2.5";
    public bool HasDocumentBatch { get; set; }
    public int BatchIndex { get; set; }
    public int BatchTotal { get; set; }
    public string BatchFileName { get; set; } = string.Empty;
    public bool HasNextBatchDocument => HasDocumentBatch && BatchIndex < BatchTotal - 1;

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

    public async Task<IActionResult> OnGetAsync()
    {
        var redirect = AuthHelper.RedirectIfNotAuthenticated(this);
        if (redirect is not null) return redirect;

        if (TryLoadBatchDocumentIntoInput())
        {
            HttpContext.Session.SetString(ChatDocumentKey, Input.DocumentText);
        }
        else if (TempData["PreloadedDocument"] is string preloaded && !string.IsNullOrWhiteSpace(preloaded))
        {
            HttpContext.Session.SetString(ChatDocumentKey, preloaded);
            HttpContext.Session.Remove(ChatHistoryKey);
            Input.DocumentText = preloaded;
        }
        else
        {
            Input.DocumentText = HttpContext.Session.GetString(ChatDocumentKey) ?? string.Empty;
        }

        Messages = GetChatHistory();
        await LoadChatPageDataAsync();
        return Page();
    }

    public async Task<IActionResult> OnPostAskAsync()
    {
        if (string.IsNullOrWhiteSpace(Input.DocumentText))
        {
            TempData["ErrorMessage"] = "Document text is required.";
            Messages = GetChatHistory();
            RefreshBatchState();
            await LoadChatPageDataAsync();
            return Page();
        }

        if (string.IsNullOrWhiteSpace(Input.Question))
        {
            TempData["ErrorMessage"] = "Please enter a question.";
            Messages = GetChatHistory();
            RefreshBatchState();
            await LoadChatPageDataAsync();
            return Page();
        }

        var documents = GetQueuedDocuments();
        if (documents.Count > 1)
        {
            var currentIndex = ResolvePostedBatchIndex(documents, Input.DocumentText);
            HttpContext.Session.SetString(DashboardChatBatchIndexKey, currentIndex.ToString());
            HttpContext.Session.SetString(DashboardChatBatchUploadIdKey, documents[currentIndex].UploadInstanceId ?? string.Empty);
        }

        var history = GetChatHistory();
        history.Add(new ChatMessage { Sender = "User", Text = Input.Question });

        var response = await _chatService.AskAsync(Input.DocumentText, Input.Question);

        history.Add(new ChatMessage
        {
            Sender = "AI",
            Text = response.Answer,
            ModelLabel = response.GeneratedByModel,
            AttemptNumber = response.AttemptNumber,
            UsedFallback = response.UsedFallback
        });

        SaveChatHistory(history);
        HttpContext.Session.SetString(ChatDocumentKey, Input.DocumentText);

        // Save AI response to history_of_chat
        var email = HttpContext.Session.GetString("UserEmail");
        if (!string.IsNullOrWhiteSpace(email) && !string.IsNullOrWhiteSpace(response.Answer))
            await _userService.SaveChatResponseAsync(email, response.Answer);

        // Render the updated chat in the same response instead of redirecting back to the page.
        // This prevents the browser from showing the loading skeleton while waiting for a second
        // navigation/redirect refresh, which caused the answer to only appear after switching tabs/pages.
        Messages = history;
        Input.Question = string.Empty;
        RefreshBatchState();
        ModelState.Remove("Input.Question");
        ModelState.Remove(nameof(Input) + "." + nameof(Input.Question));
        await LoadChatPageDataAsync();
        Response.Headers["Cache-Control"] = "no-store, no-cache, must-revalidate, max-age=0";
        Response.Headers["Pragma"] = "no-cache";
        return Page();
    }

    public async Task<IActionResult> OnPostHideChatHistoryAsync(string id)
    {
        var email = HttpContext.Session.GetString("UserEmail");
        if (string.IsNullOrWhiteSpace(email))
            return new JsonResult(new { success = false, message = "User session expired." }) { StatusCode = 401 };

        var success = await _userService.DeleteChatResponseAsync(id, email);
        return new JsonResult(new
        {
            success,
            message = success ? "Chat history removed from your view." : "Could not remove this chat history."
        });
    }

    public IActionResult OnPostReset()
    {
        HttpContext.Session.Remove(ChatHistoryKey);
        HttpContext.Session.Remove(ChatDocumentKey);
        HttpContext.Session.Remove(DashboardChatBatchUploadIdKey);
        return RedirectToPage();
    }

    public IActionResult OnPostNextBatch(int? currentIndex, string? currentUploadInstanceId)
    {
        var redirect = AuthHelper.RedirectIfNotAuthenticated(this);
        if (redirect is not null) return redirect;

        var documents = GetQueuedDocuments();
        if (documents.Count == 0)
            return RedirectToPage("/Dashboard/Index");

        var resolvedIndex = ResolveBatchIndex(documents, currentIndex, currentUploadInstanceId);

        var nextIndex = Math.Min(resolvedIndex + 1, documents.Count - 1);
        HttpContext.Session.SetString(DashboardChatBatchIndexKey, nextIndex.ToString());
        HttpContext.Session.SetString(DashboardChatBatchUploadIdKey, documents[nextIndex].UploadInstanceId ?? string.Empty);
        HttpContext.Session.SetString(DashboardDocumentKey, documents[nextIndex].Text);
        HttpContext.Session.SetString(ChatDocumentKey, documents[nextIndex].Text);
        HttpContext.Session.Remove(ChatHistoryKey);
        TempData["PreloadedDocument"] = documents[nextIndex].Text;

        return RedirectToPage("/Document/Chat");
    }

    private int ResolvePostedBatchIndex(List<QueuedDocument> documents, string? documentText)
    {
        if (documents.Count <= 0) return 0;

        if (!string.IsNullOrWhiteSpace(CurrentBatchUploadInstanceId))
        {
            var uploadMatch = documents.FindIndex(d => string.Equals(d.UploadInstanceId, CurrentBatchUploadInstanceId, StringComparison.OrdinalIgnoreCase));
            if (uploadMatch >= 0) return uploadMatch;
        }

        if (CurrentBatchIndex.HasValue)
            return Math.Clamp(CurrentBatchIndex.Value, 0, documents.Count - 1);

        var sessionIndex = GetCurrentBatchIndex(documents.Count);
        if (sessionIndex >= 0 && sessionIndex < documents.Count) return sessionIndex;

        if (!string.IsNullOrWhiteSpace(documentText))
        {
            var matchedIndex = documents.FindIndex(d => string.Equals(d.Text, documentText, StringComparison.Ordinal));
            if (matchedIndex >= 0) return matchedIndex;
        }

        return 0;
    }

    private int ResolveBatchIndex(List<QueuedDocument> documents, int? currentIndex, string? uploadInstanceId)
    {
        if (documents.Count <= 0) return 0;
        if (!string.IsNullOrWhiteSpace(uploadInstanceId))
        {
            var uploadMatch = documents.FindIndex(d => string.Equals(d.UploadInstanceId, uploadInstanceId, StringComparison.OrdinalIgnoreCase));
            if (uploadMatch >= 0) return uploadMatch;
        }
        if (currentIndex.HasValue) return Math.Clamp(currentIndex.Value, 0, documents.Count - 1);
        return GetCurrentBatchIndex(documents.Count);
    }

    private void SyncBatchIndexWithDocumentText(string? documentText)
    {
        if (string.IsNullOrWhiteSpace(documentText)) return;

        var documents = GetQueuedDocuments();
        if (documents.Count <= 1) return;

        var matchedIndex = documents.FindIndex(d => string.Equals(d.Text, documentText, StringComparison.Ordinal));
        if (matchedIndex >= 0)
            HttpContext.Session.SetString(DashboardChatBatchIndexKey, matchedIndex.ToString());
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
        var documents = GetQueuedDocuments();
        var activeUploadId = HttpContext.Session.GetString(DashboardChatBatchUploadIdKey);
        if (!string.IsNullOrWhiteSpace(activeUploadId) && documents.Count > 0)
        {
            var uploadIndex = documents.FindIndex(d => string.Equals(d.UploadInstanceId, activeUploadId, StringComparison.OrdinalIgnoreCase));
            if (uploadIndex >= 0) return Math.Clamp(uploadIndex, 0, total - 1);
        }
        var indexText = HttpContext.Session.GetString(DashboardChatBatchIndexKey);
        var index = int.TryParse(indexText, out var parsedIndex) ? parsedIndex : 0;
        return Math.Clamp(index, 0, total - 1);
    }

    private void RefreshBatchState()
    {
        var documents = GetQueuedDocuments();
        if (documents.Count <= 1) return;

        var index = GetCurrentBatchIndex(documents.Count);
        HttpContext.Session.SetString(DashboardChatBatchIndexKey, index.ToString());
        HttpContext.Session.SetString(DashboardChatBatchUploadIdKey, documents[index].UploadInstanceId ?? string.Empty);
        HasDocumentBatch = true;
        BatchIndex = index;
        BatchTotal = documents.Count;
        BatchFileName = documents[index].FileName;
        CurrentBatchIndex = index;
        CurrentBatchUploadInstanceId = documents[index].UploadInstanceId;
    }

    private bool TryLoadBatchDocumentIntoInput()
    {
        var documents = GetQueuedDocuments();
        if (documents.Count == 0) return false;

        var index = GetCurrentBatchIndex(documents.Count);
        HttpContext.Session.SetString(DashboardChatBatchIndexKey, index.ToString());
        HttpContext.Session.SetString(DashboardChatBatchUploadIdKey, documents[index].UploadInstanceId ?? string.Empty);
        var current = documents[index];
        Input.DocumentText = current.Text;
        HasDocumentBatch = documents.Count > 1;
        BatchIndex = index;
        BatchTotal = documents.Count;
        BatchFileName = current.FileName;
        CurrentBatchIndex = index;
        CurrentBatchUploadInstanceId = current.UploadInstanceId;
        return true;
    }

    private List<ChatMessage> GetChatHistory()
    {
        var json = HttpContext.Session.GetString(ChatHistoryKey);
        if (string.IsNullOrWhiteSpace(json))
            return new List<ChatMessage>();
        return JsonSerializer.Deserialize<List<ChatMessage>>(json) ?? new List<ChatMessage>();
    }

    private void SaveChatHistory(List<ChatMessage> history)
    {
        HttpContext.Session.SetString(ChatHistoryKey, JsonSerializer.Serialize(history));
    }

    private async Task LoadChatPageDataAsync()
    {
        await LoadSelectedAiModelAsync();
        await LoadChatHistoryAsync();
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

    private async Task LoadChatHistoryAsync()
    {
        var email = HttpContext.Session.GetString("UserEmail");
        if (string.IsNullOrWhiteSpace(email))
            return;

        RecentChatHistory = (await _userService.GetChatHistoryAsync(email))
            .OrderByDescending(x => x.CreatedAt)
            .Take(10)
            .ToList();
    }

    public static string GetAiModelDisplayName(string? model)
    {
        return UserService.NormalizeAiModel(model) switch
        {
            "openai/gpt-oss-120b" => "Groq GPT-OSS 120B",
            _ => "Gemini 3.5 / 3.0 / 2.5"
        };
    }

    public string GetChatDate(HistoryOfChat chat) =>
        chat.CreatedAt == default ? "Date unavailable" : chat.CreatedAt.ToLocalTime().ToString("dd MMM yyyy, HH:mm");

    public string GetChatPreview(HistoryOfChat chat)
    {
        var text = UserService.ConvertHtmlToFriendlyText(chat.Response);
        if (string.IsNullOrWhiteSpace(text)) return "Saved chat response";
        text = System.Text.RegularExpressions.Regex.Replace(text.Trim(), @"\s+", " ");
        return text.Length <= 120 ? text : text[..120].TrimEnd() + "...";
    }

    public string GetChatTitle(HistoryOfChat chat)
    {
        var text = UserService.ConvertHtmlToFriendlyText(chat.Response);
        if (string.IsNullOrWhiteSpace(text)) return "Saved chat response";
        var firstLine = text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault() ?? text;
        firstLine = System.Text.RegularExpressions.Regex.Replace(firstLine.Trim(), @"\s+", " ");
        return firstLine.Length <= 60 ? firstLine : firstLine[..60].TrimEnd() + "...";
    }

    public object BuildChatClientModel(HistoryOfChat chat) => new
    {
        id = chat.Id,
        title = GetChatTitle(chat),
        date = GetChatDate(chat),
        preview = GetChatPreview(chat),
        response = UserService.ConvertHtmlToFriendlyText(chat.Response)
    };
}