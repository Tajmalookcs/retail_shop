namespace Shop.App.Data.Sync;

/// <summary>
/// Android: a sync round about every 15 minutes even when the app is closed (WorkManager; Android does not
/// allow less than 15 minutes). The PC syncs only while the app is open.
/// </summary>
public static partial class BackgroundSync
{
    private const string WorkName = "shop-sync";

    public static void Schedule()
    {
#if ANDROID
        try
        {
            var constraints = new AndroidX.Work.Constraints.Builder()
                .SetRequiredNetworkType(AndroidX.Work.NetworkType.Connected!)
                .Build();
            var request = AndroidX.Work.PeriodicWorkRequest.Builder.From<global::Shop.App.SyncWorker>(TimeSpan.FromMinutes(15))
                .SetConstraints(constraints)
                .Build();
            AndroidX.Work.WorkManager.GetInstance(Android.App.Application.Context)
                .EnqueueUniquePeriodicWork(WorkName, AndroidX.Work.ExistingPeriodicWorkPolicy.Keep!, (AndroidX.Work.PeriodicWorkRequest)request);
        }
        catch (Exception ex)
        {
            Log.Error("Schedule background sync", ex);
        }
#endif
    }

    public static void Cancel()
    {
#if ANDROID
        try
        {
            AndroidX.Work.WorkManager.GetInstance(Android.App.Application.Context).CancelUniqueWork(WorkName);
        }
        catch (Exception ex)
        {
            Log.Error("Cancel background sync", ex);
        }
#endif
    }
}
