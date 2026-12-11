using TaskRegister.Api;
using TaskRegister.Application;
using TaskRegister.Infrastructure;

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
builder.Services.AddSingleton(new SqliteConnectionFactory(databasePath));
builder.Services.AddSingleton<SqliteDatabaseInitializer>();
builder.Services.AddSingleton<ITaskRepository, SqliteTaskRepository>();
builder.Services.AddSingleton<TaskService>();

var app = builder.Build();
app.Services.GetRequiredService<SqliteDatabaseInitializer>().Initialize();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.Use(async (context, next) =>
{
    context.Response.Headers.CacheControl = "no-store";
    context.Response.Headers.XContentTypeOptions = "nosniff";
    await next(context);
});

app.MapTaskEndpoints();
await app.RunAsync();
