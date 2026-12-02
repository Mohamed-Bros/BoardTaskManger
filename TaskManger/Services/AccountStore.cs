using System.Net.Mail;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TaskManger.Data;

namespace TaskManger.Services;

public sealed record AccountResult(ApplicationUser? User, string? Error);

public sealed class AccountStore(
    UserManager<ApplicationUser> users,
    TaskFlowDbContext database)
{
    public async Task<AccountResult> RegisterAsync(string? email, string? displayName, string? password)
    {
        email = (email ?? "").Trim();
        displayName = (displayName ?? "").Trim();
        password ??= "";
        if (!IsValidEmail(email)) return new(null, "يرجى إدخال بريد إلكتروني صحيح.");
        if (displayName.Length is < 2 or > 80) return new(null, "الاسم يجب أن يكون بين حرفين و80 حرفاً.");
        if (password.Length is < 8 or > 128) return new(null, "كلمة المرور يجب أن تكون بين 8 و128 حرفاً.");

        await using var transaction = await database.Database.BeginTransactionAsync();
        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            DisplayName = displayName
        };
        var result = await users.CreateAsync(user, password);
        if (!result.Succeeded)
        {
            await transaction.RollbackAsync();
            return new(null, GetRegistrationError(result));
        }

        var invitations = await database.WorkspaceInvitations
            .Where(invitation => invitation.Email == user.NormalizedEmail)
            .ToListAsync();
        database.WorkspaceMembers.AddRange(invitations.Select(invitation => new WorkspaceMember
        {
            WorkspaceId = invitation.WorkspaceId,
            UserId = user.Id
        }));
        database.WorkspaceInvitations.RemoveRange(invitations);
        await database.SaveChangesAsync();
        await transaction.CommitAsync();
        return new(user, null);
    }

    public static bool IsValidEmail(string email)
    {
        if (email.Length > 254) return false;
        try { return new MailAddress(email).Address == email; }
        catch (FormatException) { return false; }
    }

    private static string GetRegistrationError(IdentityResult result)
    {
        if (result.Errors.Any(error => error.Code is "DuplicateEmail" or "DuplicateUserName"))
            return "يوجد حساب مسجل بهذا البريد الإلكتروني.";
        if (result.Errors.Any(error => error.Code == "PasswordTooShort"))
            return "كلمة المرور يجب أن تكون 8 أحرف على الأقل.";
        if (result.Errors.Any(error => error.Code == "InvalidEmail"))
            return "يرجى إدخال بريد إلكتروني صحيح.";

        if (result.Errors.Any(error => error.Code == "PasswordRequiresUniqueChars"))
            return "كلمة المرور يجب أن تحتوي على حرف واحد مختلف على الأقل.";

        return "تعذّر إنشاء الحساب. يرجى التحقق من البيانات والمحاولة مرة أخرى.";
    }
}
