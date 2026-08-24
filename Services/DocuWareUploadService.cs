using DocuWare.Platform.ServerClient;
using DocuWare.Services.Http;
using DocuWare.Services.Http.Client;
using RicohAiDocumentPortal.Models;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace RicohAiDocumentPortal.Services;

public class DocuWareUploadService
{
    private const int MaxConnectionErrorsToShow = 3;

    public List<(string Id, string Name)> GetAccessibleFileCabinets(string url, string username, string password)
    {
        var conn = CreateConnection(url, username, password, out _);

        // Do not require or ask the user for an organisation.
        // Some DocuWare environments authenticate successfully but do not expose the Organisations collection
        // through this SDK login flow. In that case we return an empty list and allow manual cabinet-id entry
        // on the page instead of blocking the user.
        var organizations = conn.Organizations?.ToList() ?? new List<Organization>();
        if (!organizations.Any())
            return new List<(string Id, string Name)>();

        var cabinets = organizations
            .SelectMany(org => org.GetFileCabinetsFromFilecabinetsRelation().FileCabinet ?? new List<FileCabinet>())
            .Where(c => !c.IsBasket)
            .Select(c => (c.Id, c.Name))
            .DistinctBy(c => c.Id)
            .OrderBy(c => c.Name)
            .ToList();

        return cabinets;
    }

    public List<string> GetIndexFieldNames(string url, string username, string password, string cabinetId)
    {
        var conn = CreateConnection(url, username, password, out _);
        var cabinet = conn.GetFileCabinet(cabinetId).GetFileCabinetFromSelfRelation();
        var fields = cabinet.Fields ?? new List<FileCabinetField>();

        return fields
            .Select(f => f.DBFieldName)
            .Where(n => !string.IsNullOrWhiteSpace(n) && !IsTechnicalField(n))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(n => n)
            .ToList()!;
    }

    public async Task<int?> UploadDocumentAsync(
        string url,
        string username,
        string password,
        string cabinetId,
        string filePath,
        IReadOnlyCollection<DocuWareIndexFieldValue> indexFields)
    {
        if (!System.IO.File.Exists(filePath))
            throw new FileNotFoundException("The selected upload file could not be found.", filePath);

        var conn = CreateConnection(url, username, password, out _);
        var cabinet = conn.GetFileCabinet(cabinetId);

        var indexValues = indexFields
            .Where(f => !string.IsNullOrWhiteSpace(f.FieldName) && !string.IsNullOrWhiteSpace(f.Value))
            .Select(f => DocumentIndexField.Create(f.FieldName.Trim(), f.Value.Trim()))
            .ToArray();

        var uploadFile = new LocalFileUploadInfo(filePath);

        // DocuWare SDK upload pattern for this package:
        // EasyFileUploadExtensionsBase.EasyUploadSingleDocument(FileCabinet, IFileUploadInfo, params DocumentIndexField[])
        // The docs show that file cabinets require index data when uploading outside a basket.
        var uploadedDocument = await Task.Run(() =>
            EasyFileUploadExtensionsBase.EasyUploadSingleDocument(
                cabinet,
                uploadFile,
                indexValues
            )
        ).ConfigureAwait(false);

        return uploadedDocument?.Id;
    }

    public List<DocuWareIndexFieldValue> BuildIndexFieldsWithGuesses(IEnumerable<string> fieldNames, string fileName, string? extractedText)
    {
        var guesses = BuildGuesses(fileName, extractedText ?? string.Empty);
        var output = new List<DocuWareIndexFieldValue>();

        foreach (var field in fieldNames)
        {
            var value = guesses.FirstOrDefault(g => FieldMatches(field, g.Key)).Value ?? string.Empty;
            output.Add(new DocuWareIndexFieldValue { FieldName = field, Value = value });
        }

        return output;
    }

    private static ServiceConnection CreateConnection(string url, string username, string password, out string resolvedUrl)
    {
        if (string.IsNullOrWhiteSpace(url))
            throw new ArgumentException("DocuWare URL is required.", nameof(url));
        if (string.IsNullOrWhiteSpace(username))
            throw new ArgumentException("DocuWare username is required.", nameof(username));
        if (string.IsNullOrWhiteSpace(password))
            throw new ArgumentException("DocuWare password is required.", nameof(password));

        var errors = new List<string>();

        foreach (var candidate in BuildPlatformUrlCandidates(url))
        {
            try
            {
                var connection = ServiceConnection.Create(new Uri(candidate), username.Trim(), password);
                resolvedUrl = candidate;
                return connection;
            }
            catch (Exception ex)
            {
                errors.Add($"{candidate} -> {GetFriendlyException(ex)}");
            }
        }

        var preview = string.Join(" | ", errors.Take(MaxConnectionErrorsToShow));
        throw new InvalidOperationException("Could not connect to DocuWare. Tried the base URL and /DocuWare/Platform variants. " + preview);
    }

    private static IEnumerable<string> BuildPlatformUrlCandidates(string rawUrl)
    {
        var input = (rawUrl ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(input)) yield break;

        if (!input.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
            !input.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            input = "https://" + input;
        }

        input = input.TrimEnd('/');

        var candidates = new List<string> { input };

        var hasPlatform = input.Contains("/docuware/platform", StringComparison.OrdinalIgnoreCase);
        if (!hasPlatform)
        {
            candidates.Add(input + "/DocuWare/Platform");
            candidates.Add(input + "/docuware/platform");
        }

        // Some users paste a URL ending with /DocuWare or /docuware. Support that too.
        if (Regex.IsMatch(input, "/docuware$", RegexOptions.IgnoreCase))
        {
            candidates.Add(input + "/Platform");
            candidates.Add(input + "/platform");
        }

        foreach (var candidate in candidates.Distinct(StringComparer.OrdinalIgnoreCase))
            yield return candidate;
    }

    private static string GetFriendlyException(Exception ex)
    {
        var current = ex;
        var messages = new List<string>();
        while (current != null)
        {
            if (!string.IsNullOrWhiteSpace(current.Message))
                messages.Add(current.Message.Trim());
            current = current.InnerException;
        }
        return string.Join(" / ", messages.Distinct()).Replace("\r", " ").Replace("\n", " ");
    }

    private static Dictionary<string, string> BuildGuesses(string fileName, string text)
    {
        var safeText = text ?? string.Empty;
        var nameWithoutExt = Path.GetFileNameWithoutExtension(fileName) ?? fileName;
        var extension = Path.GetExtension(fileName).TrimStart('.').ToUpperInvariant();
        var today = DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        var email = Regex.Match(safeText, @"[A-Z0-9._%+-]+@[A-Z0-9.-]+\.[A-Z]{2,}", RegexOptions.IgnoreCase).Value;
        var invoiceMatch = Regex.Match(safeText, @"\b(?:INV|Invoice|Invoice No|Invoice Number)[:#\s-]*([A-Z0-9-]+)", RegexOptions.IgnoreCase);
        var invoice = invoiceMatch.Success && invoiceMatch.Groups.Count > 1 ? invoiceMatch.Groups[1].Value : string.Empty;
        var amount = Regex.Match(safeText, @"(?:R\s*)?\d{1,3}(?:[ ,]\d{3})*(?:\.\d{2})").Value;
        var date = Regex.Match(safeText, @"\b\d{1,2}[/-]\d{1,2}[/-]\d{2,4}\b|\b\d{4}-\d{2}-\d{2}\b").Value;

        return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["DOCUMENT_NAME"] = nameWithoutExt,
            ["DWDOCNAME"] = nameWithoutExt,
            ["TITLE"] = nameWithoutExt,
            ["NAME"] = nameWithoutExt,
            ["FILE_NAME"] = fileName,
            ["FILENAME"] = fileName,
            ["DOCUMENT_TYPE"] = string.IsNullOrWhiteSpace(extension) ? "Uploaded Document" : extension,
            ["DOCTYPE"] = string.IsNullOrWhiteSpace(extension) ? "Uploaded Document" : extension,
            ["EXTENSION"] = extension,
            ["EMAIL"] = email,
            ["INVOICE_NUMBER"] = invoice,
            ["INVOICE_NO"] = invoice,
            ["AMOUNT"] = amount,
            ["TOTAL"] = amount,
            ["DATE"] = string.IsNullOrWhiteSpace(date) ? today : date,
            ["UPLOAD_DATE"] = today,
            ["STATUS"] = "Uploaded"
        };
    }

    private static bool FieldMatches(string fieldName, string guessKey)
    {
        var field = NormalizeField(fieldName);
        var key = NormalizeField(guessKey);
        return field == key || field.Contains(key, StringComparison.OrdinalIgnoreCase) || key.Contains(field, StringComparison.OrdinalIgnoreCase);
    }

    private static string NormalizeField(string value) => Regex.Replace(value ?? string.Empty, "[^A-Za-z0-9]", string.Empty).ToUpperInvariant();

    private static bool IsTechnicalField(string? fieldName)
    {
        if (string.IsNullOrWhiteSpace(fieldName)) return true;
        var technicalFields = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "DWDOCID", "DWSTOREDATETIME", "DWSTOREDATE", "DWDOCSIZE", "DWDOCTYPE", "DWEXTENSION",
            "DWDISKNO", "DWPAGECOUNT", "DWDOCNAME", "DWSECTIONCOUNT", "DWMODDATETIME", "DWMODDATE",
            "DWVERSION", "DWFILESIZE", "DWSTATUS", "DWCREATEDATETIME", "DWCREATEDATE", "DWSYSTEMFLAGS", "DWFORMAT"
        };
        return technicalFields.Contains(fieldName);
    }
}

internal sealed class LocalFileUploadInfo : IFileUploadInfo
{
    private readonly string _filePath;
    private readonly FileInfo _fileInfo;

    public LocalFileUploadInfo(string filePath)
    {
        _filePath = filePath;
        _fileInfo = new FileInfo(filePath);
    }

    public string Name => _fileInfo.Name;

    public long Length => _fileInfo.Length;

    public DateTime LastWriteTimeUtc => _fileInfo.LastWriteTimeUtc;

    public string ContentType => GetContentType(_fileInfo.Extension);

    public Stream CreateStream() => System.IO.File.OpenRead(_filePath);

    private static string GetContentType(string extension)
    {
        return (extension ?? string.Empty).ToLowerInvariant() switch
        {
            ".pdf" => "application/pdf",
            ".doc" => "application/msword",
            ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            ".xls" => "application/vnd.ms-excel",
            ".xlsx" => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            ".ppt" => "application/vnd.ms-powerpoint",
            ".pptx" => "application/vnd.openxmlformats-officedocument.presentationml.presentation",
            ".txt" => "text/plain",
            ".csv" => "text/csv",
            ".json" => "application/json",
            ".xml" => "application/xml",
            ".png" => "image/png",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".tif" or ".tiff" => "image/tiff",
            _ => "application/octet-stream"
        };
    }
}
