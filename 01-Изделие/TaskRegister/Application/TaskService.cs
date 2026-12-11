namespace TaskRegister.Application;

internal sealed class TaskService(ITaskRepository repository)
{
    public const int MaxTitleLength = 120;
    public const int Capacity = 1000;

    public TaskItem[] List() => repository.List();

    public TaskItem? Get(Guid id) => repository.Get(id);

    public CreateTaskResult Create(string? title)
    {
        title = title?.Trim();
        if (string.IsNullOrEmpty(title) || title.EnumerateRunes().Count() > MaxTitleLength)
        {
            return new CreateTaskResult.InvalidTitle();
        }

        var task = new TaskItem(Guid.NewGuid(), title, false);
        return repository.TryCreate(task, Capacity)
            ? new CreateTaskResult.Created(task)
            : new CreateTaskResult.CapacityReached();
    }

    public TaskItem? Complete(Guid id) => repository.Complete(id);
}

internal abstract record CreateTaskResult
{
    private CreateTaskResult() { }

    internal sealed record InvalidTitle : CreateTaskResult;
    internal sealed record CapacityReached : CreateTaskResult;
    internal sealed record Created(TaskItem Task) : CreateTaskResult;
}
