using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using RicohAiDocumentPortal.Models;

namespace RicohAiDocumentPortal.Services
{
    public interface IUserService
    {
        Task<bool> SaveEmailAsync(string email, CancellationToken ct = default);
        Task<bool> UserExistsAsync(string email);
        Task<bool> SaveThemeAsync(string email, string theme);
        Task<string?> GetThemeAsync(string email);
        Task<User?> GetUserProfileAsync(string email);
        Task<bool> UpdateUserNameAsync(string email, string name);
        Task<AiModelPreference?> GetActiveAiModelPreferenceAsync(string email);
        Task<AiModelPreference?> GetSavedAiModelPreferenceAsync(string email, string model);
        Task<bool> SaveAiModelPreferenceAsync(string email, string model, string? apiKey);
        Task SaveDocumentAsync(string email, string extractedText, DocumentMetadata metadata);
        Task<List<DocumentHistory>> GetRecentDocumentsAsync(string email);
        Task<bool> HideDocumentHistoryAsync(string id, string email);
        Task SaveChatResponseAsync(string email, string response);
        Task SaveFeedbackAsync(string email, AnalyzeDocumentResponse result);

        Task<List<HistoryOfChat>> GetChatHistoryAsync(string email);
        Task<bool> UpdateChatResponseAsync(string id, string email, string response);
        Task<bool> DeleteChatResponseAsync(string id, string email);

        Task<List<ChatFeedbackHistory>> GetFeedbackHistoryAsync(string email);
        Task<bool> UpdateFeedbackResponseAsync(string id, string email, string? response, string? grade, string? corrections);
        Task<bool> DeleteFeedbackResponseAsync(string id, string email);
    }

    public class UserService : IUserService
    {
        private readonly Supabase.Client _supabase;
        private readonly ILogger<UserService> _logger;

        // ── Pre-compiled Regex patterns ──────────────────────────────────────────
        // Compiling once at startup is far cheaper than recompiling on every call.
        private static readonly Regex _rBlockTags    = new(@"<\s*(br|/p|/h[1-6]|/li)\s*/?>", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex _rLiTag        = new(@"<\s*li[^>]*>",                  RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex _rBlockClose   = new(@"<\s*/?(ul|ol|p|h[1-6])[^>]*>", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex _rAnyTag       = new(@"<[^>]+>",                        RegexOptions.Compiled);
        private static readonly Regex _rHorizontalWs = new(@"[ \t]+",                         RegexOptions.Compiled);
        private static readonly Regex _rMultiNewline = new(@"(\r?\n\s*){3,}",                 RegexOptions.Compiled);
        private static readonly Regex _rMultiSpace   = new(@"\s+",                            RegexOptions.Compiled);

        // ── Cached JsonSerializerOptions ─────────────────────────────────────────
        // Creating new JsonSerializerOptions per call builds reflection caches repeatedly.
        private static readonly JsonSerializerOptions _jsonOptions = new() { PropertyNameCaseInsensitive = true };

        public UserService(Supabase.Client supabase, ILogger<UserService> logger)
        {
            _supabase = supabase;
            _logger   = logger;
        }

        public async Task<bool> UserExistsAsync(string email)
        {
            var response = await _supabase
                .From<User>()
                .Where(u => u.Email == email)
                .Get();
            return response.Models.Count > 0;
        }

        public async Task<bool> SaveThemeAsync(string email, string theme)
        {
            var response = await _supabase
                .From<User>()
                .Where(u => u.Email == email)
                .Set(u => u.Theme, theme)
                .Update();
            return response.Models.Count > 0;
        }

        public async Task<string?> GetThemeAsync(string email)
        {
            var response = await _supabase
                .From<User>()
                .Where(u => u.Email == email)
                .Get();
            return response.Models.FirstOrDefault()?.Theme;
        }

        public async Task<User?> GetUserProfileAsync(string email)
        {
            var response = await _supabase
                .From<User>()
                .Where(u => u.Email == email)
                .Get();
            return response.Models.FirstOrDefault();
        }

        public async Task<bool> UpdateUserNameAsync(string email, string name)
        {
            var cleanedName = CleanSingleLineText(CleanForDatabase(name), 80);
            if (string.IsNullOrWhiteSpace(cleanedName))
                return false;

            var result = await _supabase
                .From<User>()
                .Where(u => u.Email == email)
                .Set(u => u.Name, cleanedName)
                .Update();
            return result.Models.Count > 0;
        }


        public async Task<AiModelPreference?> GetActiveAiModelPreferenceAsync(string email)
        {
            var cleanedEmail = CleanForDatabase(email);
            if (string.IsNullOrWhiteSpace(cleanedEmail))
                return null;

            try
            {
                // Do not combine conditions inside the Supabase expression here.
                // The PostgREST expression parser can throw a NullReferenceException
                // for boolean expressions such as: k => k.Email == email && k.IsActive.
                // We query by email only, then safely filter active records in C#.
                var response = await _supabase
                    .From<UserApiKey>()
                    .Where(k => k.Email == cleanedEmail)
                    .Get();

                var active = response?.Models?
                    .Where(k => k != null && k.IsActive)
                    .OrderByDescending(k => k.UpdatedAt == default ? DateTime.MinValue : k.UpdatedAt)
                    .FirstOrDefault();

                if (active == null)
                    return null;

                var model = NormalizeAiModel(active.Model);

                return new AiModelPreference
                {
                    Model = model,
                    ApiKey = CleanApiKey(active.ApiKey),
                    IsActive = active.IsActive
                };
            }
            catch (Exception ex)
            {
                // The profile page should never crash because an AI preference has not
                // been created yet or because the optional user_api_keys table is not ready.
                // In those cases the app falls back to Gemini.
                _logger.LogError(ex, "Failed to load active AI model preference for {Email}. Falling back to Gemini.", cleanedEmail);
                return null;
            }
        }

        public async Task<AiModelPreference?> GetSavedAiModelPreferenceAsync(string email, string model)
        {
            var cleanedEmail = CleanForDatabase(email);
            var cleanedModel = NormalizeAiModel(model);
            if (string.IsNullOrWhiteSpace(cleanedEmail) || string.IsNullOrWhiteSpace(cleanedModel))
                return null;

            try
            {
                var response = await _supabase
                    .From<UserApiKey>()
                    .Where(k => k.Email == cleanedEmail)
                    .Get();

                var saved = response?.Models?
                    .Where(k => k != null && string.Equals(NormalizeAiModel(k.Model), cleanedModel, StringComparison.OrdinalIgnoreCase))
                    .OrderByDescending(k => k.UpdatedAt == default ? DateTime.MinValue : k.UpdatedAt)
                    .FirstOrDefault();

                if (saved == null)
                    return null;

                return new AiModelPreference
                {
                    Model = NormalizeAiModel(saved.Model),
                    ApiKey = CleanApiKey(saved.ApiKey),
                    IsActive = saved.IsActive
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to load saved AI model preference for {Email} and {Model}", cleanedEmail, cleanedModel);
                return null;
            }
        }

        public async Task<bool> SaveAiModelPreferenceAsync(string email, string model, string? apiKey)
        {
            var cleanedEmail = CleanForDatabase(email);
            var cleanedModel = NormalizeAiModel(model);
            var cleanedKey = CleanApiKey(apiKey);

            if (string.IsNullOrWhiteSpace(cleanedEmail) || string.IsNullOrWhiteSpace(cleanedModel))
                return false;

            UserApiKey? existing = null;
            try
            {
                // Same reason as above: query by email only, then filter in C#.
                var existingResponse = await _supabase
                    .From<UserApiKey>()
                    .Where(k => k.Email == cleanedEmail)
                    .Get();

                existing = existingResponse?.Models?
                    .FirstOrDefault(k => string.Equals(NormalizeAiModel(k.Model), cleanedModel, StringComparison.OrdinalIgnoreCase));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to check saved AI model preference for {Email}", cleanedEmail);
                return false;
            }

            // If the user already saved a key for this model, allow switching back without retyping it.
            if (string.IsNullOrWhiteSpace(cleanedKey) && existing != null)
                cleanedKey = CleanApiKey(existing.ApiKey);

            // Gemini can still use the environment key; Supabase column is NOT NULL, so store a safe marker.
            if (cleanedModel == "gemini" && string.IsNullOrWhiteSpace(cleanedKey))
                cleanedKey = "ENVIRONMENT_DEFAULT";

            // Groq GPT-OSS requires a key at least once because it is not read from Gemini settings.
            if (cleanedModel.StartsWith("openai/gpt-oss", StringComparison.OrdinalIgnoreCase) && string.IsNullOrWhiteSpace(cleanedKey))
                return false;

            try
            {
                await _supabase
                    .From<UserApiKey>()
                    .Where(k => k.Email == cleanedEmail)
                    .Set(k => k.IsActive, false)
                    .Set(k => k.UpdatedAt, DateTime.Now)
                    .Update();

                if (existing != null)
                {
                    var updateQuery = _supabase.From<UserApiKey>();

                    if (!string.IsNullOrWhiteSpace(existing.Id))
                    {
                        await updateQuery
                            .Where(k => k.Id == existing.Id)
                            .Set(k => k.ApiKey, cleanedKey)
                            .Set(k => k.IsActive, true)
                            .Set(k => k.UpdatedAt, DateTime.Now)
                            .Update();
                    }
                    else
                    {
                        // Some Supabase responses may not hydrate the UUID id.
                        // In that case, update using simple chained filters instead of inserting
                        // a duplicate row that would violate UNIQUE(email, model).
                        await updateQuery
                            .Where(k => k.Email == cleanedEmail)
                            .Where(k => k.Model == existing.Model)
                            .Set(k => k.ApiKey, cleanedKey)
                            .Set(k => k.IsActive, true)
                            .Set(k => k.UpdatedAt, DateTime.Now)
                            .Update();
                    }
                }
                else
                {
                    var record = new UserApiKey
                    {
                        Email = cleanedEmail,
                        Model = cleanedModel,
                        ApiKey = cleanedKey,
                        IsActive = true,
                        CreatedAt = DateTime.Now,
                        UpdatedAt = DateTime.Now
                    };

                    await _supabase.From<UserApiKey>().Insert(record);
                }

                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to save AI model preference for {Email}", cleanedEmail);
                return false;
            }
        }

        public async Task<bool> SaveEmailAsync(string email, CancellationToken ct = default)
        {
            try
            {
                var user = new User { Email = email };
                await _supabase.From<User>().Upsert(user);
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to save email {Email} to Supabase", email);
                return false;
            }
        }

        public async Task SaveDocumentAsync(string email, string extractedText, DocumentMetadata metadata)
        {
            var record = new DocumentHistory
            {
                Email         = CleanForDatabase(email),
                ExtractedText = CleanForDatabase(extractedText),
                Metadata      = CleanForDatabase(JsonSerializer.Serialize(metadata)),
                IsHiddenFromUser = false,
                CreatedAt     = DateTime.Now
            };
            await _supabase.From<DocumentHistory>().Insert(record);
        }

        public async Task<List<DocumentHistory>> GetRecentDocumentsAsync(string email)
        {
            var response = await _supabase
                .From<DocumentHistory>()
                .Where(d => d.Email == email)
                .Order("created_at", Supabase.Postgrest.Constants.Ordering.Descending)
                .Limit(50)
                .Get();

            return response.Models
                .Where(d => d != null && !d.IsHiddenFromUser)
                .Take(20)
                .ToList();
        }

        public async Task<bool> HideDocumentHistoryAsync(string id, string email)
        {
            var cleanedId = CleanSingleLineText(id, 80);
            var cleanedEmail = CleanForDatabase(email);
            if (string.IsNullOrWhiteSpace(cleanedId) || string.IsNullOrWhiteSpace(cleanedEmail))
                return false;

            try
            {
                var existing = await _supabase
                    .From<DocumentHistory>()
                    .Where(d => d.Id == cleanedId)
                    .Get();

                var item = existing.Models.FirstOrDefault();
                if (item == null || !string.Equals(item.Email, cleanedEmail, StringComparison.OrdinalIgnoreCase))
                    return false;

                var result = await _supabase
                    .From<DocumentHistory>()
                    .Where(d => d.Id == cleanedId)
                    .Set(d => d.IsHiddenFromUser, true)
                    .Set(d => d.HiddenAt, DateTime.Now)
                    .Update();

                return result.Models.Count > 0;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to hide document history item {HistoryId} for {Email}", cleanedId, cleanedEmail);
                return false;
            }
        }

        public async Task SaveChatResponseAsync(string email, string response)
        {
            var record = new HistoryOfChat
            {
                Email     = CleanForDatabase(email),
                Response  = CleanForDatabase(ConvertHtmlToFriendlyText(response)),
                IsHiddenFromUser = false,
                HiddenAt = null,
                CreatedAt = DateTime.Now
            };
            await _supabase.From<HistoryOfChat>().Insert(record);
        }

        public async Task SaveFeedbackAsync(string email, AnalyzeDocumentResponse result)
        {
            var record = new ChatFeedbackHistory
            {
                Email             = CleanForDatabase(email),
                Response          = CleanForDatabase(result.Summary),
                ScoreOverall      = result.Scores?.OverallScore,
                ScoreRisk         = result.Scores?.RiskScore,
                ScoreCompleteness = result.Scores?.CompletenessScore,
                RedFlags          = result.RedFlags != null
                                        ? CleanForDatabase(JsonSerializer.Serialize(result.RedFlags))
                                        : null,
                Corrections = result.Corrections != null
                                  ? CleanForDatabase(string.Join("; ", result.Corrections))
                                  : null,
                Grade      = CleanForDatabase(result.Grade),
                Confidence = (decimal?)result.ConfidenceScore,
                IsHiddenFromUser = false,
                HiddenAt = null,
                CreatedAt  = DateTime.Now
            };
            await _supabase.From<ChatFeedbackHistory>().Insert(record);
        }

        public async Task<List<HistoryOfChat>> GetChatHistoryAsync(string email)
        {
            var response = await _supabase
                .From<HistoryOfChat>()
                .Where(h => h.Email == email)
                .Order("created_at", Supabase.Postgrest.Constants.Ordering.Descending)
                .Limit(50)
                .Get();
            return response.Models.Where(h => h != null && !h.IsHiddenFromUser).ToList();
        }

        public async Task<bool> UpdateChatResponseAsync(string id, string email, string response)
        {
            var result = await _supabase
                .From<HistoryOfChat>()
                .Where(h => h.Id == id && h.Email == email)
                .Set(h => h.Response, CleanForDatabase(ConvertHtmlToFriendlyText(response)))
                .Update();
            return result.Models.Count > 0;
        }

        public async Task<bool> DeleteChatResponseAsync(string id, string email)
        {
            var cleanedId = CleanSingleLineText(id, 80);
            var cleanedEmail = CleanForDatabase(email);
            if (string.IsNullOrWhiteSpace(cleanedId) || string.IsNullOrWhiteSpace(cleanedEmail))
                return false;

            try
            {
                var existing = await _supabase
                    .From<HistoryOfChat>()
                    .Where(h => h.Id == cleanedId)
                    .Get();
                var item = existing.Models.FirstOrDefault();
                if (item == null || !string.Equals(item.Email, cleanedEmail, StringComparison.OrdinalIgnoreCase))
                    return false;

                var result = await _supabase
                    .From<HistoryOfChat>()
                    .Where(h => h.Id == cleanedId)
                    .Set(h => h.IsHiddenFromUser, true)
                    .Set(h => h.HiddenAt, DateTime.Now)
                    .Update();
                return result.Models.Count > 0;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to hide chat history item {HistoryId} for {Email}", cleanedId, cleanedEmail);
                return false;
            }
        }

        public async Task<List<ChatFeedbackHistory>> GetFeedbackHistoryAsync(string email)
        {
            var response = await _supabase
                .From<ChatFeedbackHistory>()
                .Where(h => h.Email == email)
                .Order("created_at", Supabase.Postgrest.Constants.Ordering.Descending)
                .Limit(50)
                .Get();
            return response.Models.Where(h => h != null && !h.IsHiddenFromUser).ToList();
        }

        public async Task<bool> UpdateFeedbackResponseAsync(string id, string email, string? response, string? grade, string? corrections)
        {
            var query = _supabase
                .From<ChatFeedbackHistory>()
                .Where(h => h.Id == id && h.Email == email);

            if (response    != null) query = query.Set(h => h.Response,    CleanForDatabase(response));
            if (grade       != null) query = query.Set(h => h.Grade,       CleanForDatabase(grade));
            if (corrections != null) query = query.Set(h => h.Corrections, CleanForDatabase(corrections));

            var result = await query.Update();
            return result.Models.Count > 0;
        }

        public async Task<bool> DeleteFeedbackResponseAsync(string id, string email)
        {
            var cleanedId = CleanSingleLineText(id, 80);
            var cleanedEmail = CleanForDatabase(email);
            if (string.IsNullOrWhiteSpace(cleanedId) || string.IsNullOrWhiteSpace(cleanedEmail))
                return false;

            try
            {
                var existing = await _supabase
                    .From<ChatFeedbackHistory>()
                    .Where(h => h.Id == cleanedId)
                    .Get();
                var item = existing.Models.FirstOrDefault();
                if (item == null || !string.Equals(item.Email, cleanedEmail, StringComparison.OrdinalIgnoreCase))
                    return false;

                var result = await _supabase
                    .From<ChatFeedbackHistory>()
                    .Where(h => h.Id == cleanedId)
                    .Set(h => h.IsHiddenFromUser, true)
                    .Set(h => h.HiddenAt, DateTime.Now)
                    .Update();
                return result.Models.Count > 0;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to hide feedback history item {HistoryId} for {Email}", cleanedId, cleanedEmail);
                return false;
            }
        }

        // ── Shared text helpers (use pre-compiled Regex fields) ──────────────────


        /// <summary>
        /// Removes characters that PostgreSQL text/json fields cannot store, especially hidden PDF null characters (\u0000).
        /// Keeps normal new lines and tabs so extracted text remains readable.
        /// </summary>
        internal static string CleanForDatabase(string? value)
        {
            if (string.IsNullOrEmpty(value))
                return string.Empty;

            // JSON serialisation can turn a null character into the literal escape text "\\u0000".
            // Supabase/Postgres still rejects that sequence when a JSON/text field is inserted.
            value = value.Replace("\\u0000", string.Empty, StringComparison.OrdinalIgnoreCase);

            var buffer = new System.Text.StringBuilder(value.Length);

            foreach (var ch in value)
            {
                // PostgreSQL/Supabase text columns reject the null character.
                if (ch == '\0')
                    continue;

                // Remove unsafe control characters, but keep readable whitespace.
                if (char.IsControl(ch) && ch != '\n' && ch != '\r' && ch != '\t')
                    continue;

                buffer.Append(ch);
            }

            return buffer.ToString();
        }

        /// <summary>Strips HTML tags and normalises whitespace. Uses pre-compiled patterns.</summary>
        internal static string ConvertHtmlToFriendlyText(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return string.Empty;

            var text = WebUtility.HtmlDecode(CleanForDatabase(value));
            text = _rBlockTags.Replace(text, "\n");
            text = _rLiTag.Replace(text, "• ");
            text = _rBlockClose.Replace(text, "\n");
            text = _rAnyTag.Replace(text, " ");
            text = _rHorizontalWs.Replace(text, " ");
            text = _rMultiNewline.Replace(text, "\n\n");
            return text.Trim();
        }

        /// <summary>Collapses to a single line and enforces a character limit.</summary>
        internal static string CleanSingleLineText(string? value, int maxLength)
        {
            var text = ConvertHtmlToFriendlyText(value)
                .Replace("\r", " ")
                .Replace("\n", " ")
                .Trim();

            text = _rMultiSpace.Replace(text, " ");
            return text.Length <= maxLength ? text : text[..maxLength].TrimEnd();
        }

        internal static string CleanApiKey(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return string.Empty;

            var key = CleanForDatabase(value)
                .Replace("\r", " ")
                .Replace("\n", " ")
                .Trim();

            key = _rMultiSpace.Replace(key, " ").Trim();

            // Users sometimes paste the key as "Bearer gsk_..." from API examples.
            // The AuthorizationHeader already adds "Bearer", so storing that prefix
            // causes Groq to reject an otherwise valid key.
            if (key.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
                key = key[7..].Trim();

            key = key.Trim('\'', '"');

            // Keep the whole key unless it is clearly unreasonable.
            return key.Length <= 800 ? key : key[..800].TrimEnd();
        }

        internal static string NormalizeAiModel(string? model)
        {
            var value = CleanSingleLineText(model, 80).ToLowerInvariant();
            return value switch
            {
                "groq" => "openai/gpt-oss-120b",
                "groq gpt oss" => "openai/gpt-oss-120b",
                "groq gpt-oss" => "openai/gpt-oss-120b",
                "gpt-oss" => "openai/gpt-oss-120b",
                "gpt-oss-120b" => "openai/gpt-oss-120b",
                "openai/gpt-oss-120b" => "openai/gpt-oss-120b",
                "gemini" => "gemini",
                _ => "gemini"
            };
        }

        /// <summary>Deserialises document metadata. Uses the cached JsonSerializerOptions instance.</summary>
        internal static DocumentMetadata? ParseMetadata(string? metadataJson)
        {
            if (string.IsNullOrWhiteSpace(metadataJson))
                return null;

            try
            {
                return JsonSerializer.Deserialize<DocumentMetadata>(metadataJson, _jsonOptions);
            }
            catch
            {
                return null;
            }
        }
    }
}
