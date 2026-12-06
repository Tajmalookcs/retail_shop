# Retail Shop — Handover Summary (for a new chat)

_Last updated: 6 Dec 2026 (Google Drive sync built, new developer code, Spatial UI, camera scanning)._ Paste or attach this file at the start of a new chat so the work continues
from here. Full decisions are in `docs/PROJECT.md`, change history in `docs/CHANGELOG.md`._

---

## 1. What we are building
A complete **retail shop / POS system** for small shops in Pakistan, sold by the developer
(the user, contact **0339-6225420**) to clients.
- Runs on **Windows PC** and **Android phone** from one C# codebase.
- Phase 1: **1 PC + 1 Android phone** per shop. Phase 2 (later): several counter PCs.
- Repo: **https://github.com/Tajmalookcs/retail_shop** (public, branch `main`).
- Local copy on the developer's PC: `D:\Claude_Projects\retail_shop`.

## 2. Working rules (agreed — always follow)
1. **Plan first, wait for approval, then build everything in one update.** Never change code without an approved plan.
2. Discuss and agree before designing or coding. Keep the user's decisions in `docs/PROJECT.md`, log every change in `docs/CHANGELOG.md`.
3. User writes in short English/Roman Urdu; reply in simple, clear English.
4. **Desktop updates:** copy only the changed files into
   `D:\Claude_Projects\retail_shop\RetailShop-desktop-preview\` (usually 7 files: Shop.App.dll/.exe/.pdb,
   Shop.Core.dll/.pdb, Shop.Data.dll/.pdb). The app must be **closed** first (files are locked while running).
   Compare by SHA-256 with the previous build; don't make the user download the 106 MB zip.
5. **Android:** user installs the APK from the release link (same signing key, installs over old version).
6. Never put secrets (private key, developer code) in the repo.

## 3. Technology
| Part | Choice |
|---|---|
| Language / UI | C# (.NET 10), **.NET MAUI** (Windows + Android), UI written in C# (no XAML pages) |
| Database | **SQLite + EF Core** (one `shop.db` per device). `SchemaUpgrade` adds new tables/columns on start (no data loss). `EnsureCreated`, no migrations. Decimals stored as REAL. |
| PDF | Own small writer `Export/PdfDoc.cs` (QuestPDF doesn't run on Android) — Helvetica, tables, QR, FBR logo JPEG |
| Excel | Own `Export/XlsxWriter.cs` |
| Receipt printing | ESC/POS (`Export/EscPos.cs`), 58/80 mm. Windows: raw to installed printer (winspool). Android: paired Bluetooth printer. PDF/XPS printers are excluded (they break) — without a thermal printer, Print opens the receipt PDF. |
| QR | QRCoder |
| Sync | Google Drive hidden app folder (`drive.appdata`) via plain REST; owner's own Gmail; automatic, "Check now" for troubleshooting |
| Builds | GitHub Actions (no local .NET SDK in the cloud workspace) |

## 4. Repository layout
```
docs/PROJECT.md      all decisions (source of truth)
docs/CHANGELOG.md    dated change log
docs/HANDOVER.md     this file
src/Shop.Core/       Models/Entities.cs (all entities), Licensing/LicenseCodec.cs (signed keys, base32)
src/Shop.Data/       ShopDbContext.cs (soft delete, sync outbox, decimal→REAL), SchemaUpgrade.cs
  Sync/   SyncEngine (push/pull/snapshot/join/apply), DriveStore (Drive REST), GoogleOAuth, SyncRules, SyncFiles
src/Shop.App/        MAUI app
  App.cs, AppShell.cs (side menu, role/licence visibility), MauiProgram.cs (crash logging)
  Data/   Db, AppSettings, ShopService (all reads/writes), Auth (users/login), Licence (trial/keys),
          Reports (report data), SampleData, Log (logs/app.log next to exe)
          Sync/ SyncService (sign-in, turn on/join, rounds), GoogleSignIn, TokenStore, BackgroundSync
  Export/ PdfDoc, XlsxWriter, Documents (receipt/report PDF, Excel, deliver file), EscPos, ReceiptPrinter
  Pages/  Login(+first-start setup), Dashboard, Sale, Invoices, Products/Stock/Purchases/Suppliers/Returns,
          Customers/Employees, Cash&Bank/Expenses, Reports, Settings, BackupPage (Backup & Sync), JoinShopPage,
          Users, Licence, DeveloperForms
  UI/Ui.cs  colours and building blocks
tools/LicenseGenerator/  developer-only key maker (console exe)
tests/ExportCheck/       writes sample PDF/Excel in CI
tests/SyncCheck/         sync test: pretend PC + 2 phones + pretend Drive (29 checks)
.github/workflows/       android-preview, desktop-preview (main → releases), export-check, licence-tool,
                         sync-check, build-check (work branches: build PC + Android, publish nothing)
docs/GOOGLE-SETUP.md     developer's one-time Google Cloud setup; docs/privacy.md
build/preview.keystore   fixed Android PREVIEW signing key (password preview123) — replace before real release
```

## 5. Downloads (GitHub releases, rebuilt on every push to src/**)
- Android APK: https://github.com/Tajmalookcs/retail_shop/releases/download/android-preview/RetailShop-preview.apk
- Windows zip: https://github.com/Tajmalookcs/retail_shop/releases/download/desktop-preview/RetailShop-desktop-preview.zip (extract, run `Shop.App.exe`)
- Licence Generator: https://github.com/Tajmalookcs/retail_shop/releases/download/licence-tool/LicenceGenerator.exe
- Notes: desktop build uses `-p:OnlyWindows=true`. Build server may use a newer SDK; app targets net10.0.

## 6. What is DONE
**Step 1–2: Database, all screens on real data**
- Products (+categories, edit/delete, barcode), Stock (stock in, total, low, adjustment), Purchases, Suppliers (balance, pay).
- **Sale (POS)**: search/barcode (Enter adds exact match), qty edit, discount, pay Cash / Udhaar / Bank-Wallet, hold & resume bills; invoice opens after sale. Invoice numbers: device prefix + number (C1-0001 PC, A1-0001 Android).
- Invoices list + invoice view; Returns by bill (cash refund / reduce udhaar / exchange).
- Customers & Udhaar (balance, receive payment), Employees.
- Money: every place money is kept is an **Account** (Cash in hand, Petty cash, banks, wallets incl. JazzCash/Easypaisa); every movement is a **MoneyEntry**. Cash in hand with day-end closing (short/excess), petty cash, transfers, expenses.
- 12 reports (sales, sales tax register, profit, product sales, stock, udhaar, supplier balances, purchases, expenses, returns, cash book, bank statement) — shown on screen first.
- Backup now (copies shop.db and shares it). Settings → "Add sample products" (only while no products).
- Desktop: fixed 250 px side menu on every page; long shop names wrap.

**Step 3: Printing & export** — thermal receipts (with QR + FBR logo when an FBR number exists), receipt PDF (open/share), every report to PDF (A4) and Excel. PC saves files in `Documents\RetailShop`; phone uses the share sheet.

**Logins** — Admin and Cashier roles; login screen with "Remember me on this device" (token); Change password and Log out at the bottom of the side menu; **Users** page (Admin): add, role, switch off, reset password, always ≥1 active Admin. Cashier sees only Sale, Invoices, Returns, Customers & Udhaar (can't delete customers). Each sale records the cashier name. Passwords: salted PBKDF2-SHA256.

**Licensing (approved plan)**
- **First start (anyone, no code):** business details (name, owner, address, city, phone, email, NTN/CNIC, STRN, province) + Admin login → **15-day trial** starts.
- Business details then **locked**; only "developer can change them. **FBR tokens** too. Both are inside **Developer tools** (code asked first), together with Developer contact and **Reset all data**.
- Admin sees "Trial version – X days left" strip; **popup in the last 3 days**. After expiry: selling/data entry blocked; Admin can open Invoices, Reports, Backup; everyone sees "contact the developer (0339-6225420)".
- **Settings → Licence:** status, Installation ID (copy/send/WhatsApp developer), paste key → Activate, "Registered to <shop name>".
- Keys: ECDSA P-256 signed, bound to Installation ID (from Windows MachineGuid / Android ID): **lifetime, 1 year, until a date, extend trial 1–90 days**. One key per device.
- Trial dates in DB + Windows registry `HKCU\Software\RetailShopApp` / app preferences; clock set back is detected.
- Wording is **"Developer"** everywhere (the old word "Dealer" is gone from screens; old setting keys `DealerName/Phone/Email` are still used internally).

**Look & usability (2–6 Dec)** — see PROJECT.md 6g–6l.
- **Spatial UI theme** (6 Dec, after the daisyUI Spatial UI demo): grey-blue background with violet glow, frosted
  rounded cards, pill top bar (☰/back, shop › page, bell alerts, user initials), floating PC side menu with Tabler
  icons, cyan pill buttons, Inter font. Consecutive list rows are grouped in one card. All colours in `UI/Ui.cs`.
  Icon font = small subset `Resources/Fonts/TablerIcons.ttf` (metrics fixed: Windows ascent 900, head yMax 832 —
  if new icons are added, re-subset with pyftsubset and fix metrics again, or Android shows them out of place).
- Dashboard: greeting, New sale pill, 4 stat cards with trend (profit vs yesterday %), recent bills with payment
  dots, low stock. Sale: Cash/Udhaar/Bank choice + one "Pay Rs …" button; Enter adds exact barcode or top result;
  digit-only codes (6+) match exactly only; unknown code → Admin can add the product from Sale.
- **Phone camera scanning** (6 Dec): BarcodeScanning.Native.Maui 3.1.0 (ML Kit, Android only). Sale: continuous
  scanning; product form: scan into Barcode box. **Not yet tested on a real phone.**
- PC: only one running copy (`Platforms/Windows/SingleInstance.cs`). App name "My Store", Scanner app icon,
  window title = business name, business activity under the shop name, Developer tools (code first) with Reset all data.

**Step 5: Google Drive sync (built 6 Dec, needs the developer's Google setup to switch on)** — see PROJECT.md 5a.
First start: Start a new shop / Join an existing shop. Backup & Sync: sign in, status, devices, Check now, Turn off.
A device with its own data is backed up and replaced when it joins. Licence stays per device.
Google IDs come from GitHub secrets `GOOGLE_WINDOWS_CLIENT_ID`, `GOOGLE_WINDOWS_CLIENT_SECRET`, `GOOGLE_ANDROID_CLIENT_ID`.
**Not yet tested with real Google sign-in** (waiting for the setup).

**Reliability** — errors logged to `logs\app.log` next to `Shop.App.exe`; screen errors are shown instead of closing the app. Fixed: desktop crashed when opening Sale twice (WinUI re-parenting, COMException 0x800F1000).

## 7. Developer secrets (NOT in the repo)
On the developer's PC in `D:\Claude_Projects\retail_shop\developer\` (git-ignored):
`LicenceGenerator.exe`, `developer-private-key.pem` (keep a backup!), `developer-code.txt`.
The developer knows the code; never write it into the repo or docs. The app only stores its salted PBKDF2 hash
(200,000 rounds) and the public key (in `Data/Licence.cs`). The code was changed on 6 Dec 2026 (the developer chose it;
`developer-code.txt` on the PC must be updated by the developer — Claude does not write into `developer\`). Old `dealer\` folder can be deleted.

## 8. FBR decisions (step 4, not built yet)
- Use the **same method as Ayesha Garments** repo (https://github.com/Tajmalookcs/aysha_garments): PRAL Digital Invoicing API, base `https://gw.fbr.gov.pk`, sandbox `/di_data/v1/di/postinvoicedata_sb` (+ `validateinvoicedata_sb`), production without `_sb`, `Authorization: Bearer <token>`.
- Invoice type **Sale Invoice**; **no POS service fee**; retail scenarios SN026/SN027/SN028 (standard / 3rd Schedule / reduced).
- **Error codes: to be discussed with the user before building.**
- No "demo"/"not integrated" text anywhere about FBR; FBR is on only when a token is set.
- Already in place: product HS code, FBR unit, sale type, tax rate, printed retail price; customer buyer type/NTN/province; sale value excl. tax + sales tax per line; FBR status/number fields on Sale; QR + FBR logo printing when an FBR number exists.

## 9. Next steps (in order)
1. **In review (6 Dec):** Spatial UI theme (PC opens; Dashboard screenshot OK) + phone camera scanning — user to send
   Sale / scanner screenshots. Small polish noted: trend arrows on zero values, side-menu scrollbar, greeting name.
2. **Step 5 sync — switch on and test:** developer does `docs/GOOGLE-SETUP.md`, adds the 3 GitHub secrets, builds re-run;
   then PC turns on sync (becomes the shop), phone joins; test a sale on each.
3. **Step 4: FBR sending** — after the client approves (discuss error codes first): post invoices, offline queue + retry,
   store FBR number/status, sandbox → production, encrypt tokens.
4. **Ready for real shops:** Windows installer (instead of zip), real Android signing key, shop logo upload, optional online activation.

## 10. Open questions for the user
- Keep the word **"Udhaar"**, or use "Credit" / "Khata"?
- Receipt printer model (58 or 80 mm) — not tested on real hardware yet.
- Multi-counter cash: separate drawer per counter, or counted together at Main Counter?
- Phone also does billing, or mainly reports? (App supports both.)
- FBR error-code handling (step 4).

## 11. Current state on the developer's PC
- 6 Dec (later): chat linked to the PC again. Source files in `D:\Claude_Projects\retail_shop` copied up to main;
  remote tools cannot write `.git\` or `.github\`, so the user runs `git fetch origin && git reset --hard origin/main`
  once to finish (safe: developer\, dealer\ are ignored; build\preview.keystore is identical).
- No `device_bash` on this link: compare files by size, stage same-size app files and compare bytes, then copy
  changed files with device_commit_files (stage first, pass expectedMtimeMs).
- First PC run of the Spatial UI build crashed on start (0x800F0902, per-box text-box resources). Fixed: colours
  moved to `Platforms/Windows/App.xaml`, `StyleSafely` guard in `MauiProgram.cs`.
- 6 Dec: the PC was re-registered in Claude (new device identity), so the old chat could no longer write to it.
  Latest PC update was sent as `RetailShop-update-camera-2026-12-06.zip` (unzip into RetailShop-desktop-preview).
  Project folder: run `git fetch origin && git reset --hard origin/main` to sync with GitHub.
- Updating the PC directly: link the chat to this computer, then copy only changed files (compare SHA-256 with the
  previous build) into `RetailShop-desktop-preview` with the app closed.
- Earlier "App not installed" on Android was caused by changing signing keys; fixed with a fixed preview key (uninstall once, then updates install over it).
