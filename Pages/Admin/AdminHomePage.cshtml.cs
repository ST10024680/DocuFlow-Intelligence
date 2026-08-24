using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using RicohAiDocumentPortal.Models;
using PortalUser = RicohAiDocumentPortal.Models.User;
//using Supabase.Postgrest.Constants;
using static Supabase.Postgrest.Constants;

namespace RicohAiDocumentPortal.Pages.Admin;

public class AdminHomePageModel : PageModel
{
    private readonly Supabase.Client _supabase;
    private readonly IConfiguration _configuration;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<AdminHomePageModel> _logger;

    private const string AdminSessionKey = "IsAdmin";
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    public AdminHomePageModel(
        Supabase.Client supabase,
        IConfiguration configuration,
        IHttpClientFactory httpClientFactory,
        ILogger<AdminHomePageModel> logger)
    {
        _supabase = supabase;
        _configuration = configuration;
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public List<AdminUserRow> SupabaseUsers { get; set; } = new();
    public List<FirebaseUserRow> FirebaseUsers { get; set; } = new();
    public List<DocumentHistory> Documents { get; set; } = new();
    public List<HistoryOfChat> ChatHistory { get; set; } = new();
    public List<ChatFeedbackHistory> FeedbackHistory { get; set; } = new();
    public AdminStats Stats { get; set; } = new();
    public string? StatusMessage { get; set; }
    public string? ErrorMessage { get; set; }
    public string FirebaseStatus { get; set; } = "Firebase Admin service account is not configured yet.";

    public async Task<IActionResult> OnGetAsync()
    {
        if (!IsAdminSession())
            return RedirectToPage("/Account/Login");

        await LoadDashboardAsync();
        return Page();
    }

    public async Task<IActionResult> OnPostUpdateUserAsync(string email, string? name, string? surname, string? theme, string? paymentPackage)
    {
        if (!IsAdminSession())
            return new JsonResult(new { success = false, message = "Admin access is required." }) { StatusCode = 403 };

        email = Clean(email);
        if (string.IsNullOrWhiteSpace(email))
            return new JsonResult(new { success = false, message = "User email is required." }) { StatusCode = 400 };

        try
        {
            var safeTheme = NormalizeTheme(theme);
            var result = await _supabase
                .From<PortalUser>()
                .Where(u => u.Email == email)
                .Set(u => u.Name, Clean(name, 80))
                .Set(u => u.Surname, Clean(surname, 80))
                .Set(u => u.Theme, safeTheme)
                .Set(u => u.PaymentPackage, Clean(paymentPackage, 80))
                .Update();

            return new JsonResult(new
            {
                success = result.Models.Count > 0,
                message = result.Models.Count > 0 ? "User updated successfully." : "User could not be updated."
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Admin failed to update user {Email}", email);
            return new JsonResult(new { success = false, message = "User update failed." }) { StatusCode = 500 };
        }
    }

    public async Task<IActionResult> OnPostDeleteUserAsync(string email)
    {
        if (!IsAdminSession())
            return new JsonResult(new { success = false, message = "Admin access is required." }) { StatusCode = 403 };

        email = Clean(email);
        if (string.IsNullOrWhiteSpace(email))
            return new JsonResult(new { success = false, message = "User email is required." }) { StatusCode = 400 };

        try
        {
            // Check that the user exists first because Supabase .Delete() returns void in this client version.
            var existing = await _supabase
                .From<PortalUser>()
                .Where(u => u.Email == email)
                .Get();

            if (existing.Models.Count == 0)
            {
                return new JsonResult(new
                {
                    success = false,
                    message = "User was not found in Supabase."
                });
            }

            // The database schema has ON DELETE CASCADE, so related document/chat/feedback rows are removed with the user.
            await _supabase
                .From<PortalUser>()
                .Where(u => u.Email == email)
                .Delete();

            return new JsonResult(new
            {
                success = true,
                message = "User deleted from Supabase. If this user also exists in Firebase, remove them from Firebase Authentication as well."
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Admin failed to delete user {Email}", email);
            return new JsonResult(new { success = false, message = "User delete failed." }) { StatusCode = 500 };
        }
    }



    public async Task<IActionResult> OnGetRecordDetailsAsync(string type, string id)
    {
        if (!IsAdminSession())
            return new JsonResult(new { success = false, message = "Admin access is required." }) { StatusCode = 403 };

        type = Clean(type, 40).ToLowerInvariant();
        id = Clean(id, 120);
        if (string.IsNullOrWhiteSpace(type) || string.IsNullOrWhiteSpace(id))
            return new JsonResult(new { success = false, message = "Record type and ID are required." }) { StatusCode = 400 };

        try
        {
            return type switch
            {
                "document" => await BuildDocumentDetailAsync(id),
                "chat" => await BuildChatDetailAsync(id),
                "feedback" => await BuildFeedbackDetailAsync(id),
                _ => new JsonResult(new { success = false, message = "Unsupported record type." }) { StatusCode = 400 }
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Admin failed to load {Type} detail for {Id}", type, id);
            return new JsonResult(new { success = false, message = "Record details could not be loaded." }) { StatusCode = 500 };
        }
    }

    private async Task<IActionResult> BuildDocumentDetailAsync(string id)
    {
        var response = await _supabase.From<DocumentHistory>().Where(d => d.Id == id).Get();
        var doc = response.Models.FirstOrDefault();
        if (doc == null)
            return new JsonResult(new { success = false, message = "Document record was not found." }) { StatusCode = 404 };

        var related = await LoadRelatedRecordsAsync(doc.Email, doc.CreatedAt);
        return new JsonResult(new
        {
            success = true,
            type = "Document Upload",
            email = doc.Email,
            date = FormatDate(doc.CreatedAt),
            status = BuildVisibilityStatus(doc.IsHiddenFromUser, doc.AdminReviewed),
            summary = string.IsNullOrWhiteSpace(doc.Metadata) ? "Document metadata unavailable" : doc.Metadata,
            sections = new[]
            {
                new AdminDetailSection("Document Information", new[]
                {
                    new AdminDetailField("Record ID", doc.Id),
                    new AdminDetailField("Created", FormatDate(doc.CreatedAt)),
                    new AdminDetailField("Hidden by user", doc.IsHiddenFromUser ? "Yes" : "No"),
                    new AdminDetailField("Hidden at", FormatDate(doc.HiddenAt)),
                    new AdminDetailField("Admin reviewed", doc.AdminReviewed ? "Yes" : "No"),
                    new AdminDetailField("Admin reviewed at", FormatDate(doc.AdminReviewedAt)),
                    new AdminDetailField("Metadata", doc.Metadata ?? "Not available")
                }),
                new AdminDetailSection("Extracted Document Text", new[]
                {
                    new AdminDetailField("Extracted text", PreviewText(doc.ExtractedText, 6000))
                }),
                related
            }
        });
    }

    private async Task<IActionResult> BuildChatDetailAsync(string id)
    {
        var response = await _supabase.From<HistoryOfChat>().Where(c => c.Id == id).Get();
        var chat = response.Models.FirstOrDefault();
        if (chat == null)
            return new JsonResult(new { success = false, message = "Chat record was not found." }) { StatusCode = 404 };

        var related = await LoadRelatedRecordsAsync(chat.Email, chat.CreatedAt);
        return new JsonResult(new
        {
            success = true,
            type = "Chat Request",
            email = chat.Email,
            date = FormatDate(chat.CreatedAt),
            status = BuildVisibilityStatus(chat.IsHiddenFromUser, chat.AdminReviewed),
            summary = PreviewText(chat.Response, 300),
            sections = new[]
            {
                new AdminDetailSection("Chat Information", new[]
                {
                    new AdminDetailField("Record ID", chat.Id),
                    new AdminDetailField("Created", FormatDate(chat.CreatedAt)),
                    new AdminDetailField("Hidden by user", chat.IsHiddenFromUser ? "Yes" : "No"),
                    new AdminDetailField("Hidden at", FormatDate(chat.HiddenAt)),
                    new AdminDetailField("Admin reviewed", chat.AdminReviewed ? "Yes" : "No"),
                    new AdminDetailField("Admin reviewed at", FormatDate(chat.AdminReviewedAt))
                }),
                new AdminDetailSection("AI Chat Response", new[]
                {
                    new AdminDetailField("Response", PreviewText(chat.Response, 6000))
                }),
                related
            }
        });
    }

    private async Task<IActionResult> BuildFeedbackDetailAsync(string id)
    {
        var response = await _supabase.From<ChatFeedbackHistory>().Where(f => f.Id == id).Get();
        var feedback = response.Models.FirstOrDefault();
        if (feedback == null)
            return new JsonResult(new { success = false, message = "Feedback record was not found." }) { StatusCode = 404 };

        var related = await LoadRelatedRecordsAsync(feedback.Email, feedback.CreatedAt);
        return new JsonResult(new
        {
            success = true,
            type = "AI Feedback",
            email = feedback.Email,
            date = FormatDate(feedback.CreatedAt),
            status = BuildVisibilityStatus(feedback.IsHiddenFromUser, feedback.AdminReviewed),
            summary = $"Grade: {feedback.Grade ?? "N/A"} · Overall: {FormatNumber(feedback.ScoreOverall)}",
            sections = new[]
            {
                new AdminDetailSection("Feedback Scores", new[]
                {
                    new AdminDetailField("Record ID", feedback.Id),
                    new AdminDetailField("Created", FormatDate(feedback.CreatedAt)),
                    new AdminDetailField("Grade", feedback.Grade ?? "N/A"),
                    new AdminDetailField("Overall score", FormatNumber(feedback.ScoreOverall)),
                    new AdminDetailField("Risk score", FormatNumber(feedback.ScoreRisk)),
                    new AdminDetailField("Completeness score", FormatNumber(feedback.ScoreCompleteness)),
                    new AdminDetailField("Confidence", FormatNumber(feedback.Confidence)),
                    new AdminDetailField("Hidden by user", feedback.IsHiddenFromUser ? "Yes" : "No"),
                    new AdminDetailField("Hidden at", FormatDate(feedback.HiddenAt)),
                    new AdminDetailField("Admin reviewed", feedback.AdminReviewed ? "Yes" : "No"),
                    new AdminDetailField("Admin reviewed at", FormatDate(feedback.AdminReviewedAt))
                }),
                new AdminDetailSection("AI Feedback Content", new[]
                {
                    new AdminDetailField("Response", PreviewText(feedback.Response, 6000)),
                    new AdminDetailField("Red flags", PreviewText(feedback.RedFlags, 2500)),
                    new AdminDetailField("Corrections", PreviewText(feedback.Corrections, 3500))
                }),
                related
            }
        });
    }

    private async Task<AdminDetailSection> LoadRelatedRecordsAsync(string email, DateTime referenceTime)
    {
        var documentResponse = await _supabase.From<DocumentHistory>().Order("created_at", Ordering.Descending).Limit(200).Get();
        var chatResponse = await _supabase.From<HistoryOfChat>().Order("created_at", Ordering.Descending).Limit(200).Get();
        var feedbackResponse = await _supabase.From<ChatFeedbackHistory>().Order("created_at", Ordering.Descending).Limit(200).Get();

        var doc = documentResponse.Models
            .Where(d => SameEmail(d.Email, email))
            .OrderBy(d => Math.Abs((d.CreatedAt - referenceTime).TotalMinutes))
            .FirstOrDefault();
        var chat = chatResponse.Models
            .Where(c => SameEmail(c.Email, email))
            .OrderBy(c => Math.Abs((c.CreatedAt - referenceTime).TotalMinutes))
            .FirstOrDefault();
        var feedback = feedbackResponse.Models
            .Where(f => SameEmail(f.Email, email))
            .OrderBy(f => Math.Abs((f.CreatedAt - referenceTime).TotalMinutes))
            .FirstOrDefault();

        return new AdminDetailSection("Related User Activity", new[]
        {
            new AdminDetailField("Nearest uploaded document", doc == null ? "No related document found." : $"{FormatDate(doc.CreatedAt)} · {(string.IsNullOrWhiteSpace(doc.Metadata) ? "Metadata unavailable" : PreviewText(doc.Metadata, 400))}"),
            new AdminDetailField("Document extracted text preview", doc == null ? "No related document text available." : PreviewText(doc.ExtractedText, 1000)),
            new AdminDetailField("Nearest chat response", chat == null ? "No related chat found." : $"{FormatDate(chat.CreatedAt)} · {PreviewText(chat.Response, 1000)}"),
            new AdminDetailField("Nearest AI feedback", feedback == null ? "No related feedback found." : $"{FormatDate(feedback.CreatedAt)} · Grade {feedback.Grade ?? "N/A"} · {PreviewText(feedback.Response, 1000)}")
        });
    }

    private static string BuildVisibilityStatus(bool hidden, bool reviewed)
    {
        if (hidden && reviewed) return "Hidden by user · reviewed by admin";
        if (hidden) return "Hidden by user · awaiting admin review";
        return "Visible to user";
    }

    private static string PreviewText(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value)) return "Not available";
        var cleaned = value.Replace("\0", string.Empty).Trim();
        return cleaned.Length <= maxLength ? cleaned : cleaned[..maxLength] + "...";
    }

    private static string FormatDate(DateTime? value) => value.HasValue ? value.Value.ToString("dd MMM yyyy, HH:mm") : "Not available";

    private static string FormatNumber(decimal? value) => value.HasValue ? value.Value.ToString("0.##") : "0";

    public async Task<IActionResult> OnPostClearReviewedActionsAsync()
    {
        if (!IsAdminSession())
            return new JsonResult(new { success = false, message = "Admin access is required." }) { StatusCode = 403 };

        try
        {
            var now = DateTime.Now;
            var updated = 0;

            var documentResponse = await _supabase.From<DocumentHistory>().Get();
            foreach (var item in documentResponse.Models.Where(d => d.IsHiddenFromUser && !d.AdminReviewed))
            {
                await _supabase.From<DocumentHistory>()
                    .Where(d => d.Id == item.Id)
                    .Set(d => d.AdminReviewed, true)
                    .Set(d => d.AdminReviewedAt, now)
                    .Update();
                updated++;
            }

            var chatResponse = await _supabase.From<HistoryOfChat>().Get();
            foreach (var item in chatResponse.Models.Where(c => c.IsHiddenFromUser && !c.AdminReviewed))
            {
                await _supabase.From<HistoryOfChat>()
                    .Where(c => c.Id == item.Id)
                    .Set(c => c.AdminReviewed, true)
                    .Set(c => c.AdminReviewedAt, now)
                    .Update();
                updated++;
            }

            var feedbackResponse = await _supabase.From<ChatFeedbackHistory>().Get();
            foreach (var item in feedbackResponse.Models.Where(f => f.IsHiddenFromUser && !f.AdminReviewed))
            {
                await _supabase.From<ChatFeedbackHistory>()
                    .Where(f => f.Id == item.Id)
                    .Set(f => f.AdminReviewed, true)
                    .Set(f => f.AdminReviewedAt, now)
                    .Update();
                updated++;
            }

            return new JsonResult(new { success = true, message = updated == 0 ? "No action records needed clearing." : $"Cleared {updated} reviewed action record(s)." });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Admin failed to clear reviewed actions.");
            return new JsonResult(new { success = false, message = "Could not clear reviewed actions. Please make sure the admin_reviewed columns exist in Supabase." }) { StatusCode = 500 };
        }
    }

    private async Task LoadDashboardAsync()
    {
        try
        {
            var usersResponse = await _supabase.From<PortalUser>().Order("created_at", Ordering.Descending).Get();
            var documentResponse = await _supabase.From<DocumentHistory>().Order("created_at", Ordering.Descending).Limit(500).Get();
            var chatResponse = await _supabase.From<HistoryOfChat>().Order("created_at", Ordering.Descending).Limit(500).Get();
            var feedbackResponse = await _supabase.From<ChatFeedbackHistory>().Order("created_at", Ordering.Descending).Limit(500).Get();

            Documents = documentResponse.Models.Where(d => d != null).ToList();
            ChatHistory = chatResponse.Models.Where(c => c != null).ToList();
            FeedbackHistory = feedbackResponse.Models.Where(f => f != null).ToList();

            SupabaseUsers = usersResponse.Models
                .Where(u => u != null)
                .Select(u => BuildUserRow(u))
                .ToList();

            Stats = BuildStats(SupabaseUsers, Documents, ChatHistory, FeedbackHistory);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load admin dashboard data from Supabase.");
            ErrorMessage = "Some Supabase dashboard data could not be loaded.";
        }

        var firebaseResult = await LoadFirebaseUsersAsync();
        FirebaseUsers = firebaseResult.Users;
        FirebaseStatus = firebaseResult.Status;
    }

    private AdminUserRow BuildUserRow(PortalUser user)
    {
        var email = user.Email;
        var userDocs = Documents.Where(d => SameEmail(d.Email, email)).ToList();
        var userChats = ChatHistory.Where(c => SameEmail(c.Email, email)).ToList();
        var userFeedback = FeedbackHistory.Where(f => SameEmail(f.Email, email)).ToList();
        var lastActivity = userDocs.Select(d => d.CreatedAt)
            .Concat(userChats.Select(c => c.CreatedAt))
            .Concat(userFeedback.Select(f => f.CreatedAt))
            .DefaultIfEmpty(user.CreatedAt)
            .Max();

        return new AdminUserRow
        {
            Email = email,
            Name = user.Name,
            Surname = user.Surname,
            Theme = user.Theme,
            PaymentPackage = user.PaymentPackage,
            CreatedAt = user.CreatedAt,
            UploadedDocuments = userDocs.Count,
            ChatRequests = userChats.Count,
            FeedbackRequests = userFeedback.Count,
            LastActivityAt = lastActivity
        };
    }

    private static AdminStats BuildStats(List<AdminUserRow> users, List<DocumentHistory> docs, List<HistoryOfChat> chats, List<ChatFeedbackHistory> feedback)
    {
        var since7Days = DateTime.Now.AddDays(-7);
        var recentActive = users.Count(u => u.LastActivityAt >= since7Days);
        var stats = new AdminStats
        {
            RegisteredUsers = users.Count,
            RecentlyActiveUsers = recentActive,
            UploadedDocuments = docs.Count,
            ChatHistoryCount = chats.Count,
            FeedbackHistoryCount = feedback.Count,
            AiRequests = chats.Count + feedback.Count,
            DocumentAnalysisUsage = feedback.Count,
            ChatUsage = chats.Count,
            FeedbackGenerated = feedback.Count,
            ActivitySeries = Enumerable.Range(0, 7)
                .Select(offset => DateTime.Now.Date.AddDays(-6 + offset))
                .Select(day => new ActivityPoint
                {
                    Label = day.ToString("dd MMM"),
                    Documents = docs.Count(d => d.CreatedAt.Date == day),
                    Chats = chats.Count(c => c.CreatedAt.Date == day),
                    Feedback = feedback.Count(f => f.CreatedAt.Date == day)
                })
                .ToList()
        };

        var max = stats.ActivitySeries.Select(p => p.Total).DefaultIfEmpty(1).Max();
        if (max <= 0) max = 1;
        foreach (var point in stats.ActivitySeries)
            point.HeightPercent = Math.Max(6, (int)Math.Round(point.Total * 100.0 / max));

        return stats;
    }

    private async Task<FirebaseResult> LoadFirebaseUsersAsync()
    {
        var projectId = Clean(_configuration["Firebase:ProjectId"]);
        var serviceAccountConfig = _configuration["Firebase:ServiceAccountJson"]
            ?? _configuration["Firebase:ServiceAccountPath"]
            ?? _configuration["Firebase:ServiceAccountFile"]
            ?? System.Environment.GetEnvironmentVariable("FIREBASE_SERVICE_ACCOUNT_JSON")
            ?? System.Environment.GetEnvironmentVariable("GOOGLE_APPLICATION_CREDENTIALS");

        if (string.IsNullOrWhiteSpace(projectId) || string.IsNullOrWhiteSpace(serviceAccountConfig))
        {
            return new FirebaseResult
            {
                Status = "Firebase user listing needs Firebase:ProjectId and a service account JSON/path in appsettings.json.",
                Users = new List<FirebaseUserRow>()
            };
        }

        try
        {
            var serviceAccountJson = await ResolveFirebaseServiceAccountJsonAsync(serviceAccountConfig);
            var accessToken = await GetGoogleAccessTokenAsync(serviceAccountJson);
            var client = _httpClientFactory.CreateClient();

            using var request = new HttpRequestMessage(HttpMethod.Post, $"https://identitytoolkit.googleapis.com/v1/projects/{projectId}/accounts:query");
            request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);
            request.Content = new StringContent("{\"returnUserInfo\":true,\"limit\":100}", Encoding.UTF8, "application/json");

            using var response = await client.SendAsync(request);
            var payload = await response.Content.ReadAsStringAsync();
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Firebase user query failed with status {StatusCode}: {Payload}", response.StatusCode, payload);
                return new FirebaseResult
                {
                    Status = $"Firebase users could not be loaded. Status: {(int)response.StatusCode}. Check service account permissions and Firebase Authentication setup.",
                    Users = new()
                };
            }

            using var json = JsonDocument.Parse(payload);
            var users = new List<FirebaseUserRow>();
            if (json.RootElement.TryGetProperty("userInfo", out var userInfo) && userInfo.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in userInfo.EnumerateArray())
                {
                    users.Add(new FirebaseUserRow
                    {
                        Uid = GetJsonString(item, "localId"),
                        Email = GetJsonString(item, "email"),
                        DisplayName = GetJsonString(item, "displayName"),
                        Provider = item.TryGetProperty("providerUserInfo", out var providers) && providers.ValueKind == JsonValueKind.Array
                            ? string.Join(", ", providers.EnumerateArray().Select(p => GetJsonString(p, "providerId")).Where(p => !string.IsNullOrWhiteSpace(p)))
                            : "Firebase Auth",
                        LastLoginAt = ParseFirebaseTime(GetJsonString(item, "lastLoginAt")),
                        CreatedAt = ParseFirebaseTime(GetJsonString(item, "createdAt"))
                    });
                }
            }

            return new FirebaseResult
            {
                Status = users.Count > 0 ? $"Firebase users loaded successfully ({users.Count})." : "Firebase connected, but no Firebase Auth users were returned.",
                Users = users
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load Firebase users for admin dashboard.");
            return new FirebaseResult { Status = "Firebase users could not be loaded: " + ex.Message, Users = new() };
        }
    }

    private async Task<string> ResolveFirebaseServiceAccountJsonAsync(string serviceAccountConfig)
    {
        var value = serviceAccountConfig.Trim();

        // appsettings may contain the raw JSON object.
        if (value.StartsWith('{'))
            return value;

        // appsettings may contain a relative path such as Properties/firebase-adminsdk.json.
        var candidatePaths = new List<string>
        {
            value,
            Path.Combine(Directory.GetCurrentDirectory(), value),
            Path.Combine(AppContext.BaseDirectory, value),
            Path.Combine(Directory.GetCurrentDirectory(), "Properties", value),
            Path.Combine(AppContext.BaseDirectory, "Properties", value)
        };

        foreach (var path in candidatePaths.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (System.IO.File.Exists(path))
                return await System.IO.File.ReadAllTextAsync(path);
        }

        throw new FileNotFoundException("Firebase service account JSON file was not found. Check Firebase:ServiceAccountJson in appsettings.json.", value);
    }

    private async Task<string> GetGoogleAccessTokenAsync(string serviceAccountJson)
    {
        using var document = JsonDocument.Parse(serviceAccountJson);
        var root = document.RootElement;
        var clientEmail = GetJsonString(root, "client_email");
        var privateKey = GetJsonString(root, "private_key")?.Replace("\\n", "\n");
        if (string.IsNullOrWhiteSpace(clientEmail) || string.IsNullOrWhiteSpace(privateKey))
            throw new InvalidOperationException("Firebase service account is missing client_email or private_key.");

        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var header = Base64Url(JsonSerializer.SerializeToUtf8Bytes(new { alg = "RS256", typ = "JWT" }));
        var payload = Base64Url(JsonSerializer.SerializeToUtf8Bytes(new
        {
            iss = clientEmail,
            scope = "https://www.googleapis.com/auth/identitytoolkit",
            aud = "https://oauth2.googleapis.com/token",
            iat = now,
            exp = now + 3600
        }));
        var unsignedJwt = $"{header}.{payload}";

        using var rsa = RSA.Create();
        rsa.ImportFromPem(privateKey);
        var signature = rsa.SignData(Encoding.UTF8.GetBytes(unsignedJwt), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var jwt = $"{unsignedJwt}.{Base64Url(signature)}";

        var client = _httpClientFactory.CreateClient();
        var content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "urn:ietf:params:oauth:grant-type:jwt-bearer",
            ["assertion"] = jwt
        });
        using var response = await client.PostAsync("https://oauth2.googleapis.com/token", content);
        var tokenPayload = await response.Content.ReadAsStringAsync();
        response.EnsureSuccessStatusCode();

        using var tokenJson = JsonDocument.Parse(tokenPayload);
        return GetJsonString(tokenJson.RootElement, "access_token") ?? string.Empty;
    }

    private bool IsAdminSession() => HttpContext.Session.GetString(AdminSessionKey) == "true";

    private static bool SameEmail(string? left, string? right) => string.Equals(left?.Trim(), right?.Trim(), StringComparison.OrdinalIgnoreCase);

    private static string NormalizeTheme(string? theme)
    {
        var value = theme?.Trim().ToLowerInvariant();
        return value is "light" or "dark" ? value : "dark";
    }

    private static string Clean(string? value, int maxLength = 200)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        var cleaned = value.Replace("\0", string.Empty).Trim();
        return cleaned.Length <= maxLength ? cleaned : cleaned[..maxLength];
    }

    private static string? GetJsonString(JsonElement element, string propertyName)
    {
        return element.TryGetProperty(propertyName, out var value) && value.ValueKind != JsonValueKind.Null
            ? value.ToString()
            : null;
    }

    private static DateTime? ParseFirebaseTime(string? milliseconds)
    {
        return long.TryParse(milliseconds, out var ms)
            ? DateTimeOffset.FromUnixTimeMilliseconds(ms).LocalDateTime
            : null;
    }

    private static string Base64Url(byte[] bytes)
    {
        return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    public sealed class AdminUserRow
    {
        public string Email { get; set; } = string.Empty;
        public string? Name { get; set; }
        public string? Surname { get; set; }
        public string Theme { get; set; } = "dark";
        public string? PaymentPackage { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime LastActivityAt { get; set; }
        public int UploadedDocuments { get; set; }
        public int ChatRequests { get; set; }
        public int FeedbackRequests { get; set; }
        public int AiRequests => ChatRequests + FeedbackRequests;
    }

    public sealed class FirebaseUserRow
    {
        public string? Uid { get; set; }
        public string? Email { get; set; }
        public string? DisplayName { get; set; }
        public string? Provider { get; set; }
        public DateTime? CreatedAt { get; set; }
        public DateTime? LastLoginAt { get; set; }
    }

    public sealed class AdminStats
    {
        public int RegisteredUsers { get; set; }
        public int RecentlyActiveUsers { get; set; }
        public int UploadedDocuments { get; set; }
        public int ChatHistoryCount { get; set; }
        public int FeedbackHistoryCount { get; set; }
        public int AiRequests { get; set; }
        public int DocumentAnalysisUsage { get; set; }
        public int ChatUsage { get; set; }
        public int FeedbackGenerated { get; set; }
        public List<ActivityPoint> ActivitySeries { get; set; } = new();
    }

    public sealed class ActivityPoint
    {
        public string Label { get; set; } = string.Empty;
        public int Documents { get; set; }
        public int Chats { get; set; }
        public int Feedback { get; set; }
        public int Total => Documents + Chats + Feedback;
        public int HeightPercent { get; set; }
    }


    public sealed record AdminDetailSection(string Title, IEnumerable<AdminDetailField> Fields);

    public sealed record AdminDetailField(string Label, string Value);

    private sealed class FirebaseResult
    {
        public string Status { get; set; } = string.Empty;
        public List<FirebaseUserRow> Users { get; set; } = new();
    }
}
