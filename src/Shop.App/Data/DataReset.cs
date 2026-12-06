using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Shop.App.Data;

/// <summary>
/// Developer: "Reset all data". Makes a backup first, then deletes the database so the app
/// opens the first-start setup again. The Installation ID and device ID stay the same.
/// </summary>
public static class DataReset
{
    /// <summary>Where reset backups are kept on this device.</summary>
    public static string BackupFolder
    {
        get
        {
#if WINDOWS
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "RetailShop", "Backups");
#else
            return Path.Combine(FileSystem.AppDataDirectory, "Backups");
#endif
        }
    }

    /// <summary>
    /// Copies the whole database to the backup folder (e.g. RetailShop-before-join-2026-12-06-101500.db).
    /// Throws if the copy could not be made, so the caller can stop before deleting anything.
    /// </summary>
    public static string Backup(string reason)
    {
        Directory.CreateDirectory(BackupFolder);
        var backup = Path.Combine(BackupFolder, $"RetailShop-{reason}-{DateTime.Now:yyyy-MM-dd-HHmmss}.db");
        using (var db = Db.Open())
            db.Database.ExecuteSqlRaw("PRAGMA wal_checkpoint(TRUNCATE);");
        SqliteConnection.ClearAllPools();
        File.Copy(Db.FilePath, backup, overwrite: false);
        if (new FileInfo(backup).Length == 0) throw new IOException("The backup file is empty, so nothing was changed.");
        return backup;
    }

    /// <summary>
    /// Backs up and wipes all data. Returns the backup file's path.
    /// Throws (and changes nothing) if the backup could not be made.
    /// </summary>
    /// <param name="keepLicenceKey">Carry the licence key (and any trial-extension key) into the new data.</param>
    /// <param name="restartTrial">Forget the trial dates so a new 15-day trial starts at setup.</param>
    public static string Run(bool keepLicenceKey, bool restartTrial)
    {
        // 1. Remember what must survive the reset.
        var keep = new Dictionary<string, string>();
        foreach (var k in new[] { "DealerName", "DealerPhone", "DealerEmail" }) // developer contact
            if (AppSettings.Get(k).Length > 0) keep[k] = AppSettings.Get(k);
        if (keepLicenceKey)
        {
            if (AppSettings.Get("LicenceKey").Length > 0) keep["LicenceKey"] = AppSettings.Get("LicenceKey");
            if (!restartTrial && AppSettings.Get("TrialExtKey").Length > 0) keep["TrialExtKey"] = AppSettings.Get("TrialExtKey");
        }
        if (!restartTrial)
        {
            // The trial dates also live in the second store; copying them keeps both places the same.
            foreach (var k in new[] { "TrialStart", "LastSeen" })
                if (AppSettings.Get(k).Length > 0) keep[k] = AppSettings.Get(k);
        }

        // 2. Backup (if this fails, nothing is deleted).
        var backup = Backup("before-reset");
        Log.Info($"Reset: backup saved to {backup}");

        // 3. Delete the database files.
        SqliteConnection.ClearAllPools();
        foreach (var suffix in new[] { "", "-wal", "-shm" })
        {
            var f = Db.FilePath + suffix;
            if (File.Exists(f)) File.Delete(f);
        }

        // 4. Forget the logged-in user / "remember me", and the trial if asked.
        Auth.ResetSession();
        if (restartTrial) Licence.ForgetTrialDates();

        // 5. Fresh, empty database (Cash in hand + Petty cash), then put back what we kept.
        Db.Init();
        if (keep.Count > 0) AppSettings.Save(keep);
        Licence.Refresh();
        AppSettings.UpdateWindowTitle();
        Log.Info($"Reset all data done (licence key kept: {keepLicenceKey}, trial restarted: {restartTrial})");
        return backup;
    }
}
