# Retail Shop

A retail shop management system (POS) for Windows and Android, built with C# and .NET MAUI.

- Billing, stock, customers & udhaar, expenses and reports
- Works offline on both PC and phone
- Syncs automatically through Google Drive

**Stack:** C# + .NET MAUI (desktop and Android), SQLite + EF Core (data), QuestPDF (reports), Google Drive API (sync).

## Docs
- [Project document — all decisions](docs/PROJECT.md)
- [Changelog & discussion log](docs/CHANGELOG.md)

## Getting started (Windows)
1. Install [Visual Studio 2026](https://visualstudio.microsoft.com/) with the **.NET Multi-platform App UI development** workload (includes the .NET 10 SDK and Android SDK).
2. Clone this repo and run once in PowerShell from the repo folder:
   ```powershell
   ./setup.ps1
   ```
   This creates the MAUI app (`src/Shop.App`), the solution file, and links the projects.
3. Open `RetailShop.sln` in Visual Studio and run on **Windows Machine** or an **Android** emulator/phone.

## Structure
```
docs/            decisions and change log
src/Shop.Core/   models and business rules
src/Shop.Data/   EF Core + SQLite database
src/Shop.App/    MAUI app (Windows + Android)
```
