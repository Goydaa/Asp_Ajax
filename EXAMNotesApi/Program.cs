var builder = WebApplication.CreateBuilder(args);

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

app.UseSwagger();
app.UseSwaggerUI();

// Сайт из папки wwwroot
app.UseDefaultFiles();
app.UseStaticFiles();

// Хранилище
var notes = new Dictionary<Guid, Note>();
var locker = new object();

// GET /notes?pinned=true
app.MapGet("/notes", (bool? pinned) =>
{
    lock (locker)
    {
        IEnumerable<Note> result = notes.Values;

        if (pinned.HasValue)
            result = result.Where(n => n.IsPinned == pinned.Value);

        return Results.Ok(result.OrderBy(n => n.CreatedAt).ToList());
    }
});

// GET /notes/{id}
app.MapGet("/notes/{id:guid}", (Guid id) =>
{
    lock (locker)
    {
        return notes.TryGetValue(id, out var note)
            ? Results.Ok(note)
            : Results.NotFound();
    }
});

// POST /notes
app.MapPost("/notes", (NoteRequest request) =>
{
    var error = Validate(request);
    if (error is not null)
        return Results.BadRequest(new { error });

    var note = new Note(
        Guid.NewGuid(),
        request.Title!.Trim(),
        request.Content ?? "",
        DateTime.UtcNow,
        request.IsPinned);

    lock (locker)
        notes[note.Id] = note;

    return Results.Created($"/notes/{note.Id}", note);
});

// PUT /notes/{id}
app.MapPut("/notes/{id:guid}", (Guid id, NoteRequest request) =>
{
    var error = Validate(request);
    if (error is not null)
        return Results.BadRequest(new { error });

    lock (locker)
    {
        if (!notes.TryGetValue(id, out var existing))
            return Results.NotFound();

        var updated = existing with
        {
            Title = request.Title!.Trim(),
            Content = request.Content ?? "",
            IsPinned = request.IsPinned
        };

        notes[id] = updated;
        return Results.Ok(updated);
    }
});

// DELETE /notes/{id}
app.MapDelete("/notes/{id:guid}", (Guid id) =>
{
    lock (locker)
    {
        return notes.Remove(id)
            ? Results.NoContent()
            : Results.NotFound();
    }
});

app.Run();

// Валидация
static string? Validate(NoteRequest r)
{
    if (string.IsNullOrWhiteSpace(r.Title))
        return "Title is required and must not be empty.";

    if (r.Title.Trim().Length > 100)
        return "Title must be at most 100 characters.";

    return null;
}

// Модели
record Note(Guid Id, string Title, string Content, DateTime CreatedAt, bool IsPinned);

record NoteRequest(string? Title, string? Content, bool IsPinned = false);
