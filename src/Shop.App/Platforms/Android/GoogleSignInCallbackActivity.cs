using Android.App;
using Android.Content;
using Android.Content.PM;

namespace Shop.App;

/// <summary>Receives Google's sign-in answer (com.tajmalookcs.retailshop:/oauth2redirect) and hands it to the app.</summary>
[Activity(NoHistory = true, LaunchMode = LaunchMode.SingleTop, Exported = true)]
[IntentFilter(new[] { Intent.ActionView },
    Categories = new[] { Intent.CategoryDefault, Intent.CategoryBrowsable },
    DataScheme = "com.tajmalookcs.retailshop")]
public class GoogleSignInCallbackActivity : WebAuthenticatorCallbackActivity
{
}
