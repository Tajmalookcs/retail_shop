# Google setup for Drive sync (developer, one time, ~15 minutes)

My Store syncs a shop's PC and phone through the shop owner's own Google Drive (a hidden app folder).
For "Sign in with Google" to work, Google needs a free project registered under **your developer Gmail**.
You do this once; every client then signs in with their own Gmail.

The app asks Google for only three things:
- `drive.appdata` – its own hidden folder in the user's Drive (it cannot see any other file),
- `openid` and `email` – to show which account is signed in.

All three are "non-sensitive", so the app can go live without Google's review.

---

## 1. Create the project
1. Open **https://console.cloud.google.com** and sign in with your developer Gmail.
2. Top bar → project list → **New project**. Name: `My Store` → **Create**. Make sure it is selected.

## 2. Turn on the Google Drive API
1. Menu ☰ → **APIs & Services** → **Library**.
2. Search **Google Drive API** → open it → **Enable**.

## 3. Consent screen ("Google Auth Platform")
1. Menu ☰ → **Google Auth Platform** (or APIs & Services → OAuth consent screen) → **Get started**.
2. App name: `My Store`. User support email: your Gmail. → Next.
3. Audience: **External** → Next.
4. Contact email: your Gmail → Next → tick the agreement → **Create**.
5. **Data Access** → **Add or remove scopes** → tick:
   - `.../auth/drive.appdata` ("See, create, and delete its own configuration data in your Google Drive")
   - `openid`
   - `.../auth/userinfo.email`
   → **Update** → **Save**.
6. Optional but nice: **Branding** → App home page / Privacy policy link:
   `https://github.com/Tajmalookcs/retail_shop/blob/main/docs/privacy.md`
7. **Audience** → Publishing status **Testing** → **Publish app** → Confirm.
   It must say **In production**. (In "Testing", Google signs everyone out every 7 days.)

## 4. Windows sign-in ID
1. **Google Auth Platform → Clients → Create client**.
2. Application type: **Desktop app**. Name: `My Store Windows` → **Create**.
3. Copy the **Client ID** and **Client secret** (keep the window open or download the JSON).

## 5. Android sign-in ID
1. **Clients → Create client** again.
2. Application type: **Android**. Name: `My Store Android`.
3. Package name: `com.tajmalookcs.retailshop`
4. SHA-1 certificate fingerprint (the **preview** signing key, `build/preview.keystore`):
   `75:A4:C8:02:DD:03:4C:81:D2:8B:17:F4:4D:2B:F7:7F:EF:EE:E0:85`
5. **Create**. Then open the new Android client → **Advanced settings** → turn on **Custom URI scheme** → **Save**.
   (The app receives Google's answer at `com.tajmalookcs.retailshop:/oauth2redirect`.)
6. Copy its **Client ID** (there is no secret for Android).

> When we make the real release signing key, add its SHA-1 here as a second Android client (same package name).

## 6. Put the IDs into GitHub (private, never in the code)
1. Open **https://github.com/Tajmalookcs/retail_shop/settings/secrets/actions**.
2. **New repository secret**, three times:

| Name | Value |
|---|---|
| `GOOGLE_WINDOWS_CLIENT_ID` | Client ID from step 4 |
| `GOOGLE_WINDOWS_CLIENT_SECRET` | Client secret from step 4 |
| `GOOGLE_ANDROID_CLIENT_ID` | Client ID from step 5 |

3. Tell Claude – the builds are started again and the new PC files / APK then have Google sign-in.

Secrets are only readable by the GitHub build. (Google treats the Windows "client secret" of a desktop app
as not truly secret, because it ships inside the program; it still stays out of the public code.)

---

## How the shop uses it
- **First device** (PC or phone): normal setup → **Backup & Sync** → *Sign in with Google and turn on sync*.
  The device uploads its data and becomes the shop.
- **Other devices**: first start → **Join an existing shop** → sign in with the **same** Gmail → *Download and open*,
  then log in with the usual username and password. (A device that already has data: Backup & Sync → sign in →
  it offers to back up and replace its data.)
- Data lives in the owner's Drive (hidden app folder, uses very little space). The developer never sees it.
