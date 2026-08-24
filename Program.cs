using Microsoft.AspNetCore.ResponseCompression;
using RicohAiDocumentPortal.Models;
using RicohAiDocumentPortal.Services;
using Supabase;
using System.IO.Compression;

var builder = WebApplication.CreateBuilder(args);

// ── MVC / Razor Pages ────────────────────────────────────────────────────────
builder.Services.AddRazorPages()
    // Remove RazorRuntimeCompilation in production — it adds overhead and file-system watches.
    // Enable it only in development below.
    .AddSessionStateTempDataProvider();

if (builder.Environment.IsDevelopment())
{
    builder.Services.AddRazorPages().AddRazorRuntimeCompilation();
}

// ── Gemini settings ──────────────────────────────────────────────────────────
builder.Services.Configure<GeminiSettings>(
    builder.Configuration.GetSection("GeminiSettings"));

// ── Response compression ─────────────────────────────────────────────────────
builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = true;
    options.Providers.Add<BrotliCompressionProvider>();
    options.Providers.Add<GzipCompressionProvider>();
});

builder.Services.Configure<BrotliCompressionProviderOptions>(options =>
{
    options.Level = CompressionLevel.Fastest;
});

builder.Services.Configure<GzipCompressionProviderOptions>(options =>
{
    options.Level = CompressionLevel.SmallestSize;
});

// ── Caching ──────────────────────────────────────────────────────────────────
builder.Services.AddMemoryCache();
builder.Services.AddDistributedMemoryCache();
builder.Services.AddOutputCache(options =>
{
    // Cache static-ish pages for a short window. Authenticated pages are excluded by default
    // because they vary per-user; apply [OutputCache] attributes explicitly where safe.
    options.AddBasePolicy(policy => policy.Expire(TimeSpan.FromSeconds(30)));
});

// ── Session ──────────────────────────────────────────────────────────────────
builder.Services.AddSession(options =>
{
    options.Cookie.HttpOnly  = true;
    options.Cookie.IsEssential = true;
    options.Cookie.SameSite  = SameSiteMode.Lax;
    options.IdleTimeout      = TimeSpan.FromHours(8);
});

builder.Services.AddHttpContextAccessor();
builder.Services.AddHttpClient("Groq", client =>
{
    client.BaseAddress = new Uri("https://api.groq.com/openai/v1/");
    client.Timeout = TimeSpan.FromSeconds(90);
});

// ── Application services ─────────────────────────────────────────────────────
// Scoped: created once per HTTP request, which is correct for these services.
builder.Services.AddScoped<IDocumentAnalysisService, DocumentAnalysisService>();
builder.Services.AddScoped<IDocumentChatService, DocumentChatService>();
builder.Services.AddScoped<IUserService, UserService>();
builder.Services.AddScoped<DocuWareUploadService>();

// ── Supabase (Singleton — one connection per process) ────────────────────────
var supabaseUrl = builder.Configuration["Supabase:Url"]
    ?? throw new InvalidOperationException("Supabase:Url is not configured.");
var supabaseKey = builder.Configuration["Supabase:Key"]
    ?? throw new InvalidOperationException("Supabase:Key is not configured.");

builder.Services.AddSingleton(_ =>
    new Client(supabaseUrl, supabaseKey, new SupabaseOptions
    {
        AutoConnectRealtime = false,
        AutoRefreshToken    = true
    })
);

// ── Build ────────────────────────────────────────────────────────────────────
var app = builder.Build();

var supabase = app.Services.GetRequiredService<Client>();
await supabase.InitializeAsync();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseResponseCompression();

// Static files: serve with aggressive caching headers for fingerprinted assets.
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = ctx =>
    {
        // Cache versioned assets (e.g. ?v=xxx) for 1 year; others for 1 hour.
        var query = ctx.Context.Request.QueryString.Value;
        var maxAge = (!string.IsNullOrEmpty(query) && query.Contains('v'))
            ? TimeSpan.FromDays(365)
            : TimeSpan.FromHours(1);

        ctx.Context.Response.Headers.CacheControl =
            $"public, max-age={(int)maxAge.TotalSeconds}";
    }
});

app.UseRouting();
app.UseOutputCache();
app.UseSession();
app.UseAuthorization();

app.MapGet("/", async context =>
{
    await context.Session.LoadAsync();
    var isAuthenticated = context.Session.GetString("IsAuthenticated");
    context.Response.Redirect(isAuthenticated == "true" ? "/Home" : "/Account/Printer");
});

app.MapRazorPages();
app.Run();
