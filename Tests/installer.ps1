#requires -Version 7
<#
Installs and uninstalls a built VuneStrap.exe next to a made-up Fishstrap.
Usage (GitHub Actions only): ./Tests/installer.ps1 -Exe path\to\VuneStrap.exe
#>
param([Parameter(Mandatory)][string]$Exe)

$ErrorActionPreference = 'Stop'

# this installs, uninstalls and edits the Roblox links in the registry, so it must only ever run on a throwaway machine
if ($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted') { throw 'installer.ps1 only runs on GitHub''s own machines: it installs, uninstalls and edits registry links.' }

$Exe = (Resolve-Path $Exe).Path

$base = Join-Path $env:LOCALAPPDATA 'VuneStrap'
$app = Join-Path $base 'VuneStrap.exe'
$fishstrap = Join-Path $env:LOCALAPPDATA 'Fishstrap'
$fishstrapExe = Join-Path $fishstrap 'Fishstrap.exe'
$marker = Join-Path $env:LOCALAPPDATA 'Roblox\vunestrap-test-marker.txt'
$uninstall = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall'
$startMenu = Join-Path ([Environment]::GetFolderPath('StartMenu')) 'Programs\VuneStrap.lnk'
$desktop = Join-Path ([Environment]::GetFolderPath('DesktopDirectory')) 'VuneStrap.lnk'

if ((Test-Path $base) -or (Test-Path $fishstrap)) { throw 'VuneStrap or Fishstrap is already here, so this is not a clean machine.' }

function Assert([bool]$Condition, [string]$What) {
    if (-not $Condition) { throw "FAIL: $What" }
    Write-Host "ok: $What"
}

function Show-Log {
    $log = Get-ChildItem "$base\Logs\*.log", "$env:TEMP\VuneStrap\Logs\*.log" -ErrorAction SilentlyContinue |
        Sort-Object LastWriteTime | Select-Object -Last 1

    if ($log) { Write-Host "--- $($log.FullName)"; Get-Content $log.FullName | Write-Host }
    else { Write-Host 'no log file found' }
}

# -quiet suppresses message boxes, but anything that still opens a dialog would hang forever without the timeout
function Invoke-App([string]$Path, [string[]]$Arguments) {
    Start-Sleep -Seconds 1 # log names only go down to the second, and a second run with the same name quits
    $process = Start-Process $Path -ArgumentList $Arguments -PassThru
    $null = $process.Handle # without this ExitCode stays empty

    if (-not $process.WaitForExit(90000)) {
        $process.Kill($true)
        Show-Log
        throw "FAIL: '$Arguments' did not finish in 90 seconds"
    }

    if ($process.ExitCode -ne 0) { Show-Log }
    Assert ($process.ExitCode -eq 0) "'$Arguments' exited with 0 (got $($process.ExitCode))"
}

# the exe deletes itself after it has exited
function Wait-SelfDelete {
    $deadline = (Get-Date).AddSeconds(60)
    while ((Test-Path $app) -and (Get-Date) -lt $deadline) { Start-Sleep -Milliseconds 500 }

    if (Test-Path $app) { Show-Log }
    Assert (-not (Test-Path $app)) 'the installed exe is gone'
}

function Set-Value([string]$SubKey, [string]$Value, [string]$Name = '') {
    $key = [Microsoft.Win32.Registry]::CurrentUser.CreateSubKey($SubKey)
    $key.SetValue($Name, $Value)
    $key.Dispose()
}

function Get-Value([string]$SubKey) {
    $key = [Microsoft.Win32.Registry]::CurrentUser.OpenSubKey($SubKey)
    if (-not $key) { return $null }
    $value = $key.GetValue('')
    $key.Dispose()
    return $value
}

$playerLinks = 'roblox', 'roblox-player'
$studioLinks = 'roblox-studio', 'roblox-studio-auth', 'Roblox.Place'

function Get-LinkCommand([string]$Link) { Get-Value "Software\Classes\$Link\shell\open\command" }

# what each bootstrapper registers, see WindowsRegistry.cs
function Set-Links([string]$Handler, [string[]]$Links) {
    foreach ($link in $Links) {
        $mode = if ($link -in $playerLinks) { 'player' } else { 'studio' }
        Set-Value "Software\Classes\$link\shell\open\command" "`"$Handler`" -$mode `"%1`""
    }
}

function Get-Snapshot([string]$Folder) {
    (Get-ChildItem $Folder -Recurse -File -Force | Sort-Object FullName |
        ForEach-Object { "$($_.FullName) $((Get-FileHash $_.FullName).Hash)" }) -join "`n"
}

function Assert-OthersUntouched {
    Assert ((Get-Snapshot $fishstrap) -eq $fishstrapBefore) 'the Fishstrap folder is unchanged'
    Assert ((Get-Content $marker -Raw) -eq 'login and settings') 'the shared Roblox folder is untouched'
}

function Uninstall-App {
    New-Item -Force "$base\Versions\version-made-up\RobloxPlayerBeta.exe" -Value 'not a real program' | Out-Null
    Invoke-App $app '-uninstall', '-quiet'
    Wait-SelfDelete
    Assert (-not (Test-Path "$uninstall\VuneStrap")) 'the uninstall key is gone'
    Assert (-not (Test-Path 'HKCU:\Software\VuneStrap')) 'the API key is gone'
    Assert (-not (Test-Path $startMenu)) 'the start menu shortcut is gone'
    Assert (-not (Test-Path $desktop)) 'the desktop shortcut is gone'
    # -quiet keeps the user's data, so the folder itself stays (removing data is covered by InstallerTests)
    Assert (Test-Path "$base\Settings.json") 'Settings.json is kept'
    Assert (-not (Test-Path "$base\Versions")) 'no Roblox versions are left'
    Assert (-not (Test-Path "$base\State.json")) 'State.json is gone'
}

Write-Host '--- scene: a Fishstrap install and a Roblox folder'
Assert (-not (Test-Path "$uninstall\roblox-player") -and -not (Test-Path "$uninstall\roblox-studio")) 'stock Roblox is not installed on this machine'

New-Item -ItemType Directory -Force "$fishstrap\Modifications\content", (Split-Path $marker) | Out-Null
Set-Content $fishstrapExe 'not a real program'
Set-Content "$fishstrap\Settings.json" '{"ConfirmLaunches":false,"BootstrapperTitle":"Fishstrap","MadeUpSetting":1}'
Set-Content "$fishstrap\Modifications\content\mod.txt" 'a mod'
Set-Content $marker 'login and settings' -NoNewline

$fishstrapKey = 'Software\Microsoft\Windows\CurrentVersion\Uninstall\Fishstrap'
Set-Value $fishstrapKey 'Fishstrap' 'DisplayName'
Set-Value $fishstrapKey $fishstrap 'InstallLocation'
Set-Links $fishstrapExe ($playerLinks + $studioLinks)
Set-Value 'Software\Classes\.rbxl' 'Roblox.Place'
Set-Value 'Software\Classes\.rbxlx' 'Roblox.Place'

$fishstrapBefore = Get-Snapshot $fishstrap

Write-Host '--- install'
Invoke-App $Exe '-quiet'

Assert (Test-Path $app) 'the exe is installed'
Assert ((Get-FileHash $app).Hash -eq (Get-FileHash $Exe).Hash) 'the installed exe is the built one'

$settings = Get-Content "$base\Settings.json" -Raw | ConvertFrom-Json
Assert ($settings.ConfirmLaunches -eq $false) 'a setting came along from Fishstrap'
Assert ($settings.BootstrapperTitle -eq 'VuneStrap') 'the title was renamed'
Assert ((Get-Content "$base\Modifications\content\mod.txt" -Raw) -eq (Get-Content "$fishstrap\Modifications\content\mod.txt" -Raw)) 'the mod came along from Fishstrap'

$key = Get-ItemProperty "$uninstall\VuneStrap"
Assert ($key.DisplayName -eq 'VuneStrap') 'DisplayName'
Assert ((Get-Item $Exe).VersionInfo.FileVersion.StartsWith($key.DisplayVersion)) "DisplayVersion $($key.DisplayVersion) matches the exe"
Assert ($key.InstallLocation -eq $base) 'InstallLocation'
Assert ($key.Publisher -eq '0vrc') 'Publisher'
Assert ($key.UninstallString -eq "`"$app`" -uninstall") 'UninstallString'
Assert ($key.QuietUninstallString -eq "`"$app`" -uninstall -quiet") 'QuietUninstallString'
Assert ((Get-ItemPropertyValue 'HKCU:\Software\VuneStrap' ApplicationPath) -eq $app) 'API key ApplicationPath'
Assert (Test-Path $startMenu) 'the start menu shortcut exists'
Assert (Test-Path $desktop) 'the desktop shortcut exists'

foreach ($link in $playerLinks) { Assert ((Get-LinkCommand $link) -eq "`"$app`" -player `"%1`"") "$link points at VuneStrap" }
Assert-OthersUntouched

Write-Host '--- uninstall: links go back to Fishstrap'
# a quiet install only takes the player links, take the Studio ones as the first Studio launch would
Set-Links $app $studioLinks
Uninstall-App

foreach ($link in $playerLinks) { Assert ((Get-LinkCommand $link) -eq "`"$fishstrapExe`" -player `"%1`"") "$link is back at Fishstrap" }
foreach ($link in $studioLinks) { Assert ((Get-LinkCommand $link) -eq "`"$fishstrapExe`" -studio `"%1`"") "$link is back at Fishstrap" }
Assert ((Get-Value 'Software\Classes\.rbxl') -eq 'Roblox.Place') '.rbxl still opens Roblox places'
Assert-OthersUntouched

Write-Host '--- reinstall over the settings that were kept, then uninstall while another app owns the links'
$settings.BootstrapperTitle = 'My own title'
$settings | ConvertTo-Json -Depth 10 | Set-Content "$base\Settings.json"
Invoke-App $Exe '-quiet'
Assert (Test-Path $app) 'the exe is installed again'
Assert ((Get-Content "$base\Settings.json" -Raw | ConvertFrom-Json).BootstrapperTitle -eq 'My own title') 'a reinstall keeps the settings instead of importing again'

$other = 'C:\Other\Other.exe'
Set-Links $other ($playerLinks + $studioLinks)
Uninstall-App

foreach ($link in $playerLinks) { Assert ((Get-LinkCommand $link) -eq "`"$other`" -player `"%1`"") "$link is left alone" }
foreach ($link in $studioLinks) { Assert ((Get-LinkCommand $link) -eq "`"$other`" -studio `"%1`"") "$link is left alone" }
Assert-OthersUntouched

Write-Host 'All installer checks passed.'
