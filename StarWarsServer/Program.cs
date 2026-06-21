var builder = WebApplication.CreateBuilder(args);

builder.Services.AddCors(o => o.AddDefaultPolicy(p =>
    p.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();
app.UseCors();

// ── Папка с фильмами ──────────────────────────────────────────────────────────
// Положите .mp4 файлы в эту папку рядом с сервером.
// Имя файла должно совпадать с полем "file" в списке фильмов ниже.
// Например: C:\...\StarWarsServer\movies\anewhope.mp4
var moviesFolder = Path.Combine(AppContext.BaseDirectory, "movies");
Directory.CreateDirectory(moviesFolder); // создаст папку если нет

var films = new[]
{
    new { id=1,  title="Episode IV - A New Hope",             year=1977, director="George Lucas",    rating="PG",    score=8.6, duration="2h 1m",  file="anewhope.mp4",
          description="Luke Skywalker joins the Rebel Alliance to destroy the Death Star.",
          poster="https://upload.wikimedia.org/wikipedia/en/8/87/StarWarsMoviePoster1977.jpg" },
    new { id=2,  title="Episode V - The Empire Strikes Back", year=1980, director="Irvin Kershner",  rating="PG",    score=8.7, duration="2h 4m",  file="empirestrikes.mp4",
          description="Luke trains with Yoda while his friends are hunted by the Empire.",
          poster="https://upload.wikimedia.org/wikipedia/en/3/3f/The_Empire_Strikes_Back_%281980_film%29.jpg" },
    new { id=3,  title="Episode VI - Return of the Jedi",     year=1983, director="Richard Marquand",rating="PG",    score=8.3, duration="2h 11m", file="returnofthejedi.mp4",
          description="The Rebels strike back against the Empire in a final battle.",
          poster="https://upload.wikimedia.org/wikipedia/en/b/b2/ReturnOfTheJediPoster1983.jpg" },
    new { id=4,  title="Episode I - The Phantom Menace",      year=1999, director="George Lucas",    rating="PG",    score=6.5, duration="2h 16m", file="phantommenace.mp4",
          description="Two Jedi discover a boy who may bring balance to the Force.",
          poster="https://upload.wikimedia.org/wikipedia/en/4/40/Star_Wars_Phantom_Menace_poster.jpg" },
    new { id=5,  title="Episode II - Attack of the Clones",   year=2002, director="George Lucas",    rating="PG",    score=6.6, duration="2h 22m", file="attackofclones.mp4",
          description="Anakin Skywalkers dark destiny begins as the galaxy edges toward war.",
          poster="https://upload.wikimedia.org/wikipedia/en/3/32/Star_Wars_-_Episode_II_Attack_of_the_Clones_%28movie_poster%29.jpg" },
    new { id=6,  title="Episode III - Revenge of the Sith",   year=2005, director="George Lucas",    rating="PG-13", score=7.6, duration="2h 20m", file="revengeofsith.mp4",
          description="Anakin falls to the dark side and becomes Darth Vader.",
          poster="https://upload.wikimedia.org/wikipedia/en/9/93/Star_Wars_Episode_III_Revenge_of_the_Sith_poster.jpg" },
    new { id=7,  title="Episode VII - The Force Awakens",     year=2015, director="J.J. Abrams",     rating="PG-13", score=7.8, duration="2h 18m", file="forceawakens.mp4",
          description="A new hero rises as the First Order threatens the galaxy.",
          poster="https://upload.wikimedia.org/wikipedia/en/a/a2/Star_Wars_The_Force_Awakens_Theatrical_Poster.jpg" },
    new { id=8,  title="Episode VIII - The Last Jedi",        year=2017, director="Rian Johnson",    rating="PG-13", score=6.9, duration="2h 32m", file="lastjedi.mp4",
          description="Rey seeks truth about her past while the Resistance fights for survival.",
          poster="https://upload.wikimedia.org/wikipedia/en/thumb/5/52/Star_Wars_The_Last_Jedi.jpg/220px-Star_Wars_The_Last_Jedi.jpg" },
    new { id=9,  title="Episode IX - The Rise of Skywalker",  year=2019, director="J.J. Abrams",     rating="PG-13", score=6.4, duration="2h 21m", file="riseofskywalker.mp4",
          description="The final chapter of the Skywalker saga.",
          poster="https://upload.wikimedia.org/wikipedia/en/a/af/Star_Wars_The_Rise_of_Skywalker_poster.jpg" },
    new { id=10, title="Rogue One: A Star Wars Story",        year=2016, director="Gareth Edwards",  rating="PG-13", score=7.8, duration="2h 13m", file="rogueone.mp4",
          description="Rebels steal the Death Star plans in this prequel to Episode IV.",
          poster="https://upload.wikimedia.org/wikipedia/en/d/d4/Rogue_One%2C_A_Star_Wars_Story_poster.png" },
    new { id=11, title="Solo: A Star Wars Story",             year=2018, director="Ron Howard",      rating="PG-13", score=6.9, duration="2h 15m", file="solo.mp4",
          description="The origin story of Han Solo and the Kessel Run.",
          poster="https://upload.wikimedia.org/wikipedia/en/8/8e/Solo_A_Star_Wars_Story_poster.jpg" },
};

app.MapGet("/ping",   () => "pong");
app.MapGet("/movies", () => Results.Json(films));

app.MapGet("/movies/{id:int}", (int id) =>
{
    var f = films.FirstOrDefault(x => x.id == id);
    return f is null ? Results.NotFound() : Results.Json(f);
});

// ── Стриминг mp4 с поддержкой Range (нужен для перемотки) ────────────────────
app.MapGet("/movies/{id:int}/stream", async (int id, HttpContext ctx) =>
{
    var f = films.FirstOrDefault(x => x.id == id);
    if (f is null) { ctx.Response.StatusCode = 404; return; }

    var path = Path.Combine(moviesFolder, f.file);

    if (!File.Exists(path))
    {
        ctx.Response.StatusCode  = 404;
        ctx.Response.ContentType = "text/plain";
        await ctx.Response.WriteAsync(
            "File not found: " + f.file +
            "\nPlace your mp4 files in: " + moviesFolder);
        return;
    }

    var fi       = new FileInfo(path);
    var total    = fi.Length;
    long start   = 0;
    long end     = total - 1;

    // Поддержка Range-запросов (нужна для перемотки видео)
    var rangeHeader = ctx.Request.Headers["Range"].FirstOrDefault();
    if (rangeHeader != null && rangeHeader.StartsWith("bytes="))
    {
        var parts = rangeHeader[6..].Split('-');
        start = long.TryParse(parts[0], out var s) ? s : 0;
        end   = parts.Length > 1 && long.TryParse(parts[1], out var e) ? e : total - 1;

        ctx.Response.StatusCode = 206; // Partial Content
        ctx.Response.Headers["Content-Range"]  = "bytes " + start + "-" + end + "/" + total;
        ctx.Response.Headers["Accept-Ranges"]  = "bytes";
    }
    else
    {
        ctx.Response.StatusCode = 200;
        ctx.Response.Headers["Accept-Ranges"] = "bytes";
    }

    var length = end - start + 1;
    ctx.Response.ContentType                    = "video/mp4";
    ctx.Response.Headers["Content-Length"]      = length.ToString();
    ctx.Response.Headers["Cache-Control"]       = "no-cache";

    using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
    fs.Seek(start, SeekOrigin.Begin);

    var buf       = new byte[65536];
    long remaining = length;
    while (remaining > 0)
    {
        var read = await fs.ReadAsync(buf, 0, (int)Math.Min(buf.Length, remaining));
        if (read == 0) break;
        await ctx.Response.Body.WriteAsync(buf, 0, read);
        remaining -= read;
    }
});

// ── Скачивание ────────────────────────────────────────────────────────────────
app.MapGet("/movies/{id:int}/download", async (int id, HttpContext ctx) =>
{
    var f = films.FirstOrDefault(x => x.id == id);
    if (f is null) { ctx.Response.StatusCode = 404; return; }

    var path = Path.Combine(moviesFolder, f.file);
    if (!File.Exists(path))
    {
        ctx.Response.StatusCode  = 404;
        ctx.Response.ContentType = "text/plain";
        await ctx.Response.WriteAsync("File not found: " + f.file);
        return;
    }

    ctx.Response.ContentType = "video/mp4";
    ctx.Response.Headers["Content-Disposition"] = "attachment; filename=\"" + f.file + "\"";
    await ctx.Response.SendFileAsync(path);
});

app.Run();
