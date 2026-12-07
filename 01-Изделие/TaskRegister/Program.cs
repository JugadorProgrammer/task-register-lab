using TaskRegister;

var builder = WebApplication.CreateBuilder(args);
var port = builder.Configuration.GetValue("TaskRegister:Port", 8080);
var databasePath = builder.Configuration["TaskRegister:DatabasePath"]
    ?? Path.Combine("data", "tasks.db");

builder.WebHost.ConfigureKestrel(options =>
{
    options.ListenLocalhost(port);
    options.AddServerHeader = false;
    options.Limits.MaxRequestBodySize = 4096;
});
builder.Services.AddProblemDetails();
var store = new TaskStore(databasePath);

var app = builder.Build();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.Use(async (context, next) =>
{
    context.Response.Headers.CacheControl = "no-store";
    context.Response.Headers.XContentTypeOptions = "nosniff";
    await next(context);
});

app.MapGet("/health", () => TypedResults.Ok(new { status = "ok" }));
app.MapGet("/tasks", () => TypedResults.Ok(store.List()));
app.MapGet("/tasks/{id:guid}", IResult (Guid id) =>
{
    var task = store.Get(id);
    return task is null ? TypedResults.NotFound() : TypedResults.Ok(task);
});
app.MapPost("/tasks", IResult (CreateTask input) =>
{
    var title = input.Title?.Trim();
    if (string.IsNullOrEmpty(title) || title.EnumerateRunes().Count() > TaskStore.MaxTitleLength)
    {
        return TypedResults.ValidationProblem(new Dictionary<string, string[]>
        {
            ["title"] = ["Укажите название длиной от 1 до 120 символов."]
        });
    }

    var task = store.Create(title);
    return task is null
        ? TypedResults.Conflict(new { error = "Достигнут лимит в 1000 задач." })
        : TypedResults.Created($"/tasks/{task.Id:D}", task);
});
app.MapPut("/tasks/{id:guid}/completion", IResult (Guid id) =>
{
    var task = store.Complete(id);
    return task is null ? TypedResults.NotFound() : TypedResults.Ok(task);
});

await app.RunAsync();

internal sealed record CreateTask(string? Title);
