using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TaskManger.Data;
using TaskManger.Models;

namespace TaskManger.Services;

public sealed record WorkspaceMemberInfo(string Email, string DisplayName, bool IsOwner, bool IsPending);

public sealed class BoardStateStore(
    IDbContextFactory<TaskFlowDbContext> contextFactory,
    ILookupNormalizer lookupNormalizer)
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private bool _initialized;
    private string? _userId;

    public BoardState State { get; private set; } = new();

    public async Task InitializeAsync(string userId)
    {
        await _gate.WaitAsync();
        try
        {
            if (_initialized)
            {
                if (_userId != userId) throw new InvalidOperationException("A board store cannot be shared between accounts.");
                return;
            }

            _userId = userId;
            await using var database = await contextFactory.CreateDbContextAsync();
            State = await LoadStateAsync(database, userId);
            if (State.Workspaces.Count == 0)
                State = CreateInitialState();
            _initialized = true;
            await SaveAsync(database);
        }
        catch
        {
            _initialized = false;
            _userId = null;
            throw;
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
            EnsureInitialized();
            await using var database = await contextFactory.CreateDbContextAsync();
            await SaveAsync(database);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<IReadOnlyList<WorkspaceMemberInfo>> GetWorkspaceMembersAsync(Guid workspaceId)
    {
        EnsureWorkspaceAvailable(workspaceId);
        await using var database = await contextFactory.CreateDbContextAsync();
        var canAccess = await database.WorkspaceMembers.AnyAsync(member =>
            member.WorkspaceId == workspaceId.ToString() && member.UserId == _userId);
        if (!canAccess)
            throw new InvalidOperationException("لا تملك صلاحية الوصول إلى مساحة العمل.");

        var members = await (
            from member in database.WorkspaceMembers.AsNoTracking()
            join account in database.Users.AsNoTracking() on member.UserId equals account.Id
            join workspace in database.Workspaces.AsNoTracking() on member.WorkspaceId equals workspace.Id
            where member.WorkspaceId == workspaceId.ToString()
            select new WorkspaceMemberInfo(
                account.Email!,
                account.DisplayName,
                workspace.OwnerUserId == member.UserId,
                false))
            .ToListAsync();

        var invitations = await database.WorkspaceInvitations.AsNoTracking()
            .Where(invitation => invitation.WorkspaceId == workspaceId.ToString())
            .Select(invitation => invitation.Email)
            .ToListAsync();
        members.AddRange(invitations.Select(email =>
            new WorkspaceMemberInfo(email.ToLowerInvariant(), "", false, true)));
        return members;
    }

    public async Task<string?> RenameWorkspaceAsync(Guid workspaceId, string name)
    {
        EnsureInitialized();
        name = name.Trim();
        if (name.Length is < 1 or > 80) return "اسم المساحة يجب أن يكون بين حرف و80 حرفاً.";
        var workspace = State.Workspaces.FirstOrDefault(item => item.Id == workspaceId);
        if (workspace is null) return "لا تملك صلاحية الوصول إلى مساحة العمل.";
        if (string.Equals(workspace.Name, name, StringComparison.Ordinal)) return null;

        var updatedWorkspace = CloneWorkspace(workspace);
        updatedWorkspace.Name = name;

        await using var database = await contextFactory.CreateDbContextAsync();
        var record = await database.Workspaces.SingleOrDefaultAsync(item =>
            item.Id == workspaceId.ToString() &&
            item.OwnerUserId == _userId &&
            database.WorkspaceMembers.Any(member =>
                member.WorkspaceId == item.Id && member.UserId == _userId));
        if (record is null)
            return "يمكن لمنشئ مساحة العمل فقط تغيير اسمها.";

        record.Json = JsonSerializer.Serialize(updatedWorkspace);
        await database.SaveChangesAsync();
        workspace.Name = name;
        return null;
    }

    public async Task<string> InviteMemberAsync(Guid workspaceId, string email)
    {
        EnsureWorkspaceAvailable(workspaceId);
        if (!await IsWorkspaceOwnerAsync(workspaceId))
            return "يمكن لمنشئ مساحة العمل فقط إدارة أعضائها.";

        email = email.Trim();
        if (!AccountStore.IsValidEmail(email))
            return "يرجى إدخال بريد إلكتروني صحيح.";
        var normalizedEmail = lookupNormalizer.NormalizeEmail(email);

        await using var database = await contextFactory.CreateDbContextAsync();
        var account = await database.Users.SingleOrDefaultAsync(user => user.NormalizedEmail == normalizedEmail);
        if (account is not null)
        {
            var alreadyMember = await database.WorkspaceMembers.AnyAsync(member =>
                member.WorkspaceId == workspaceId.ToString() && member.UserId == account.Id);
            if (alreadyMember)
                return "هذا البريد عضو بالفعل أو لديه دعوة معلّقة.";

            database.WorkspaceMembers.Add(new WorkspaceMember
            {
                WorkspaceId = workspaceId.ToString(),
                UserId = account.Id
            });
            await database.SaveChangesAsync();
            return "تمت إضافة العضو إلى مساحة العمل.";
        }

        var invitationExists = await database.WorkspaceInvitations.AnyAsync(invitation =>
            invitation.WorkspaceId == workspaceId.ToString() && invitation.Email == normalizedEmail);
        if (invitationExists)
            return "هذا البريد عضو بالفعل أو لديه دعوة معلّقة.";

        database.WorkspaceInvitations.Add(new WorkspaceInvitation
        {
            WorkspaceId = workspaceId.ToString(),
            Email = normalizedEmail!
        });
        await database.SaveChangesAsync();
        return "حُفظت الدعوة؛ ستظهر المساحة بعد إنشاء حساب بهذا البريد.";
    }

    public async Task<string> RemoveWorkspaceMemberAsync(Guid workspaceId, string email)
    {
        EnsureWorkspaceAvailable(workspaceId);
        if (!await IsWorkspaceOwnerAsync(workspaceId))
            return "يمكن لمنشئ مساحة العمل فقط إدارة أعضائها.";

        var normalizedEmail = lookupNormalizer.NormalizeEmail(email.Trim());
        await using var database = await contextFactory.CreateDbContextAsync();
        var account = await database.Users.SingleOrDefaultAsync(user => user.NormalizedEmail == normalizedEmail);
        if (account is not null && account.Id != _userId)
        {
            var member = await database.WorkspaceMembers.FindAsync(workspaceId.ToString(), account.Id);
            if (member is not null)
            {
                database.WorkspaceMembers.Remove(member);
                await database.SaveChangesAsync();
                return "تمت إزالة العضو من مساحة العمل.";
            }
        }

        var invitation = await database.WorkspaceInvitations.FindAsync(workspaceId.ToString(), normalizedEmail);
        if (invitation is not null)
        {
            database.WorkspaceInvitations.Remove(invitation);
            await database.SaveChangesAsync();
            return "تم إلغاء الدعوة.";
        }

        return "لم يتم العثور على عضو أو دعوة بهذا البريد.";
    }

    private async Task<bool> IsWorkspaceOwnerAsync(Guid workspaceId)
    {
        await using var database = await contextFactory.CreateDbContextAsync();
        return await database.Workspaces.AnyAsync(workspace =>
            workspace.Id == workspaceId.ToString() &&
            workspace.OwnerUserId == _userId &&
            database.WorkspaceMembers.Any(member =>
                member.WorkspaceId == workspace.Id && member.UserId == _userId));
    }

    private async Task<BoardState> LoadStateAsync(TaskFlowDbContext database, string userId)
    {
        var jsonRecords = await database.Workspaces.AsNoTracking()
            .Where(workspace => database.WorkspaceMembers.Any(member =>
                member.WorkspaceId == workspace.Id && member.UserId == userId))
            .Select(workspace => workspace.Json)
            .ToListAsync();

        var state = new BoardState();
        foreach (var json in jsonRecords)
        {
            var workspace = JsonSerializer.Deserialize<BoardWorkspace>(json)
                ?? throw new InvalidDataException("بيانات مساحة العمل المحفوظة غير صالحة.");
            state.Workspaces.Add(workspace);
        }

        if (state.Workspaces.Count == 0) return state;

        var activity = await database.UserActivities.AsNoTracking()
            .SingleOrDefaultAsync(item => item.UserId == userId);
        if (activity is not null)
            state.Activity = JsonSerializer.Deserialize<List<BoardActivity>>(activity.Json) ?? new();

        var preference = await database.UserPreferences.AsNoTracking()
            .SingleOrDefaultAsync(item => item.UserId == userId);
        if (preference is not null &&
            Guid.TryParse(preference.ActiveWorkspaceId, out var activeWorkspaceId) &&
            state.Workspaces.Any(workspace => workspace.Id == activeWorkspaceId))
            state.ActiveWorkspaceId = activeWorkspaceId;

        if (state.Workspaces.All(workspace => workspace.Id != state.ActiveWorkspaceId))
            state.ActiveWorkspaceId = state.Workspaces[0].Id;
        return state;
    }

    private async Task SaveAsync(TaskFlowDbContext database)
    {
        await using var transaction = await database.Database.BeginTransactionAsync();
        foreach (var workspace in State.Workspaces)
        {
            var id = workspace.Id.ToString();
            var record = await database.Workspaces.SingleOrDefaultAsync(item => item.Id == id);
            if (record is null)
            {
                database.Workspaces.Add(new WorkspaceRecord
                {
                    Id = id,
                    OwnerUserId = _userId!,
                    Json = JsonSerializer.Serialize(workspace)
                });
                database.WorkspaceMembers.Add(new WorkspaceMember
                {
                    WorkspaceId = id,
                    UserId = _userId!
                });
            }
            else
            {
                var hasAccess = await database.WorkspaceMembers.AnyAsync(member =>
                    member.WorkspaceId == id && member.UserId == _userId);
                if (!hasAccess)
                    throw new InvalidOperationException("تعذّر حفظ مساحة العمل بسبب عدم كفاية الصلاحيات.");
                record.Json = JsonSerializer.Serialize(workspace);
            }
        }

        var activity = await database.UserActivities.FindAsync(_userId);
        if (activity is null)
        {
            database.UserActivities.Add(new UserActivityRecord
            {
                UserId = _userId!,
                Json = JsonSerializer.Serialize(State.Activity)
            });
        }
        else
        {
            activity.Json = JsonSerializer.Serialize(State.Activity);
        }

        var preference = await database.UserPreferences.FindAsync(_userId);
        if (preference is null)
        {
            database.UserPreferences.Add(new UserPreferenceRecord
            {
                UserId = _userId!,
                ActiveWorkspaceId = State.ActiveWorkspaceId.ToString()
            });
        }
        else
        {
            preference.ActiveWorkspaceId = State.ActiveWorkspaceId.ToString();
        }

        await database.SaveChangesAsync();
        await transaction.CommitAsync();
    }

    private void EnsureWorkspaceAvailable(Guid workspaceId)
    {
        EnsureInitialized();
        if (State.Workspaces.All(workspace => workspace.Id != workspaceId))
            throw new InvalidOperationException("لا تملك صلاحية الوصول إلى مساحة العمل.");
    }

    private void EnsureInitialized()
    {
        if (!_initialized || _userId is null)
            throw new InvalidOperationException("يجب تهيئة مساحة العمل لمستخدم مسجل قبل الوصول إلى بياناتها.");
    }

    private static BoardWorkspace CloneWorkspace(BoardWorkspace workspace) =>
        JsonSerializer.Deserialize<BoardWorkspace>(JsonSerializer.Serialize(workspace))
        ?? throw new InvalidDataException("تعذّر تحديث بيانات مساحة العمل.");

    private static BoardState CreateInitialState()
    {
        var workspace = new BoardWorkspace
        {
            Name = "مساحة العمل الخاصة بي",
            Lists =
            {
                new BoardList { Title = "المهام", Color = "blue" }
            }
        };

        return new BoardState
        {
            Workspaces = { workspace },
            ActiveWorkspaceId = workspace.Id
        };
    }
}
