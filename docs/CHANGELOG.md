# Changelog & Discussion Log

Newest entries at the top. Each entry records what was discussed or changed.

## 2026-12-06

### Step 5: Google Drive sync PC ↔ phone (approved plan; done before FBR)
- **Backup & Sync** (Admin): *Sign in with Google and turn on sync*. Shows On / Problem, the Google account,
  last synced, changes waiting to send, the shop's devices (prefix, last seen), *Check now* and *Turn off on this device*.
- **First start** now asks: **Start a new shop** (the usual setup) or **Join an existing shop** (sign in with the shop's
  Gmail → shop found → *Download and open* → log in with the usual username and password).
- A device that already has data and signs in to a shop: warning card, automatic backup
  (`Documents\RetailShop\Backups` on PC), then its data is replaced by the shop's.
- Sync rounds every minute while open, right after a sale, when the internet returns; Android also in the background
  (~15 min). Dashboard refreshes when bills/stock arrive from the other device. Bell alert if sync fails for over an hour.
- Purchase numbers now carry the device prefix (`P-C1-0001`).
- New: `src/Shop.Data/Sync/` (engine, Drive REST store, Google sign-in), `src/Shop.App/Data/Sync/`, Backup & Sync page,
  Join page, Android background worker and sign-in callback, `tests/SyncCheck` + "Sync check" workflow (29 checks),
  "Build check (branches)" workflow (builds PC + Android on work branches without publishing),
  `docs/GOOGLE-SETUP.md` (developer's one-time Google setup), `docs/privacy.md`.
- Settings table has an `UpdatedAt` column (added automatically on start).
- **Needs the developer's Google setup** before sign-in works; until then Backup & Sync says it is not set up.

### Developer code changed
- New developer code chosen by the developer (not written anywhere in the repo). Check is now PBKDF2-SHA256 with
  200,000 rounds instead of one SHA-256, so it is much harder to guess from the public code. The old code stops working.

### Fix: PC app would not open after the Spatial UI update (approved plan)
- Cause: the new theme changed three focus/hover colours on every text box, and Windows refused it
  (COMException 0x800F0902 in `MauiProgram.cs`) while building the first screen, so no window appeared.
  The phone was not affected (that code is Windows-only).
- Fix: the three colours (no grey box on hover/focus, no focus border) are now set once for the whole app in
  `Platforms/Windows/App.xaml`. The per-box code only removes the border and background.
- Safety net: look-only tweaks (text boxes, pickers, icon padding) run through `StyleSafely` — if the platform
  ever refuses one, it is written to `logs\app.log` once and the app opens with the default look.
- Same day: project folder on the PC brought up to GitHub main (source files copied; `.git` and `.github` need
  `git fetch origin && git reset --hard origin/main` on the PC, remote tools can't write there).

### Phone camera barcode scanning (approved plan)
- **Sale screen (phone):** camera button in the search pill opens a full-screen scanner (frame, torch, close).
  It keeps scanning: each known barcode is added to the cart, the strip shows "Sugar 1kg added · qty 2" and the
  bill total; the same code counts again only after 1.5 s; beep + vibration per item; **Done** returns to the cart.
  An unknown code closes the camera and shows "Barcode … not found" (Admin: "Add new product with this barcode").
- **Product form (phone):** camera button inside the Barcode box: one scan fills it; warns if another product
  already has that barcode.
- Library: BarcodeScanning.Native.Maui 3.1.0 (MIT, Google ML Kit), Android only — the PC keeps the USB scanner.
  Codes: EAN-13/8, UPC-A/E, Code 128, Code 39, QR. Camera permission asked once, with help text if refused.
- Fix: "Bank/Wallet" now fits inside its pill on the phone.

### New look: "Spatial UI" theme (approved plan, after the daisyUI Spatial UI demo)
- **Background:** soft grey-blue with a violet glow behind every screen (also the login screen).
- **Frosted floating cards** with very round corners (22) and a soft halo instead of hard borders.
  Rows that follow each other now share **one card with thin lines** between them (more rows on screen).
- **Pill top bar** on every screen: ☰ menu (phone) or ← back, shop › page, **bell** (low stock and licence
  alerts, red dot when something needs attention) and the **user's initials** (change password / log out).
  The old blue title bar is gone.
- **PC side menu** floats as its own rounded glass panel; every item has an **icon**; the open page is a white pill.
- **Buttons:** main buttons are **cyan pills**, others are outline pills. Chips (Today / Week…) are pills too.
- **Dashboard:** greeting by time of day with the user's name, cyan **New sale** pill, four stat cards with a
  small trend line (bills today, **profit vs yesterday %**, bank and petty cash, customers who owe),
  quick-action pills, **Recent bills** card with payment-colour dots, **Low stock** card.
- **Sale screen:** cyan-edged search pill, results in one card (top result highlighted cyan with "Enter ↵"),
  cart card with round − / + buttons, discount box, **Cash / Udhaar / Bank-Wallet** choice (Cash by default,
  back to Cash after every bill) and one **"Pay Rs …"** button showing the total. Hold / Resume as pills.
- **Fonts and icons:** Inter (SIL Open Font Licence) and a small set of Tabler Icons (MIT), licences in
  `docs/licences/`. Inputs have no platform border/underline any more (they sit in rounded boxes).
- Phone status bar matches the page colour with dark icons.
- Fix (same day): the icon font reported a huge line height (Windows ascent 8481), so on the phone the top bar
  and stat cards were very tall and the ☰ menu and bell icons were invisible. Font metrics corrected.
- Fix 2: icons now sit in a fixed square box, centred, with Android font padding off, so they always show.

## 2026-12-02

### Only one copy of the app on the PC (approved plan)
- Starting the app again while it is open no longer opens a second copy: the open window comes to the
  front (restored if minimised) and the new copy closes at once (`Platforms/Windows/SingleInstance.cs`,
  Windows lock per user). Logged as "Second start blocked". Android already re-opens the same app (SingleTop).

### Sale: Enter adds the searched item; unknown barcodes handled (approved plan)
- **Enter** in the Sale search box adds the item: exact barcode first, otherwise the **top result**
  (marked with a light blue highlight and "Enter ↵"). The box then clears and keeps the cursor for the next item.
- Results order: exact barcode → names starting with the text → names/barcodes containing it (A–Z).
- **Scanned code not found** (only digits, 6+): nothing is added, even if another barcode partly matches;
  red message "Barcode … not found", the code is selected so the next scan replaces it.
  Admin gets **"Add new product with this barcode"** (form pre-filled; after saving, back on Sale with the
  product in the cart). Cashier sees "Ask the Admin to add this product."
- Name with no match: "No product found for …". Out-of-stock items are added as before (warning badge).

### App icon "Scanner" and app name "My Store" (approved plan)
- New app icon (design G "Scanner"): sky blue with white scan corners, barcode and a gold scan line —
  PC exe / taskbar / window and phone home screen. The green cart icon is gone.
- Start-up (splash) screen is sky blue with the same scanner mark.
- App name is **My Store** (under the phone icon; PC window title before setup; test print; text sent with
  the Installation ID). After setup the PC window title still shows the business name.
  App ID unchanged, so the APK installs over the old one and keeps the data.
  Internal folders/keys (`Documents\RetailShop`, registry `RetailShopApp`) are unchanged.

### Trial fix, Developer tools, sky blue theme, compact screens (approved plan)
- **Trial no longer restarts** when the app is set up again on the same device: first-start setup keeps the
  earliest trial start date (database or registry / app preferences).
- **Developer tools** (Settings → Developer tools, also at the bottom of the Licence page): asks for the
  developer code once, then shows **Business details**, **FBR settings**, **Developer contact** and
  **Reset all data**. The old separate "Developer: …" buttons are removed; the forms no longer ask for the code.
- **Reset all data**: type RESET to confirm. A backup is made first (PC: `Documents\RetailShop\Backups`;
  phone: app folder + share sheet); if the backup fails nothing is deleted. Then all data is deleted and the
  app opens first-start setup. Switches: **Keep licence key** (on) and **Restart 15-day trial** (off).
  Developer contact is always kept. Invoice numbers start again at 0001.
- Licence key stays **in the database only** (decided: no second copy).
- **Sky blue light theme**: light blue side menu, blue buttons and top bar, soft blue-white background.
  All colours are now defined only in `UI/Ui.cs`.
- **Compact screens**: list rows are one line per title/subtitle (long text ends with "…"); on desktop the
  subtitle sits beside the title. Smaller menu items (34), buttons (42), inputs, headings and gaps.
- **Dashboard**: removed from the side menu; tap the **logo / shop name** at the top of the menu to open it.
  Its title is the **business name**. Cashier / other counter: the logo opens Sale.
- **Window title** (PC) is the **business name** instead of "Retail Shop" ("Retail Shop" only before setup).
  The name under the phone's app icon stays "Retail Shop" (fixed in the APK; to be decided for release).
- New **Business activity** field (e.g. General Store) in first-start setup and Developer tools → Business
  details. The side menu shows it under the shop name instead of "Single counter"
  (multiple counters: "General Store · Counter 2").

### Developer setup changes (approved plan)
- "Dealer" renamed to **Developer** everywhere (screens, messages, Licence page, generator, `developer` folder).
- **First start needs no code**: anyone (e.g. a demo user) enters business details (now also city and email) and creates the Admin login; the trial starts.
- **Business details locked** after setup; only "Developer: edit business details" (developer code) can change them.
- **FBR tokens** only via "Developer: FBR settings" (developer code).
- Developer contact **0339-6225420** shown on every installation, with a WhatsApp button.
- New key type: **extend trial** by 1–90 days.
- **Reminder popup** for the Admin in the last 3 days of the trial or a dated licence.
- Registered installations show **"Registered to <shop name>"**.

### Client setup, 15-day trial, registration (approved plan)
- First start of a new installation shows **Dealer Setup** (dealer setup code, client business details, client Admin login, dealer contact). The 15-day trial starts when it is finished.
- Admin sees "Trial version – X days left" at the top of screens; tap to open Settings → Licence.
- After the trial: selling and data entry are blocked; Admin can still see Invoices, Reports and Backup; everyone sees the dealer's contact.
- **Settings → Licence**: status, Installation ID (copy / send / WhatsApp the dealer), enter licence key, dealer can change the contact shown (needs the setup code).
- **LicenceGenerator.exe** (dealer only): makes lifetime / 1-year / until-date keys for an Installation ID and keeps a log (licences-issued.csv).
- Existing installations (already set up before this update) start their 15-day trial on first start of this version.
- Corrected the project note that said "no trial" — that rule was about FBR only.
- New working rule: plan first, wait for approval, then build everything in one update.

### Logins (users and roles)
- Login screen when the app opens, with **Remember me on this device** (logs in automatically next time until Log out).
- First run: create the **Admin** account (no default password).
- Two roles: **Admin** (everything) and **Cashier** (Sale, Invoices, Returns, Customers & Udhaar only; cannot delete customers).
- **Users** (Admin only): add users, change role, switch an account off, set a new password for a user who forgot it. There is always at least one active Admin.
- **Change password** and **Log out** at the bottom of the side menu for every user.
- Each sale records the cashier; it shows on the invoice, receipt and PDF.
- Passwords are stored only as salted PBKDF2-SHA256 hashes.
- Database upgrade on start-up adds new tables/columns to existing data automatically (no data loss when updating).

### Fixes
- Desktop app closed by itself: opening Sale (POS) a second time crashed on Windows. Fixed; errors now go to `logs/app.log` and the app stays open.
- Choosing "Microsoft Print to PDF" as the receipt printer made broken files (it was sent thermal-printer commands). PDF/XPS/OneNote/Fax printers are no longer offered as receipt printers; without a thermal printer, Print opens the receipt PDF to save or print on any printer.

## 2026-12-01

### Step 3: printing and export
- Receipt printing on thermal printers (ESC/POS), 58 mm or 80 mm paper. PC prints to any installed Windows printer; Android prints to a paired Bluetooth printer.
- Settings → Receipt printer: choose printer, Test print, paper width, "Print after each sale".
- Invoice: Print (thermal; if no printer chosen, opens the receipt PDF), Share PDF (phone) / Open PDF (PC).
- Receipts with an FBR invoice number print the FBR logo and QR code.
- Every report: Export PDF (A4, multi-page) and Export Excel. On PC files are saved in Documents\RetailShop and opened; on the phone the share sheet opens.
- PDF/Excel are made by small built-in writers (QuestPDF/ClosedXML don't run reliably on Android). Stack table updated.

### Step 1: database — everything is now saved
- Apps now use a real SQLite database; demo data removed. A new install starts empty with a "Welcome" guide.
- Settings → "Add sample products" (only while no products exist) adds 8 products, 2 customers, 2 suppliers, JazzCash/Easypaisa — never fake sales.
- New/changed: edit and delete for products, customers, suppliers, employees; edit bank accounts.
- Sale: barcode scanner support (Enter adds exact match), tap quantity to type it, pay by Cash / Udhaar / Bank-Wallet, Hold and Resume bills.
- Returns: pick a bill, then the item; refund by cash, reduce udhaar, or exchange.
- Cash in hand: real opening/closing; day-end closing records short/excess.
- Petty cash top-up comes from cash in hand; petty spending is recorded as an expense.
- Reports read real data; added Supplier balances, Purchases and Returns reports.
- Backup & Sync: "Backup now" saves a copy of the database to share or keep.
- Desktop side menu is now a fixed column (it no longer collapses on scaled screens).

### Desktop app + FBR fields
- Windows desktop preview from the same code: side menu always visible, wider screens (two-column Sale, 4 tiles per row). Download from Releases → "Desktop preview (latest)", unzip, run Shop.App.exe.
- FBR fields added to both apps: product HS code, FBR unit, sale type (standard / 3rd Schedule / reduced), tax rate, printed retail price; customer buyer type, NTN/CNIC, province; shop NTN, STRN, address, phone; Sandbox and Production tokens.
- FBR parts (tax breakdown, FBR invoice number, QR, FBR logo) appear only when a token is set. Preview does not send anything to FBR.
- New report: Sales tax register.

### FBR decisions
- FBR web addresses taken from Ayesha Garments (PRAL DI API, gw.fbr.gov.pk, sandbox and production).
- Invoice type: Sale Invoice. No POS service fee. Error codes discussed later.

### FBR POS integration rules
- Follow FBR's published Tier-1 POS format for retail shops.
- No demo/trial mode. Without a token the app works the same and never shows "not integrated".
- Integration turns on only with a Sandbox or Production token.

### Demo data, invoices, report previews
- Built-in demo data: 30 days of sample invoices (same every time), more expenses. Still no database.
- New **Invoices** screen (filter by period, payment, search); tap any bill to see the full invoice with items, totals, Print / Share PDF.
- After a sale, the invoice opens automatically.
- Reports now use the demo data and each report shows its table on screen before Export PDF / Excel.

### Android preview app
- Built a UI-only Android preview (`src/Shop.App`) to review screens before the database. Sample data only; nothing is saved after the app closes.
- Mock business name "Al-Noor Mart" and a mock logo (initials badge).
- All modules in the side menu; "Other counter" mode can be previewed from Settings.
- GitHub Actions builds the APK and publishes it to the **android-preview** release.

### Cash & Bank, counters
- Added Cash & Bank module: cash in hand with day-end closing, petty cash, bank accounts.
- Mobile wallets (JazzCash/Easypaisa) count as bank accounts.
- One counter → menu item "Sale (POS)". Multi-counter → one Main Counter, others named manually.
- Only the Main Counter sees everything.
- Agreed: discuss first, design/code only when asked.

### Menu sub-options
- Main menu items Products, Customers, Suppliers and Stock each get sub-options (Add Product, Add Customer, Add Supplier, Stock In, Total Stock, etc.). See PROJECT.md section 6.
- Design kept as is — no redesign.

### Repository set up
- Added `docs/PROJECT.md` (all decisions) and this log.
- Added `src/Shop.Core` (models) and `src/Shop.Data` (EF Core + SQLite).
- Added `setup.ps1` to create the MAUI app and solution on a Windows PC.

### Design
- Android screens: Home, New Sale, Products, Reports.
- Added desktop screens: Billing (POS) and Dashboard.
- Added logo area and a side menu bar with grouped modules (Sales, Stock, People, Money, System) on desktop; Android got a logo and a ☰ side menu.

### Scope
- Phase 1: 1 PC + 1 Android phone for small shops.
- Phase 2 (later): multiple counter PCs sharing SQL Server Express over LAN; 1–2 phones via Drive sync.

### Sync
- Decided: automatic sync via Google Drive API, no sync button.
- Live SQLite database must not be kept inside the Google Drive folder.
- Change files (JSON) per device in Drive `appDataFolder`; stock as movements; latest update wins for edits.

### Technology
- Chose C# because the team knows it well.
- Stack: C# + .NET MAUI, SQLite + EF Core, QuestPDF, Google Drive API.
- Considered Flutter, React Native + Electron, Kotlin Multiplatform — not chosen.
