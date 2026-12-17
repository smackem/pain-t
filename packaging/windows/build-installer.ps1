# Builds a self-contained Windows x64 publish folder and, when Inno Setup is installed, an installer.
#   ./packaging/windows/build-installer.ps1 [-Version 1.0.0]
param([string]$Version = "1.0.0")
$ErrorActionPreference = "Stop"
$root = Resolve-Path (Join-Path $PSScriptRoot "../..")
$publish = Join-Path $root "artifacts/win-x64/publish"

dotnet publish (Join-Path $root "src/PainT.App/PainT.App.csproj") -c Release -r win-x64 --self-contained true `
  -p:DebugType=none -o $publish
if ($LASTEXITCODE -ne 0) { throw "publish failed" }

$iscc = Get-Command iscc.exe -ErrorAction SilentlyContinue
if (-not $iscc) {
  $candidate = "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe"
  if (Test-Path $candidate) { $iscc = Get-Item $candidate }
}
if ($iscc) {
  & $iscc.Source /DAppVersion=$Version /DPublishDir=$publish /DOutputDir=(Join-Path $root "artifacts") `
    (Join-Path $PSScriptRoot "PainT.iss")
  if ($LASTEXITCODE -ne 0) { throw "installer build failed" }
} else {
  Write-Warning "Inno Setup not found; creating a portable zip instead."
  Compress-Archive -Path "$publish/*" -DestinationPath (Join-Path $root "artifacts/PainT-$Version-win-x64.zip") -Force
}
