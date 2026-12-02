using Shop.App.Data;
using Shop.App.UI;
using Shop.Core.Models;

namespace Shop.App.Pages;

/// <summary>Admin only: add users, change role, switch off, set a new password.</summary>
public class UsersPage : BasePage
{
    public UsersPage() : base("Users") { }

    protected override void Build()
    {
        Add(Ui.H1("Users"));
        if (!Auth.IsAdmin)
        {
            Add(Ui.Small("Only the Admin can manage users."));
            return;
        }
        Add(Ui.Small("Admin: sees and does everything. Cashier: Sale, Invoices, Returns and Customers only."));
        Add(Ui.Primary("+ Add User", async (_, _) => await Go(AddForm())));

        foreach (var u in Auth.Users())
        {
            var user = u;
            var sub = $"@{u.Username}" + (u.LastLogin is DateTime t ? $" · last login {t:d MMM, h:mm tt}" : " · never logged in");
            var badge = u.IsActive ? u.Role : "Switched off";
            Add(Ui.Row(new RowData(u.DisplayName, sub, "", badge, !u.IsActive), () => Go(EditForm(user))));
        }
    }

    private static Page AddForm() => new FormPage("Add User", f =>
    {
        f.Text("name", "Name", "e.g. Ali");
        f.Text("username", "Username (for login)", "e.g. ali");
        f.Choice("role", "Role", Roles.All, Roles.Cashier);
        f.Password("password", "Password");
        f.Password("confirm", "Confirm password");
    }, "Save user", f =>
    {
        if (f.Get("password") != f.Get("confirm")) return "The passwords don't match.";
        Auth.CreateUser(f.Get("username"), f.Get("name"), f.Get("role"), f.Get("password"));
        return null;
    });

    private static Page EditForm(User u) => new FormPage($"Edit {u.DisplayName}", f =>
    {
        f.Note($"Username: {u.Username}");
        f.Text("name", "Name", value: u.DisplayName);
        f.Choice("role", "Role", Roles.All, u.Role);
        f.Switch("active", "Can log in", u.IsActive);
        f.Section("Set a new password (leave empty to keep the current one)");
        f.Password("password", "New password");
        f.Password("confirm", "Confirm new password");
    }, "Save", f =>
    {
        Auth.UpdateUser(u.Id, f.Get("name"), f.Get("role"), f.Get("active") == "Yes");
        if (f.Get("password").Length > 0)
        {
            if (f.Get("password") != f.Get("confirm")) return "The new passwords don't match.";
            Auth.ResetPassword(u.Id, f.Get("password"));
        }
        return null;
    });
}
