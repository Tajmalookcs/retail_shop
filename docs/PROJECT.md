# Retail Shop System — Project Document

This file is the single place where we record **what we decided and why**.
Every change to the plan gets a dated entry in [`CHANGELOG.md`](CHANGELOG.md).

---

## 1. Goal

A complete retail shop management system (POS) for small shops in Pakistan:
billing, stock, customers/udhaar, expenses and reports, running on a **Windows PC**
and an **Android phone**, with data kept in sync automatically.

## 2. Technology (agreed)

> **C# + .NET MAUI** (desktop and Android), **SQLite + EF Core** (data),
> **QuestPDF** (reports), **Google Drive API** for automatic sync.

| Part | Choice | Notes |
|---|---|---|
| Language | C# (.NET 10 LTS) | Team already knows C# |
| UI | .NET MAUI + MVVM (CommunityToolkit.Mvvm) | One codebase for Windows + Android |
| Local database | SQLite via Entity Framework Core | Works fully offline |
| Reports (PDF) | Built-in PDF writer (`src/Shop.App/Export/PdfDoc.cs`) | QuestPDF does not run on Android, so we use our own small writer: same output on PC and phone |
| Excel export | Built-in xlsx writer (`Export/XlsxWriter.cs`) | No extra package, safe on Android |
| Charts | LiveCharts2 | |
| Receipt printing | ESC/POS (`Export/EscPos.cs`) | PC: any installed Windows printer (raw); Android: paired Bluetooth printer; 58/80 mm |
| Sync | Google Drive API (`Google.Apis.Drive.v3`) | Automatic, no sync button |
| Later (Phase 2) | SQL Server Express on main PC over LAN | Only the DB provider changes |

## 3. Phases

### Phase 1 — small shops (current)
- **1 Windows PC + 1 Android phone**
- SQLite on both devices, each works offline
- Automatic two-way sync through Google Drive

### Phase 2 — multi-counter (later)
- Several counter PCs in one shop share **SQL Server Express** on a main PC over the LAN (instant, no internet needed)
- Only the main PC syncs with Google Drive; phones (1–2) keep SQLite + Drive sync
- If the business grows to many branches, replace Drive sync with our own ASP.NET Core API

## 4. Rules we build in from day one (so Phase 2 is easy)
1. **GUID primary keys** on every table — records made on different devices never clash.
2. **Stock is stored as movements** (+10 purchased, −2 sold), never as one editable quantity. Current stock = sum of movements. Changes from two devices then add up correctly.
3. Every record has `CreatedAt`, `UpdatedAt` (UTC), `DeviceId` and `IsDeleted` (soft delete).
4. Every save also writes a row to the **`SyncOutbox`** table.
5. Data access only through **EF Core** (no SQLite-specific SQL).
6. **Invoice numbers carry a counter/device prefix**: `C1-0001` (PC counter 1), `A1-0001` (Android 1).
7. Sync logic lives in its own class/service, separate from the UI.

## 5. Sync design (Google Drive, automatic)
- Live database stays in the app's local folder — **never** inside a Google Drive sync folder (risk of corruption).
- Each device uploads its pending `SyncOutbox` rows as small JSON "change files" to the app's hidden Drive folder (`appDataFolder`).
- Each device downloads other devices' change files, applies them, and records which files it has processed.
- Triggers: internet comes back (`Connectivity.ConnectivityChanged`), a timer every 1–2 minutes while the app is open, and Android WorkManager in the background.
- Conflicts: stock merges naturally (movements); for edits to the same record, the latest `UpdatedAt` wins.
- Expected delay: about 1–2 minutes between PC and phone.

### 5a. Sync decisions (approved 6 Dec 2026, built in step 5)
- **Order changed:** Google Drive sync (step 5) is built **before** FBR sending (step 4). FBR waits for the client's approval.
- **Whose Google account:** each shop uses the **owner's own Gmail**, signed in on all its devices. The data lives in a
  hidden app folder of the owner's Drive (`drive.appdata`, the app sees nothing else). The developer never holds client data.
- **Start once, join everywhere else:** a shop is started on **one** device (PC or phone, whichever is first).
  Every other device **joins**: first start → "Join an existing shop", or Backup & Sync → sign in. A device that already
  has its own data is **backed up and replaced** (no merging, so no duplicate Cash in hand / Admin / products).
- **Licence stays one key per device** (Installation ID), as before. Trial is per device. A shop-wide licence was discussed and not chosen.
- **What syncs:** all records (products, stock, sales, returns, customers, suppliers, purchases, accounts, money,
  expenses, closings, employees, users and passwords) and the shop-wide settings (business details, receipt footer,
  FBR environment/tokens, developer contact). **Stays on each device:** licence and trial, printer, counter name and
  invoice prefix, number counters, "remember me".
- **Invoice prefix per device** from the shop's device list (C1, C2… PCs; A1, A2… phones). Purchase numbers now also
  carry it (`P-C1-0001`) so two devices never make the same number.
- **Files on Drive:** `shop.json` (shop id, name, latest full copy), `devices.json`, `c_<device>_<time>.json.gz`
  change files, `snapshot_<device>_<time>.json.gz` full copies (refreshed daily, previous one kept). Change files older
  than 30 days are removed once a newer full copy exists.
- **Rounds:** at start, every minute while the app is open, right after a sale, when the internet comes back;
  Android also about every 15 minutes in the background (WorkManager). The PC syncs while the app is open.
- **Conflicts:** newest `UpdatedAt` wins per record; stock and money add up (movements). One shared Cash in hand for now
  (separate drawers per counter = Phase 2 question).
- **Sign-in:** PC opens the normal browser (one-time local page 127.0.0.1); phone opens a browser tab
  (`com.tajmalookcs.retailshop:/oauth2redirect`). Tokens: Windows DPAPI / Android secure storage. Google IDs come from
  GitHub secrets at build time (`docs/GOOGLE-SETUP.md`), never from the code.
- **Bell alert** (Admin) when sync has not worked for over an hour (e.g. sign-in expired).
- Automatic test `tests/SyncCheck` (GitHub "Sync check"): pretend PC + 2 phones share a pretend Drive folder.

## 6. Modules (side menu)
| Group | Screens |
|---|---|
| Sales | Dashboard, Billing (POS), Returns |
| Stock | Products, Stock In, Purchases, Suppliers |
| People | Customers & Udhaar, Employees |
| Money | Expenses, Reports |
| System | Settings, Backup & Sync |

### Sub-options inside main menu items
Each main item opens a page with its own sub-options:
| Menu item | Sub-options |
|---|---|
| Products | Add Product, Product List, Categories |
| Customers | Add Customer, Customer List, Udhaar / Payments |
| Suppliers | Add Supplier, Supplier List |
| Stock | Stock In, Total Stock, Low Stock, Stock Adjustment |

The current screen designs stay as they are; sub-options are built as part of each module.

### Cash & Bank (agreed)
- **Cash in hand:** opening cash, cash from sales, cash paid out, day-end cash closing (expected vs counted).
- **Petty cash:** separate small fund with top-ups from main cash and running balance.
- **Bank accounts:** multiple accounts; **mobile wallets (JazzCash, Easypaisa) are treated as bank accounts**. Deposits, withdrawals, transfers between cash and bank.
- Customer/supplier payments by bank update the right balance automatically.
- Reports: daily cash book, bank statement per account, balance summary on dashboard.

### Counters (agreed)
- **One counter:** the billing menu item is named **"Sale (POS)"**.
- **Multiple counters:** one **Main Counter**; other counters get names typed by the owner (e.g. "Counter 2", "Front Desk").
- **Only the Main Counter can see everything** (all cash, bank balances, profit, reports). Other counters see only their own billing.

## 6b. Android preview (review stage)
- UI-only app in `src/Shop.App` with sample data — **no database yet**, nothing is saved.
- Purpose: review every screen and flow on a phone before we build the database.
- Download: repo → **Releases → "Android preview (latest)"** → `RetailShop-preview.apk` (allow "install unknown apps").
- Mock shop name "Al-Noor Mart" and mock logo until the real ones are provided.


## 6c. FBR POS integration (agreed)
- Retail shops follow FBR's **published Tier-1 POS integration** format.
- **FBR has no demo/test labels**: invoices never say "demo" or "not integrated". (This rule is about FBR only; the software's own 15-day trial is in section 6f.)
- FBR is **optional per shop**. If no token is entered, the app works exactly the same and
  **nothing anywhere says "not integrated"** (no banners, warnings or labels).
- Integration switches on **only** when a **Sandbox** or **Production** token is entered in Settings.
- When on: each counter has its FBR POS ID; products carry HS/PCT code and tax fields;
  each receipt is sent to FBR and prints the FBR invoice number, QR code and POS logo.
  Exact fields to be confirmed against the published POS format before building.

### FBR POS data format (from reading, 1 Dec 2026)
**How it works (FBR official overview, "Fiscalization Solution for Retailers"):** each counter is
registered as a POS on the FBR site; FBR's IMS fiscal component (SDC) is installed on the POS
computer or local network; the POS sends each invoice to it and gets back a **fiscal invoice
number**; the receipt must print the **fiscal number, a QR code made from it, and the FBR logo**.

**Invoice fields** (names as used in published POS data structures):
POSID, USIN (our bill no.), DateTime, BuyerName, BuyerNTN, BuyerCNIC, BuyerPhoneNumber,
TotalSaleValue, TotalTaxCharged, Discount, FurtherTax, TotalBillAmount, TotalQuantity,
PaymentMode, InvoiceType, RefUSIN (for returns), Items.

**Item fields:** ItemCode, ItemName, PCTCode (HS code), Quantity, SaleValue, TaxRate, TaxCharged,
Discount, FurtherTax, TotalAmount, InvoiceType, RefUSIN.

**Response:** InvoiceNumber (FBR fiscal number), Code, Response (message).

**Still to confirm from FBR's technical help pages / POS registration** (official page
help.fbr.gov.pk/?p=6148 could not be read automatically):
- Exact URLs: local IMS component and cloud Sandbox / Production
- PaymentMode codes (Cash, Card, …) and InvoiceType codes (New, Debit, Credit/return)
- POS service fee amount and how it is added to the bill
- Success / error codes

**Decided (1 Dec 2026):**
- **Web addresses: same as Ayesha Garments** (PRAL DI API, base `https://gw.fbr.gov.pk`)
  - Sandbox: `/di_data/v1/di/validateinvoicedata_sb`, `/di_data/v1/di/postinvoicedata_sb`
  - Production: `/di_data/v1/di/validateinvoicedata`, `/di_data/v1/di/postinvoicedata`
  - Header: `Authorization: Bearer <token>`
  - So the invoice JSON follows the Ayesha Garments (DI) format; retail sales to end consumers
    use FBR scenarios SN026 / SN027 / SN028 (standard rate, 3rd Schedule, reduced rate).
- **Invoice type: "Sale Invoice"** (returns later as notes).
- **No POS service fee.**
- **Success/error codes: to be discussed later.**

**What we add to our app for this:**
- Settings: FBR NTN, STRN, Sandbox/Production token, POS ID per counter
- Product: **PCT/HS code**, tax rate %, item code
- Invoice: sale value excl. tax, tax charged, further tax, payment mode, FBR invoice number, status
- Receipt: FBR invoice number + QR + FBR logo (only when a token is set)
- Returns: RefUSIN links back to the original bill
- Offline queue: send when internet returns

## 6d. Desktop preview
- Same code as Android, built for Windows: side menu always open, wider layouts.
- Download: repo → Releases → **"Desktop preview (latest)"** → unzip → run `Shop.App.exe`.

## 6e. Build plan (agreed 1 Dec 2026)
| Step | What | Status |
|---|---|---|
| 1 | Database (SQLite + EF Core): everything is saved | **Done – in review** |
| 2 | Every screen connected to the database | **Done with step 1** |
| 3 | Receipt printing (thermal), PDF / Excel export | **Done – in review** |
| 4 | FBR sending (Ayesha Garments method), offline queue, FBR no. + QR | Next |
| 5 | Google Drive sync between PC and phone | Planned |
| 6 | Logins: Admin / Cashier, remember me, change password, users | **Done – in review** (built before FBR, as agreed 2 Dec) |

### How data is stored (step 1)
- One SQLite file per device: `shop.db` in the app's private folder (path shown in Backup & Sync).
- Money: every place money is kept is an **account** (Cash in hand, Petty cash, banks, wallets).
  Every money movement is a **money entry** (+ in / − out); balance = opening + entries.
- Stock: **stock movements** only (opening, purchase, sale, return, adjustment).
- Udhaar balance = opening + udhaar sales − payments − udhaar returns.
- Supplier balance = opening + credit purchases − payments.
- Invoice numbers: device prefix (Settings) + running number, e.g. C1-0001.
- Database is created with EnsureCreated; on every start `SchemaUpgrade` adds any new tables/columns
  so updates keep existing data.
- FBR tokens are stored in the local database for now; they will be encrypted in step 4.

## 6f. First-start setup, 15-day trial and registration (approved 1 Dec 2026)
- **First start (anyone, no code)** — e.g. a shop that asks for a demo installs and sets up itself:
  business details (name, business activity, owner, address, city, phone, email, NTN/CNIC, STRN, province) and the
  Admin login. The **15-day trial** starts when setup is finished.
- **Business details are locked** after setup. Settings shows them read-only; only the developer can
  change them ("Developer: edit business details", needs the developer code).
- **FBR tokens** (Sandbox/Production) can only be set by the developer ("Developer: FBR settings").
- During the trial the Admin sees "Trial version – X days left" at the top of screens. Receipts are normal.
  In the **last 3 days** the Admin gets a reminder popup when the app opens.
- After the trial: login works, but **selling and data entry are blocked**; the Admin can still open
  Invoices, Reports and Backup. Everyone sees "Trial expired – contact the developer (0339-6225420)".
- **Registration**: the client sends the **Installation ID** (Settings → Licence: Copy / Send ID /
  WhatsApp the developer). The developer makes a key with **LicenceGenerator.exe**; the client pastes
  it and taps Activate. Registered installations show **"Registered to <shop name>"**.
- Key types: **lifetime**, **1 year**, **until a date**, and **extend trial by N days** (1–90).
  Signed with the developer's private key (ECDSA P-256), valid only for that Installation ID.
  **One key per device** (PC and phone each need their own). Reminder 15 days before a dated licence ends.
- Developer contact shown on every installation: **0339-6225420** (changeable per installation with the code).
- Installation ID comes from the device (Windows MachineGuid / Android ID): same device = same ID,
  even after reinstalling. Trial dates are kept in the database and a second place (Windows registry /
  app preferences), and moving the computer clock back is detected.
- **Same device set up again** (data deleted or reset): the trial continues from its first start date
  (earliest date in the database or the second store); it never starts again from day 1. *(2 Dec 2026)*
- The **licence key is kept in the database only** (no second copy): after a reinstall or deleting the data
  the client pastes the key again. A developer reset can carry it over ("Keep licence key"). *(2 Dec 2026)*
- Honest limit: offline protection stops normal users, not a determined expert. Online activation
  can be added later.
- **Developer code changed (6 Dec 2026)** to one chosen by the developer. Only a salted PBKDF2-SHA256 hash
  (200,000 rounds) is in the code; capital/small letters don't matter. The old code no longer works.
- **Developer secrets** (private key, developer code) are never in this repository. They live only on
  the developer's PC in `developer\` (git-ignored). Keep a backup of the private key: without it new
  keys can't be made.

## 6g. Developer tools (approved 2 Dec 2026)
- One **Developer tools** button (Settings, and bottom of the Licence page). It asks for the developer code
  first; only then are the developer screens shown: Business details, FBR settings, Developer contact,
  Reset all data.
- **Reset all data**: type RESET; automatic backup first (PC `Documents\RetailShop\Backups`, phone app folder +
  share); stop if the backup fails; delete the database; open first-start setup.
  Options: Keep licence key (default on), Restart 15-day trial (default off).
  Installation ID, device ID and developer contact stay.

## 6h. Look and layout (approved 2 Dec 2026)
- **Sky blue light theme** (option A): light blue side menu, blue (#1E6FD9) buttons/top bar, background #F5F8FC.
  Not green. All colours live only in `src/Shop.App/UI/Ui.cs`.
- **Compact**: list rows one line each for title and subtitle (cut with "…"), desktop shows the subtitle on
  the same line; menu items 34, buttons 42 high; smaller gaps — more rows on one screen.
- **No "Dashboard" menu item**: the logo / shop name at the top of the side menu opens it, and the Dashboard
  title is the business name. Cashier / other counters: the logo opens Sale.
- **Window title = business name** (PC). The **app name is "My Store"** (phone icon name, PC title before setup).
- **App icon: "Scanner"** (design G, 2 Dec 2026) — sky blue square, white scan corners and barcode, gold scan
  line. Same mark on the sky blue start-up screen. Files: `Resources/AppIcon`, `Resources/Splash`.
- **Business activity** (new business detail, locked like the others) is shown under the shop name in the
  side menu; with several counters it is followed by the counter name.

## 6i. Sale search and Enter (approved 2 Dec 2026)
- Enter adds: exact barcode, else the top result (highlighted, "Enter ↵"). Ranking: exact barcode, name
  starts with, name/barcode contains.
- Text of only digits (6+) is treated as a scanned barcode: **exact match only**, never a partial match.
  Not found → message; Admin can add a new product with that barcode straight from Sale; cashier can't.
- Out-of-stock items can still be sold (warning badge), same as tapping.

## 6j. One copy of the app (approved 2 Dec 2026)
- PC: one running copy per Windows user (both would write the same shop.db and could repeat invoice
  numbers). A second start brings the open window to the front and exits. Phone: Android SingleTop.

## 6k. Look: "Spatial UI" (approved 6 Dec 2026, replaces the sky blue theme of 6h)
- Client asked for a more modern, colourful look; chosen after the daisyUI Spatial UI demo
  (https://trends.daisyui.com/trend/spatial-ui/): grey-blue background #D9DFEA with a violet glow, frosted cards
  (radius 22, soft halo), pill top bar (menu/back, shop › page, bell alerts, user initials), floating side menu
  with icons on the PC, cyan #06B6D4 pill buttons, Inter font, Tabler icons.
- Colour only where it means something: payment dots (cash green, udhaar coral, bank violet), low-stock badge,
  red errors. Bright per-section icon colours were left out to match the demo.
- No live blur (MAUI can't blur on Windows/Android and cheap phones would slow down): see-through cards over the glow.
- Consecutive list rows are grouped into one card (BasePage.Add) — fewer shadows, more rows per screen.
- Sale screen: choose Cash / Udhaar / Bank-Wallet, then one "Pay Rs …" button (Cash is the default).
- Compact rows (6h), Enter-to-add (6i), app icon and "My Store" name (6h) unchanged.
- Windows text-box focus/hover colours are set once for the whole app in `Platforms/Windows/App.xaml`, never per
  box (per-box changes stopped the PC app from opening, 6 Dec). Look-only tweaks run through `StyleSafely`: if the
  platform refuses one it is logged and the app carries on with the default look.

## 6l. Camera scanning on the phone (approved 6 Dec 2026)
- BarcodeScanning.Native.Maui (MIT, Google ML Kit) for Android only; PC uses USB scanners.
- Sale: continuous scanning (camera stays open, 1.5 s repeat guard, beep/vibrate, Done). Unknown code → closes and
  uses the same "not found" flow as typing. Product form: single scan into the Barcode box with duplicate warning.

## 6a. Working rule (agreed 1 Dec 2026)
- We discuss and agree each part first. Designs or code are made only when asked.
- **Before any change, Claude writes a plan and waits for approval**, so everything needed goes
  into one build.
- Code that runs only on Windows (or only on Android) must be checked on that device before a step is called
  done: the Spatial UI build was only seen on the phone, and the PC version would not open (6 Dec).

## 7. Screen designs
Design canvas (Android + desktop): https://claude.ai/artifact/C9EbRmP878ALRXscR1TsAC

- **Android:** Home, New Sale, Products, Reports, Side menu
- **Desktop:** Billing (POS), Dashboard — both with logo area and side menu bar
- Logo is a placeholder until the shop's logo is provided.

## 8. What gets installed at the shop
- **PC:** the app installer (MSIX or setup .exe, .NET bundled), plus printer/scanner drivers if needed
- **Phone:** the APK (or Play Store)
- No separate database install — SQLite is inside the app
- Phase 2 only: SQL Server Express on the main PC

## 9. Repository layout
```
docs/            PROJECT.md (this file), CHANGELOG.md
src/Shop.Core/   models and business rules (shared)
src/Shop.Data/   EF Core DbContext for SQLite (shared)
src/Shop.App/    .NET MAUI app for Windows + Android (created by setup.ps1)
setup.ps1        one-time script to create the MAUI app and solution
```

## 10. Open questions
- Shop name and logo
- Will the Android phone also do billing, or mainly view reports? (Design currently supports both.)
- Tax/FBR invoice integration needed?
- Urdu language support in the UI and receipts?
