# One-time setup: creates the .NET MAUI app and the solution, then links the projects.
# Run from the repository root:  ./setup.ps1
$ErrorActionPreference = "Stop"

if (-not (Test-Path "src/Shop.App")) {
    dotnet new maui -n Shop.App -o src/Shop.App
}

if (-not (Test-Path "RetailShop.sln")) {
    dotnet new sln -n RetailShop --format sln
}

dotnet sln RetailShop.sln add src/Shop.Core/Shop.Core.csproj src/Shop.Data/Shop.Data.csproj src/Shop.App/Shop.App.csproj

dotnet add src/Shop.App/Shop.App.csproj reference src/Shop.Core/Shop.Core.csproj src/Shop.Data/Shop.Data.csproj

dotnet add src/Shop.App/Shop.App.csproj package CommunityToolkit.Mvvm
dotnet add src/Shop.App/Shop.App.csproj package QuestPDF
dotnet add src/Shop.App/Shop.App.csproj package Google.Apis.Drive.v3

Write-Host "Done. Open RetailShop.sln in Visual Studio."
