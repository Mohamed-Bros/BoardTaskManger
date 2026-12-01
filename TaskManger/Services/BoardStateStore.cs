using System.Text.Json;
using Microsoft.Data.Sqlite;
using TaskManger.Models;

namespace TaskManger.Services;

public sealed class BoardStateStore
{
    private readonly string _connectionString;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private bool _initialized;

    public BoardStateStore(IWebHostEnvironment environment)
    {
        var directory = Path.Combine(environment.ContentRootPath, "App_Data");
        Directory.CreateDirectory(directory);
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(directory, "taskflow.db")
        }.ToString();
    }

    public BoardState State { get; private set; } = new();

    public async Task InitializeAsync()
    {
        await _gate.WaitAsync();
        try
        {
            if (_initialized) return;

            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync();
            await using (var create = connection.CreateCommand())
            {
                create.CommandText = """
                    CREATE TABLE IF NOT EXISTS BoardSnapshot (
                        Id INTEGER PRIMARY KEY CHECK (Id = 1),
                        Json TEXT NOT NULL
                    );
                    """;
                await create.ExecuteNonQueryAsync();
            }

            await using (var read = connection.CreateCommand())
            {
                read.CommandText = "SELECT Json FROM BoardSnapshot WHERE Id = 1;";
                var json = await read.ExecuteScalarAsync();
                if (json is string savedState)
                {
                    State = JsonSerializer.Deserialize<BoardState>(savedState)
                        ?? throw new InvalidDataException("The saved TaskFlow data is invalid.");
                }
                else
                {
                    State = CreateInitialState();
                    await SaveAsync(connection);
                }
            }

            _initialized = true;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task SaveAsync()
    {
        await _gate.WaitAsync();
        try
        {
            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync();
            await SaveAsync(connection);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task SaveAsync(SqliteConnection connection)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO BoardSnapshot (Id, Json) VALUES (1, $json)
            ON CONFLICT(Id) DO UPDATE SET Json = excluded.Json;
            """;
        command.Parameters.AddWithValue("$json", JsonSerializer.Serialize(State));
        await command.ExecuteNonQueryAsync();
    }

    private static BoardState CreateInitialState()
    {
        var design = new BoardWorkspace
        {
            Name = "فريق التصميم",
            IsFavorite = true,
            Lists =
            {
                new BoardList
                {
                    Title = "قيد الانتظار", Color = "gray",
                    Cards =
                    {
                        new BoardCard { Title = "تصميم صفحة المنتجات", Description = "إنشاء التصميم النهائي لصفحات عرض المنتجات", Cover = "cover-purple",
                            Labels = { new("تصميم", "purple"), new("عاجل", "red") }, DueDate = new DateTime(2026,12,5),
                            ChecklistDone=3, ChecklistTotal=5, Comments=4, Assignee="س", AssigneeColor="coral" },
                        new BoardCard { Title = "مراجعة الهوية البصرية", Description = "تحديث الألوان والخطوط للشركة", Labels = { new("هوية", "yellow") },
                            Comments=2, Assignee="م", AssigneeColor="teal" },
                        new BoardCard { Title = "كتابة نسخة الموقع", Labels = { new("محتوى", "green") }, DueDate = new DateTime(2026,12,8),
                            ChecklistDone=1, ChecklistTotal=4, Assignee="ع", AssigneeColor="gold" }
                    }
                },
                new BoardList
                {
                    Title = "قيد التنفيذ", Color = "blue",
                    Cards =
                    {
                        new BoardCard { Title = "تطوير نظام التسجيل", Description = "ربط واجهة التسجيل بقاعدة البيانات", Cover="cover-blue",
                            Labels = { new("تطوير", "blue") }, DueDate=new DateTime(2026,12,3),
                            ChecklistDone=5, ChecklistTotal=8, Comments=6, Assignee="م", AssigneeColor="teal" },
                        new BoardCard { Title = "اختبار تجربة المستخدم", Description = "إجراء جلسات اختبار مع المستخدمين", Labels = { new("بحث", "orange") },
                            ChecklistDone=2, ChecklistTotal=6, Comments=3, Assignee="س", AssigneeColor="coral" }
                    }
                },
                new BoardList
                {
                    Title = "قيد المراجعة", Color = "orange",
                    Cards =
                    {
                        new BoardCard { Title = "تحسين الأداء", Description = "تحسين سرعة تحميل الصفحة الرئيسية", Labels = { new("تطوير", "blue") },
                            DueDate=new DateTime(2026,12,2), ChecklistDone=4, ChecklistTotal=4, Comments=2, Assignee="ع", AssigneeColor="gold" },
                        new BoardCard { Title = "إضافة صفحة الفواتير", Cover="cover-orange", Labels = { new("تصميم", "purple") },
                            ChecklistDone=6, ChecklistTotal=7, Assignee="م", AssigneeColor="teal" }
                    }
                },
                new BoardList
                {
                    Title = "مكتمل", Color = "green",
                    Cards =
                    {
                        new BoardCard { Title = "إنشاء لوحة التحكم", Description = "تم الانتهاء من واجهة لوحة التحكم", Labels = { new("مكتمل", "green") },
                            ChecklistDone=8, ChecklistTotal=8, Comments=5, Assignee="س", AssigneeColor="coral" },
                        new BoardCard { Title = "إعداد بيئة الاختبار", Labels = { new("تطوير", "blue") },
                            ChecklistDone=3, ChecklistTotal=3, Assignee="م", AssigneeColor="teal" }
                    }
                }
            }
        };

        var products = new BoardWorkspace
        {
            Name = "تطوير المنتجات",
            Lists =
            {
                new BoardList { Title = "أفكار", Color = "gray" },
                new BoardList { Title = "قيد العمل", Color = "blue" },
                new BoardList { Title = "منجز", Color = "green" }
            }
        };

        return new BoardState
        {
            Workspaces = { design, products },
            ActiveWorkspaceId = design.Id
        };
    }
}
