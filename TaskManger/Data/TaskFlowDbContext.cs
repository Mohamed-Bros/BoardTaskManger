using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace TaskManger.Data;

public sealed class TaskFlowDbContext(DbContextOptions<TaskFlowDbContext> options)
    : IdentityUserContext<ApplicationUser>(options)
{
    public DbSet<WorkspaceRecord> Workspaces => Set<WorkspaceRecord>();
    public DbSet<WorkspaceMember> WorkspaceMembers => Set<WorkspaceMember>();
    public DbSet<WorkspaceInvitation> WorkspaceInvitations => Set<WorkspaceInvitation>();
    public DbSet<UserActivityRecord> UserActivities => Set<UserActivityRecord>();
    public DbSet<UserPreferenceRecord> UserPreferences => Set<UserPreferenceRecord>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<ApplicationUser>()
            .Property(user => user.DisplayName)
            .HasMaxLength(80)
            .IsRequired();

        builder.Entity<WorkspaceRecord>(entity =>
        {
            entity.HasKey(workspace => workspace.Id);
            entity.Property(workspace => workspace.Id).HasMaxLength(36);
            entity.Property(workspace => workspace.OwnerUserId).HasMaxLength(450).IsRequired();
            entity.Property(workspace => workspace.Json).HasColumnType("nvarchar(max)").IsRequired();
        });

        builder.Entity<WorkspaceMember>(entity =>
        {
            entity.HasKey(member => new { member.WorkspaceId, member.UserId });
            entity.Property(member => member.WorkspaceId).HasMaxLength(36);
            entity.Property(member => member.UserId).HasMaxLength(450);
            entity.HasIndex(member => member.UserId);
        });

        builder.Entity<WorkspaceInvitation>(entity =>
        {
            entity.HasKey(invitation => new { invitation.WorkspaceId, invitation.Email });
            entity.Property(invitation => invitation.WorkspaceId).HasMaxLength(36);
            entity.Property(invitation => invitation.Email).HasMaxLength(320);
        });

        builder.Entity<UserActivityRecord>(entity =>
        {
            entity.HasKey(activity => activity.UserId);
            entity.Property(activity => activity.UserId).HasMaxLength(450);
            entity.Property(activity => activity.Json).HasColumnType("nvarchar(max)").IsRequired();
        });

        builder.Entity<UserPreferenceRecord>(entity =>
        {
            entity.HasKey(preference => preference.UserId);
            entity.Property(preference => preference.UserId).HasMaxLength(450);
            entity.Property(preference => preference.ActiveWorkspaceId).HasMaxLength(36).IsRequired();
        });
    }
}

public sealed class WorkspaceRecord
{
    public string Id { get; set; } = "";
    public string OwnerUserId { get; set; } = "";
    public string Json { get; set; } = "";
}

public sealed class WorkspaceMember
{
    public string WorkspaceId { get; set; } = "";
    public string UserId { get; set; } = "";
}

public sealed class WorkspaceInvitation
{
    public string WorkspaceId { get; set; } = "";
    public string Email { get; set; } = "";
}

public sealed class UserActivityRecord
{
    public string UserId { get; set; } = "";
    public string Json { get; set; } = "";
}

public sealed class UserPreferenceRecord
{
    public string UserId { get; set; } = "";
    public string ActiveWorkspaceId { get; set; } = "";
}
