using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using WinformTemplateServer.Contracts;
using WinformTemplateServer.Data;
using WinformTemplateServer.Models;
using WinformTemplateServer.Requests;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.UseUrls("https://localhost:5001", "http://localhost:5000");

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
    options.SerializerOptions.DictionaryKeyPolicy = JsonNamingPolicy.CamelCase;
});

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.AllowAnyOrigin()
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddDbContext<DemoDbContext>((serviceProvider, options) =>
{
    var configuration = serviceProvider.GetRequiredService<IConfiguration>();
    var environment = serviceProvider.GetRequiredService<IHostEnvironment>();
    var databasePath = ResolveDatabasePath(configuration["Database:Path"], environment.ContentRootPath);

    options.UseSqlite($"Data Source={databasePath}");
});

var app = builder.Build();

await InitializeDatabaseAsync(app);

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors();

app.MapGet("/", () => Results.Ok(ApiResponse<string>.Ok("WinformTemplateServer is running.")));

var notes = app.MapGroup("/api/Demo/notes")
    .WithTags("Demo Notes");

notes.MapGet("", QueryNotesAsync)
    .WithName("QueryDemoNotes");
notes.MapGet("/{id:int}", GetNoteAsync)
    .WithName("GetDemoNote");
notes.MapPost("", AddNoteAsync)
    .WithName("AddDemoNote");
notes.MapPut("/{id:int}", UpdateNoteAsync)
    .WithName("UpdateDemoNote");
notes.MapDelete("/{id:int}", DeleteNoteAsync)
    .WithName("DeleteDemoNote");

app.Run();

static async Task<IResult> QueryNotesAsync(
    int? page,
    int? pageSize,
    string? keyword,
    string? sortBy,
    bool? desc,
    DemoDbContext db)
{
    var normalizedPage = Math.Max(1, page ?? 1);
    var normalizedPageSize = pageSize is > 0 ? Math.Min(pageSize.Value, 100) : 20;

    var query = db.DemoNotes.AsNoTracking();
    if (!string.IsNullOrWhiteSpace(keyword))
    {
        var pattern = $"%{keyword.Trim()}%";
        query = query.Where(note =>
            EF.Functions.Like(note.Title, pattern) ||
            EF.Functions.Like(note.Content ?? string.Empty, pattern));
    }

    var total = await query.CountAsync();
    var items = await ApplySort(query, sortBy, desc ?? false)
        .Skip((normalizedPage - 1) * normalizedPageSize)
        .Take(normalizedPageSize)
        .ToListAsync();

    return Results.Ok(ApiResponse<PagedResult<DemoNote>>.Ok(new PagedResult<DemoNote>
    {
        Items = items,
        Total = total
    }));
}

static async Task<IResult> GetNoteAsync(int id, DemoDbContext db)
{
    var note = await db.DemoNotes.AsNoTracking().FirstOrDefaultAsync(item => item.Id == id);
    if (note is null)
    {
        return Results.Ok(ApiResponse<DemoNote>.Fail("DemoNote not found.", 404));
    }

    return Results.Ok(ApiResponse<DemoNote>.Ok(note));
}

static async Task<IResult> AddNoteAsync(DemoNoteRequest request, DemoDbContext db)
{
    var validation = ValidateNoteRequest<DemoNote>(request);
    if (validation is not null)
    {
        return Results.Ok(validation);
    }

    var now = DateTime.UtcNow;
    var note = new DemoNote
    {
        Title = request.Title!.Trim(),
        Content = request.Content?.Trim() ?? string.Empty,
        Pinned = request.Pinned,
        CreateAt = now,
        UpdateAt = now
    };

    db.DemoNotes.Add(note);
    await db.SaveChangesAsync();

    return Results.Ok(ApiResponse<DemoNote>.Ok(note));
}

static async Task<IResult> UpdateNoteAsync(int id, DemoNoteRequest request, DemoDbContext db)
{
    if (request.Id.HasValue && request.Id.Value != id)
    {
        return Results.Ok(ApiResponse<bool>.Fail("Route id and body id do not match.", 400, false));
    }

    var validation = ValidateNoteRequest<bool>(request);
    if (validation is not null)
    {
        return Results.Ok(validation);
    }

    var note = await db.DemoNotes.FirstOrDefaultAsync(item => item.Id == id);
    if (note is null)
    {
        return Results.Ok(ApiResponse<bool>.Fail("DemoNote not found.", 404, false));
    }

    note.Title = request.Title!.Trim();
    note.Content = request.Content?.Trim() ?? string.Empty;
    note.Pinned = request.Pinned;
    note.UpdateAt = DateTime.UtcNow;

    await db.SaveChangesAsync();
    return Results.Ok(ApiResponse<bool>.Ok(true));
}

static async Task<IResult> DeleteNoteAsync(int id, DemoDbContext db)
{
    var note = await db.DemoNotes.FirstOrDefaultAsync(item => item.Id == id);
    if (note is null)
    {
        return Results.Ok(ApiResponse<bool>.Fail("DemoNote not found.", 404, false));
    }

    db.DemoNotes.Remove(note);
    await db.SaveChangesAsync();

    return Results.Ok(ApiResponse<bool>.Ok(true));
}

static IQueryable<DemoNote> ApplySort(IQueryable<DemoNote> query, string? sortBy, bool desc)
{
    if (string.IsNullOrWhiteSpace(sortBy))
    {
        return query
            .OrderByDescending(note => note.Pinned)
            .ThenByDescending(note => note.CreateAt)
            .ThenByDescending(note => note.Id);
    }

    return sortBy.Trim().ToLowerInvariant() switch
    {
        "id" => desc ? query.OrderByDescending(note => note.Id) : query.OrderBy(note => note.Id),
        "title" => desc ? query.OrderByDescending(note => note.Title) : query.OrderBy(note => note.Title),
        "pinned" => desc ? query.OrderByDescending(note => note.Pinned) : query.OrderBy(note => note.Pinned),
        "updateat" => desc ? query.OrderByDescending(note => note.UpdateAt) : query.OrderBy(note => note.UpdateAt),
        "createat" => desc ? query.OrderByDescending(note => note.CreateAt) : query.OrderBy(note => note.CreateAt),
        _ => desc ? query.OrderByDescending(note => note.CreateAt) : query.OrderBy(note => note.CreateAt)
    };
}

static ApiResponse<T>? ValidateNoteRequest<T>(DemoNoteRequest request)
{
    if (string.IsNullOrWhiteSpace(request.Title))
    {
        return ApiResponse<T>.Fail("Title is required.", 400);
    }

    if (request.Title.Length > 120)
    {
        return ApiResponse<T>.Fail("Title cannot exceed 120 characters.", 400);
    }

    if (request.Content is { Length: > 4000 })
    {
        return ApiResponse<T>.Fail("Content cannot exceed 4000 characters.", 400);
    }

    return null;
}

static string ResolveDatabasePath(string? configuredPath, string contentRootPath)
{
    var path = string.IsNullOrWhiteSpace(configuredPath)
        ? Path.Combine("App_Data", "demo-notes.db")
        : configuredPath;

    var resolvedPath = Path.IsPathRooted(path)
        ? path
        : Path.Combine(contentRootPath, path);

    var directory = Path.GetDirectoryName(resolvedPath);
    if (!string.IsNullOrWhiteSpace(directory))
    {
        Directory.CreateDirectory(directory);
    }

    return resolvedPath;
}

static async Task InitializeDatabaseAsync(WebApplication app)
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<DemoDbContext>();

    await db.Database.EnsureCreatedAsync();

    if (await db.DemoNotes.AnyAsync())
    {
        return;
    }

    var now = DateTime.UtcNow;
    db.DemoNotes.AddRange(
        new DemoNote
        {
            Title = "Welcome note",
            Content = "This note is seeded by WinformTemplateServer.",
            Pinned = true,
            CreateAt = now.AddMinutes(-30),
            UpdateAt = now.AddMinutes(-30)
        },
        new DemoNote
        {
            Title = "WebAPI demo",
            Content = "Use /api/Demo/notes to exercise CRUD and paging.",
            Pinned = false,
            CreateAt = now.AddMinutes(-20),
            UpdateAt = now.AddMinutes(-20)
        },
        new DemoNote
        {
            Title = "Local server SQLite",
            Content = "The backend keeps its own SQLite database file.",
            Pinned = false,
            CreateAt = now.AddMinutes(-10),
            UpdateAt = now.AddMinutes(-10)
        });

    await db.SaveChangesAsync();
}

public partial class Program;
