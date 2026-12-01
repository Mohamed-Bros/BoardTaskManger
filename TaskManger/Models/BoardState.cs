namespace TaskManger.Models;

public sealed class BoardState
{
    public List<BoardWorkspace> Workspaces { get; set; } = new();
    public List<BoardActivity> Activity { get; set; } = new();
    public Guid ActiveWorkspaceId { get; set; }
}

public sealed class BoardWorkspace
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public bool IsFavorite { get; set; }
    public List<BoardList> Lists { get; set; } = new();
}

public sealed class BoardList
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Title { get; set; } = "";
    public string Color { get; set; } = "blue";
    public List<BoardCard> Cards { get; set; } = new();
}

public sealed class BoardCard
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public string? Cover { get; set; }
    public string? Assignee { get; set; }
    public string AssigneeColor { get; set; } = "coral";
    public DateTime? DueDate { get; set; }
    public int ChecklistDone { get; set; }
    public int ChecklistTotal { get; set; }
    public int Comments { get; set; }
    public bool IsFavorite { get; set; }
    public List<CardLabel> Labels { get; set; } = new();
    public List<CardChecklistItem> ChecklistItems { get; set; } = new();
    public List<CardComment> CommentItems { get; set; } = new();
    public string? CoverImage { get; set; }
}

public sealed class CardLabel
{
    public CardLabel() { }
    public CardLabel(string text, string color) { Text = text; Color = color; }
    public string Text { get; set; } = "";
    public string Color { get; set; } = "";
}

public sealed class CardChecklistItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Text { get; set; } = "";
    public bool IsCompleted { get; set; }
}

public sealed class CardComment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Text { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public sealed class BoardActivity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Description { get; set; } = "";
    public string WorkspaceName { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
