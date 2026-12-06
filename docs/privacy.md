# My Store – Privacy

_Last updated: 6 December 2026_

My Store is a point-of-sale app for small shops (Windows PC and Android phone).

**What the app stores.** Shop data (products, stock, sales, customers, suppliers, money records, users) is kept
on the shop's own devices.

**Google Drive sync (optional).** When the shop owner turns on sync and signs in with Google, the app copies the
shop's data into a hidden app folder in **the owner's own Google Drive** (Google's `drive.appdata` permission),
so the shop's PC and phone can share it. The app cannot see any other file in the user's Drive. It also reads the
account's email address only to show which account is signed in.

**Who can see the data.** Only the shop owner's devices that are signed in with the same Google account.
The developer does not receive, store or have access to shop data or Google accounts.
The sign-in is kept on each device in its secure storage (Android Keystore / Windows data protection).

**Removing data.** Turn off sync in Backup & Sync and remove the app's access at
https://myaccount.google.com/permissions. To delete the copy in Drive: Google Drive → Settings → Manage apps →
My Store → Options → "Delete hidden app data".

**FBR.** If the shop enters FBR tokens, invoices are sent to FBR's Digital Invoicing system as required by law.

**Contact.** Developer: 0339-6225420.
