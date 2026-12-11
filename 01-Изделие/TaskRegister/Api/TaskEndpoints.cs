using TaskRegister.Application;

namespace TaskRegister.Api;

internal static class TaskEndpoints
{
    public static void MapTaskEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/health", () => TypedResults.Ok(new { status = "ok" }));

        var tasks = endpoints.MapGroup("/tasks");
        tasks.MapGet("", (TaskService service) => TypedResults.Ok(service.List()));
        tasks.MapGet("/{id:guid}", Get);
        tasks.MapPost("", Create);
        tasks.MapPut("/{id:guid}/completion", Complete);
    }

    private static IResult Get(Guid id, TaskService service)
    {
        var task = service.Get(id);
        return task is null ? TypedResults.NotFound() : TypedResults.Ok(task);
    }

    private static IResult Create(CreateTaskRequest request, TaskService service) =>
        service.Create(request.Title) switch
        {
            CreateTaskResult.InvalidTitle => TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["title"] = [$"Укажите название длиной от 1 до {TaskService.MaxTitleLength} символов."]
            }),
            CreateTaskResult.CapacityReached => TypedResults.Conflict(new
            {
                error = $"Достигнут лимит в {TaskService.Capacity} задач."
            }),
            CreateTaskResult.Created result => TypedResults.Created($"/tasks/{result.Task.Id:D}", result.Task),
            _ => throw new InvalidOperationException("Неизвестный результат создания задачи.")
        };

    private static IResult Complete(Guid id, TaskService service)
    {
        var task = service.Complete(id);
        return task is null ? TypedResults.NotFound() : TypedResults.Ok(task);
    }

    private sealed record CreateTaskRequest(string? Title);
}
