using System.Text.Json;
using StudentSyncApi;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.RateLimiting;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);
var securityDirectory = builder.Configuration["SecurityDirectory"]
    ?? Path.Combine(builder.Environment.ContentRootPath, "data", "security");
using var serverCertificate = DevelopmentCertificates.LoadOrCreate(securityDirectory);
if (args.Contains("--setup-security"))
{
    var output = Path.GetFullPath(Path.Combine(builder.Environment.ContentRootPath, "..", "..", "Resources", "Security", "auth-root.cer"));
    Directory.CreateDirectory(Path.GetDirectoryName(output)!);
    File.Copy(Path.Combine(securityDirectory, "auth-root.cer"), output, overwrite: true);
    var pin = Convert.ToBase64String(System.Security.Cryptography.SHA256.HashData(
        serverCertificate.PublicKey.ExportSubjectPublicKeyInfo()));
    var pinPath = Path.Combine(Path.GetDirectoryName(output)!, "auth-server-pin.txt");
    File.WriteAllText(pinPath, pin);
    Console.WriteLine($"Public development CA exported to: {output}");
    Console.WriteLine($"Public server SPKI pin exported to: {pinPath}");
    return;
}
builder.WebHost.UseUrls(builder.Configuration["urls"] ?? "http://127.0.0.1:5080;https://127.0.0.1:5443");
builder.WebHost.ConfigureKestrel(options => options.ConfigureHttpsDefaults(https => https.ServerCertificate = serverCertificate));
builder.Services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(securityDirectory, "token-keys")))
    .ProtectKeysWithCertificate(serverCertificate).UnprotectKeysWithAnyCertificate(serverCertificate)
    .SetApplicationName("StudentCabinet.LocalApi");
builder.Services.AddSingleton<AuthTokenService>();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = 429;
    options.AddPolicy("login", context =>
    RateLimitPartition.GetFixedWindowLimiter(context.Connection.RemoteIpAddress?.ToString() ?? "local", _ => new()
    { PermitLimit = 10, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
});
builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.PropertyNameCaseInsensitive = true);
builder.Services.AddSingleton(new SyncStore(builder.Configuration["DataDirectory"]
    ?? Path.Combine(builder.Environment.ContentRootPath, "data")));
var app = builder.Build();
app.UseRateLimiter();
app.UseMiddleware<StudentAuthorizationMiddleware>();
await app.Services.GetRequiredService<SyncStore>().InitializeAsync();

app.MapPost("/auth/login", (HttpRequest request, LoginRequest input, AuthTokenService auth) =>
{
    if (!request.IsHttps) return Results.Json(new { error = "HTTPS is required." }, statusCode: 426);
    if (input.Username?.Length > 100 || input.Password?.Length > 200) return Results.BadRequest();
    var result = auth.Login(input);
    return result is null ? Results.Unauthorized() : Results.Ok(result);
}).RequireRateLimiting("login");
app.MapGet("/auth/me", (HttpRequest request, AuthTokenService auth) =>
{
    if (!request.IsHttps) return Results.Json(new { error = "HTTPS is required." }, statusCode: 426);
    var profile = auth.Validate(AuthTokenService.GetBearer(request));
    return profile is null ? Results.Unauthorized() : Results.Ok(profile);
});
app.MapPost("/auth/logout", (HttpRequest request, AuthTokenService auth) =>
{
    if (!request.IsHttps) return Results.Json(new { error = "HTTPS is required." }, statusCode: 426);
    auth.Revoke(AuthTokenService.GetBearer(request));
    return Results.NoContent();
});

app.MapGet("/", () => Results.Ok(new
{
    service = "Student Sync API",
    endpoints = new[] { "GET /health", "GET /students", "GET /students/{id}",
        "GET /sync/operations", "POST /sync/operations" }
}));
app.MapGet("/health", () => Results.Ok(new { status = "ok", supportsEncryptedStudentCards = true }));
app.MapGet("/students", async (SyncStore store) => Results.Ok(await store.GetStudentsAsync()));
app.MapGet("/students/{id:guid}", async Task<IResult> (Guid id, SyncStore store) =>
    await store.GetStudentAsync(id) is { } student ? Results.Ok(student) : Results.NotFound());
app.MapGet("/sync/operations", async (SyncStore store) => Results.Ok(await store.GetOperationsAsync()));
app.MapPost("/sync/operations", async Task<IResult> (SyncOperation request, SyncStore store,
    ILogger<SyncStore> logger) =>
{
    if (request.OperationId == Guid.Empty || request.StudentId == Guid.Empty
        || request.EntityType != "Student" || request.Operation is not ("Insert" or "Update" or "Delete")
        || request.CreatedAtUtc == default || string.IsNullOrWhiteSpace(request.PayloadJson))
        return Results.BadRequest(new { error = "Invalid operation metadata." });

    StudentData? student;
    try { student = JsonSerializer.Deserialize<StudentData>(request.PayloadJson, SyncStore.JsonOptions); }
    catch (JsonException) { return Results.BadRequest(new { error = "PayloadJson is not a valid student." }); }
    if (student is null || student.Id != request.StudentId
        || string.IsNullOrWhiteSpace(student.FullName) || student.Group is null
        || !double.IsFinite(student.AverageScore) || student.AverageScore < 0 || student.AverageScore > 5)
        return Results.BadRequest(new { error = "Invalid student payload or mismatched StudentId." });

    try { return Results.Ok(await store.ApplyAsync(request, student)); }
    catch (OperationConflictException ex) { return Results.Conflict(new { error = ex.Message }); }
    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
    {
        logger.LogError(ex, "Could not persist operation {OperationId}", request.OperationId);
        return Results.Problem("The operation could not be saved. Retry it later.", statusCode: 503);
    }
});
await app.RunAsync();
