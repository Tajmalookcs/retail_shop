using Android.Content;
using AndroidX.Work;

namespace Shop.App;

/// <summary>Background sync round started by Android's WorkManager (about every 15 minutes, with internet).</summary>
public class SyncWorker : Worker
{
    public SyncWorker(Context context, WorkerParameters workerParams) : base(context, workerParams) { }

    public override Result DoWork()
    {
        try
        {
            Shop.App.Data.Sync.SyncService.RunInBackgroundAsync().GetAwaiter().GetResult();
            return Result.InvokeSuccess();
        }
        catch (Exception ex)
        {
            Shop.App.Data.Log.Error("Background sync", ex);
            return Result.InvokeRetry();
        }
    }
}
