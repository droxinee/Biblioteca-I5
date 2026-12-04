using Microsoft.EntityFrameworkCore;
using Biblioteca.Data;
using Biblioteca.Api;
using Scalar.AspNetCore;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.AI;
using OllamaSharp;
using Microsoft.Extensions.ML;
using Biblioteca.Models;
using Microsoft.Extensions.ML;
using Biblioteca.Models;
using Biblioteca.Services;

var builder = WebApplication.CreateBuilder(args);
var connectionString = builder.Configuration.GetConnectionString("LibraryContext") ?? throw new InvalidOperationException("Connection string 'LibraryContext' not found.");

builder.Services.AddDbContext<LibraryContext>(options => options.UseSqlServer(connectionString));
builder.Services.AddOpenApi();

// Add services to the container.
builder.Services.AddControllersWithViews();
builder.Services.AddValidation();

IChatClient chat = new OllamaApiClient(new Uri("http://localhost:11434"), "llama3.2");
builder.Services.AddChatClient(chat);

builder.Services
    .AddPredictionEnginePool<BookRating, BookRatingPrediction>()
    .FromFile(
        modelName: "BookRecommender",
        filePath: "MLModels/BookRecommender.zip",
        watchForChanges: true);
builder.Services.AddPredictionEnginePool<BookText, GenrePrediction>()
    .FromFile(modelName: "GenreClassifier",
              filePath: "MLModels/GenreClassifier.zip",
              watchForChanges: true);

builder.Services.AddScoped<Biblioteca.Services.RecommenderTrainer>();

var app = builder.Build();

app.MapLibraryApi();
app.MapPost("/api/v2/books/{id:int}/pitch", async (int id, LibraryContext db, IChatClient ai) =>
{
    var b = await db.Book.Include(x => x.Author).Include(x => x.Genre)
        .FirstOrDefaultAsync(x => x.ID == id);
    if (b is null) return Results.NotFound();

    List<ChatMessage> messages =
    [
        new(ChatRole.System, "Ești bibliotecar. Răspunde în română, în cel mult 2 propoziții."),
        new(ChatRole.User, $"Recomandă „{b.Title}” de {b.Author?.FullName} " +
            $"({b.Genre?.Name}). Descriere: {b.Description}")
    ];
    ChatResponse r = await ai.GetResponseAsync(messages);
    return Results.Ok(new { b.Title, Pitch = r.Text });
});

app.MapGet("/api/v2/ask", async (string q, IChatClient ai) =>
    (await ai.GetResponseAsync(q)).Text);
app.MapGet("/api/v2/readers/{id:int}/recommendations",
    async (int id, int? top, LibraryContext db,
           PredictionEnginePool<BookRating, BookRatingPrediction> pool) =>
    {
        var n = Math.Clamp(top ?? 5, 1, 20);

        var rated = await db.Rating.Where(r => r.ReaderId == id)
                                   .Select(r => r.BookID).ToListAsync();
        var candidates = await db.Book.AsNoTracking()
            .Where(b => !rated.Contains(b.ID))
            .Select(b => new { b.ID, b.Title }).ToListAsync();

        var recs = candidates
            .Select(b => new RecommendationDto(b.ID, b.Title,
                pool.Predict("BookRecommender",
                    new BookRating { UserId = id, BookId = b.ID }).Score, false))
            .Where(r => !float.IsNaN(r.Score))
            .OrderByDescending(r => r.Score)
            .Take(n).ToList();

        if (recs.Count == 0) // cold start: cititor nou fără evaluări
        {
            // R1: cărțile cu cele mai multe evaluări
            // recs = await db.Book.AsNoTracking()
            //     .Select(b => new { b.ID, b.Title, Count = db.Rating.Count(r => r.BookID == b.ID) })
            //     .OrderByDescending(x => x.Count)
            //     .Take(n)
            //     .Select(x => new RecommendationDto(x.ID, x.Title, x.Count, true))
            //     .ToListAsync();

            // R2: cea mai mare medie a notelor, fără prag
            // recs = await db.Book.AsNoTracking()
            //     .Where(b => db.Rating.Any(r => r.BookID == b.ID))
            //     .Select(b => new { b.ID, b.Title, Avg = db.Rating.Where(r => r.BookID == b.ID).Average(r => r.Stars) })
            //     .OrderByDescending(x => x.Avg)
            //     .Take(n)
            //     .Select(x => new RecommendationDto(x.ID, x.Title, (float)x.Avg, true))
            //     .ToListAsync();

            // R3: cea mai mare medie, cu minimum N evaluări (ex: N = 5)
            int minRatings = 5;
            recs = await db.Book.AsNoTracking()
                .Where(b => db.Rating.Count(r => r.BookID == b.ID) >= minRatings)
                .Select(b => new { b.ID, b.Title, Avg = db.Rating.Where(r => r.BookID == b.ID).Average(r => r.Stars) })
                .OrderByDescending(x => x.Avg)
                .Take(n)
                .Select(x => new RecommendationDto(x.ID, x.Title, (float)x.Avg, true))
                .ToListAsync();
        }

        return TypedResults.Ok(recs);
    })
.WithTags("Recomandări");

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<LibraryContext>();
    db.Database.Migrate();
    LibrarySeed.Seed(db);
}

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "start",
    pattern: "start",
    defaults: new { controller = "Home", action = "Index" });

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();