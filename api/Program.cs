using System.Security.Cryptography;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.FileProviders;

var builder = WebApplication.CreateBuilder(args);
var settings = InviteSettings.Load(builder.Configuration);
if (settings is null && !builder.Environment.IsDevelopment())
    throw new InvalidOperationException("SQL, SMTP, davet kodu ve yayın adresi yapılandırılmalı.");

builder.WebHost.UseUrls("http://127.0.0.1:5080");
builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = 4096);
builder.Services.AddProblemDetails();
builder.Services.AddCors(options => options.AddDefaultPolicy(policy =>
{
    if (settings is not null)
        policy.WithOrigins(settings.FrontendOrigin).WithMethods("PUT")
            .WithHeaders("Content-Type", "Authorization");
}));
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = 429;
    options.AddFixedWindowLimiter("writes", limiter =>
    {
        limiter.PermitLimit = 60;
        limiter.Window = TimeSpan.FromMinutes(1);
        limiter.QueueLimit = 0;
    });
});

if (settings is not null)
{
    builder.Services.AddSingleton(settings);
    builder.Services.AddSingleton<InviteStore>();
    builder.Services.AddHostedService<MailWorker>();
}

var app = builder.Build();
app.UseExceptionHandler();
if (app.Environment.IsDevelopment())
{
    var docs = Path.GetFullPath(Path.Combine(app.Environment.ContentRootPath, "..", "docs"));
    if (Directory.Exists(docs))
    {
        using var files = new PhysicalFileProvider(docs);
        app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = files });
        app.UseStaticFiles(new StaticFileOptions { FileProvider = files });
        await RunAsync();
        return;
    }
}
await RunAsync();

async Task RunAsync()
{
    app.UseCors();
    app.UseRateLimiter();
    var invitation = app.MapGroup("/api/invitation").RequireRateLimiting("writes");
    invitation.AddEndpointFilter(async (context, next) =>
    {
        context.HttpContext.Response.Headers.CacheControl = "no-store";
        if (settings is null) return Results.StatusCode(503);
        var header = context.HttpContext.Request.Headers.Authorization.ToString();
        if (!header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ||
            !InviteSettings.TryHashToken(header[7..], out var hash) ||
            !CryptographicOperations.FixedTimeEquals(hash, settings.TokenHash))
            return Results.Unauthorized();
        return await next(context);
    });

    invitation.MapPut("/response", async (ReplyRequest request, HttpContext context, CancellationToken ct) =>
    {
        if (request.Answer is not ("yes" or "later")) return Results.BadRequest();
        var store = context.RequestServices.GetRequiredService<InviteStore>();
        return ToResult(await store.SaveAsync(request.Answer == "yes", null, ct));
    });

    invitation.MapPut("/meeting", async (MeetingRequest request, HttpContext context, CancellationToken ct) =>
    {
        if (request.MeetingAt is null) return Results.BadRequest();
        var store = context.RequestServices.GetRequiredService<InviteStore>();
        return ToResult(await store.SaveAsync(true, request.MeetingAt, ct));
    });

    await app.RunAsync();
}

static IResult ToResult(SaveResult result) => result.Status switch
{
    0 => Results.Ok(new { result.MeetingAt }),
    1 => Results.Conflict(),
    2 => Results.BadRequest(),
    _ => throw new InvalidOperationException("Bilinmeyen kayıt sonucu.")
};

record ReplyRequest(string? Answer);
record MeetingRequest(DateTimeOffset? MeetingAt);
