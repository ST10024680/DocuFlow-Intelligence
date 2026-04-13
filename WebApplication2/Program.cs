var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddRazorPages();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}
app.UseHttpsRedirection();
app.UseStaticFiles();   // MOVE IT HERE

app.UseRouting();



app.UseAuthorization();

app.MapGet("/", () => Results.Redirect("/auth/Printer"));

app.MapRazorPages();

app.Run();