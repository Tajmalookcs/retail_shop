using Shop.App.Data;

namespace Shop.App.Pages;

/// <summary>Screens only the developer can save (each needs the developer code).</summary>
public static class DeveloperForms
{
    private const string WrongCode = "Wrong developer code.";

    /// <summary>Change the business details entered at first start.</summary>
    public static Page BusinessForm() => new FormPage("Business details (developer)", f =>
    {
        f.Password("code", "Developer code");
        f.Text("shop", "Shop / business name", value: AppSettings.ShopName);
        f.Text("owner", "Owner name", value: AppSettings.OwnerName);
        f.Text("address", "Address", value: AppSettings.Address);
        f.Text("city", "City", value: AppSettings.City);
        f.Text("phone", "Phone", keyboard: Keyboard.Telephone, value: AppSettings.Phone);
        f.Text("email", "Email", keyboard: Keyboard.Email, value: AppSettings.Email);
        f.Text("ntn", "NTN or CNIC", "7 or 13 digits", Keyboard.Numeric, AppSettings.Ntn);
        f.Text("strn", "STRN", keyboard: Keyboard.Numeric, value: AppSettings.Strn);
        f.Choice("province", "Province", FbrLists.Provinces, AppSettings.Province);
    }, "Save business details", f =>
    {
        if (!Licence.CheckDeveloperCode(f.Get("code"))) return WrongCode;
        if (f.Get("shop").Length == 0) return "Please enter the shop / business name.";
        var ntn = f.Get("ntn");
        if (ntn.Length > 0 && ntn.Length is not (7 or 13)) return "NTN must be 7 digits or CNIC 13 digits.";
        AppSettings.Save(new Dictionary<string, string>
        {
            ["ShopName"] = f.Get("shop"),
            ["OwnerName"] = f.Get("owner"),
            ["Address"] = f.Get("address"),
            ["City"] = f.Get("city"),
            ["Phone"] = f.Get("phone"),
            ["Email"] = f.Get("email"),
            ["Ntn"] = ntn,
            ["Strn"] = f.Get("strn"),
            ["Province"] = f.Get("province")
        });
        Log.Info("Business details changed by developer");
        return null;
    });

    /// <summary>FBR sandbox / production tokens.</summary>
    public static Page FbrForm() => new FormPage("FBR settings (developer)", f =>
    {
        f.Password("code", "Developer code");
        f.Choice("env", "Send invoices to", new[] { "Sandbox", "Production" }, AppSettings.FbrEnvironment);
        f.Password("sandbox", "Sandbox token (leave empty to keep the current one)");
        f.Password("production", "Production token (leave empty to keep the current one)");
        f.Switch("clear", "Remove both tokens (switch FBR off)", false);
        f.Note("Invoices are reported to FBR when a token is entered for the selected option.");
    }, "Save FBR settings", f =>
    {
        if (!Licence.CheckDeveloperCode(f.Get("code"))) return WrongCode;
        var changes = new Dictionary<string, string> { ["FbrEnvironment"] = f.Get("env") };
        if (f.Get("clear") == "Yes")
        {
            changes["SandboxToken"] = "";
            changes["ProductionToken"] = "";
        }
        else
        {
            if (f.Get("sandbox").Length > 0) changes["SandboxToken"] = f.Get("sandbox");
            if (f.Get("production").Length > 0) changes["ProductionToken"] = f.Get("production");
        }
        AppSettings.Save(changes);
        Log.Info("FBR settings changed by developer");
        return null;
    });

    /// <summary>The developer contact shown on the Licence page and expiry message.</summary>
    public static Page ContactForm() => new FormPage("Developer contact", f =>
    {
        f.Password("code", "Developer code");
        f.Text("name", "Developer name", value: Licence.DeveloperName);
        f.Text("phone", "Phone / WhatsApp", keyboard: Keyboard.Telephone, value: Licence.DeveloperPhone);
        f.Text("email", "Email", keyboard: Keyboard.Email, value: Licence.DeveloperEmail);
    }, "Save", f =>
    {
        if (!Licence.CheckDeveloperCode(f.Get("code"))) return WrongCode;
        Licence.SaveDeveloperContact(f.Get("name"), f.Get("phone"), f.Get("email"));
        return null;
    });
}
