namespace TaskRegister.Application;

internal interface ITaskRepository
{
    TaskItem[] List();
    TaskItem? Get(Guid id);
    bool TryCreate(TaskItem item, int capacity);
    TaskItem? Complete(Guid id);
}
