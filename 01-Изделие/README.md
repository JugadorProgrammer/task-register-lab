# Реестр задач

Хомченков Илья Максимович, М3О-108СВ-26

HTTP API на C# и ASP.NET Core. Dapper выполняет параметризованные запросы к SQLite. Данные записываются в `data/tasks.db`.

## Сборка и запуск

```sh
dotnet restore TaskRegister.sln --locked-mode
dotnet build TaskRegister.sln -c Release --no-restore
dotnet run --project TaskRegister/TaskRegister.csproj -c Release --no-build
```

Сервис принимает соединения на loopback-интерфейсе, порт 8080. При необходимости порт и путь базы можно изменить через `TaskRegister__Port` и `TaskRegister__DatabasePath`.

| Запрос | Действие |
| --- | --- |
| `GET /health` | Проверить доступность API |
| `GET /tasks` | Получить реестр |
| `GET /tasks/{id}` | Получить задачу по UUID |
| `POST /tasks` | Создать задачу с телом `{"title":"Подготовить отчёт"}` |
| `PUT /tasks/{id}/completion` | Отметить задачу выполненной |

Название содержит от 1 до 120 символов после обрезки пробельных символов. Лимит тела запроса составляет 4096 байт. Реестр хранит до 1000 задач.
