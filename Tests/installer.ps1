#requires -Version 7
<#
Installs, uninstalls and updates a built VuneStrap.exe next to a made-up Fishstrap, then starts the real Roblox with it, and a stand-in that acts out a game.
Usage (GitHub Actions only): ./Tests/installer.ps1 -Exe path\to\VuneStrap.exe -OlderExe path\to\older\VuneStrap.exe
#>
param([Parameter(Mandatory)][string]$Exe, [Parameter(Mandatory)][string]$OlderExe)

$ErrorActionPreference = 'Stop'

# this installs, uninstalls and edits the Roblox links in the registry, so it must only ever run on a throwaway machine
if ($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted') { throw 'installer.ps1 only runs on GitHub''s own machines: it installs, uninstalls and edits registry links.' }

$Exe = (Resolve-Path $Exe).Path
$OlderExe = (Resolve-Path $OlderExe).Path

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
    if (-not $Condition) {
        Show-Log
        Write-Host "FAIL: $What"
        [Environment]::Exit(1) # after a throw, the thread that plays GitHub would keep this alive
    }

    Write-Host "ok: $What"
}

function Show-Log {
    # an update has two
    Get-ChildItem "$base\Logs\*.log", "$env:TEMP\VuneStrap\Logs\*.log" -ErrorAction SilentlyContinue |
        Sort-Object LastWriteTime | Select-Object -Last 2 |
        ForEach-Object { Write-Host "--- $($_.FullName)"; Get-Content $_.FullName | Write-Host }
}

# -quiet suppresses message boxes, but anything that still opens a dialog would hang forever without the timeout
function Invoke-App([string]$Path, [string[]]$Arguments, [int]$Seconds = 90) {
    Start-Sleep -Seconds 1 # log names only go down to the second, and a second run with the same name quits
    $process = Start-Process $Path -ArgumentList $Arguments -PassThru
    $null = $process.Handle # without this ExitCode stays empty

    if (-not $process.WaitForExit($Seconds * 1000)) {
        $process.Kill($true)
        Assert $false "'$Arguments' finished in $Seconds seconds"
    }

    Assert ($process.ExitCode -eq 0) "'$Arguments' exited with 0 (got $($process.ExitCode))"
}

function Wait-For([scriptblock]$Condition, [int]$Seconds, [string]$What) {
    $deadline = (Get-Date).AddSeconds($Seconds)
    while (-not ($met = [bool](& $Condition)) -and (Get-Date) -lt $deadline) { Start-Sleep -Milliseconds 500 }

    Assert $met $What
}

# the exe deletes itself after it has exited
function Wait-SelfDelete { Wait-For { -not (Test-Path $app) } 60 'the installed exe is gone' }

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

Write-Host '--- an older version updates itself and installs Roblox'
# the updater asks GitHub for the latest release, and this one isn't published yet: so this machine answers as api.github.com
$certificate = New-SelfSignedCertificate -DnsName api.github.com -CertStoreLocation Cert:\LocalMachine\My
$trusted = [Security.Cryptography.X509Certificates.X509Store]::new('Root', 'LocalMachine')
$trusted.Open('ReadWrite')
$trusted.Add($certificate)
$trusted.Close()
netsh http add sslcert ipport=0.0.0.0:443 certhash=$($certificate.Thumbprint) "appid={$(New-Guid)}"
Add-Content "$env:SystemRoot\System32\drivers\etc\hosts" "`r`n127.0.0.1 api.github.com"

$github = [Net.HttpListener]::new()
$github.Prefixes.Add('https://api.github.com/')
$github.Start()
$null = Start-ThreadJob -ArgumentList $github, $Exe, "v$($key.DisplayVersion)" {
    param($GitHub, $Exe, $Tag)

    while ($true) {
        $context = $GitHub.GetContext()

        if ($context.Request.Url.AbsolutePath -eq '/VuneStrap.exe') { $body = [IO.File]::ReadAllBytes($Exe) }
        else { $body = [Text.Encoding]::UTF8.GetBytes((@{ tag_name = $Tag; assets = @(@{ browser_download_url = 'https://api.github.com/VuneStrap.exe' }) } | ConvertTo-Json -Depth 5)) }

        $context.Response.OutputStream.Write($body, 0, $body.Length)
        $context.Response.Close()
    }
}

Invoke-App $OlderExe '-quiet'
Assert ((Get-ItemPropertyValue "$uninstall\VuneStrap" DisplayVersion) -eq '0.9.0') 'version 0.9.0 is installed'

Invoke-App $app '-player', '-quiet', '-nolaunch'
Wait-For { -not (Get-Process VuneStrap*) } 300 'the new version is done'
Assert ((Get-FileHash $app).Hash -eq (Get-FileHash $Exe).Hash) 'the new version took the place of the old one'
Assert ((Get-ItemPropertyValue "$uninstall\VuneStrap" DisplayVersion) -eq $key.DisplayVersion) "DisplayVersion went up to $($key.DisplayVersion)"
Assert ((Get-Content "$base\Settings.json" -Raw | ConvertFrom-Json).BootstrapperTitle -eq 'My own title') 'an update keeps the settings'

$roblox = Get-ChildItem "$base\Versions\*\RobloxPlayerBeta.exe"
Assert (@($roblox).Count -eq 1) "Roblox is installed in $($roblox.Directory.Name)"
Assert ((Get-AuthenticodeSignature $roblox).SignerCertificate.Subject -like '*Roblox Corporation*') 'its exe is signed by Roblox'
$github.Stop()

Write-Host '--- Roblox upgrades off keeps the installed version, on moves to the newest'
function Set-UpdateRoblox([bool]$Value) {
    Get-Content "$base\Settings.json" -Raw | ConvertFrom-Json |
        Add-Member UpdateRoblox $Value -Force -PassThru | ConvertTo-Json -Depth 10 | Set-Content "$base\Settings.json"
}

function Get-RobloxFolders { (Get-ChildItem "$base\Versions\*\RobloxPlayerBeta.exe").Directory.Name -join ', ' }
function Get-PlayerVersion { (Get-Content "$base\RobloxState.json" -Raw | ConvertFrom-Json).Player.VersionGuid }

# Roblox's server doesn't know this version and answers 403 for it
$newest = $roblox.Directory.Name
$old = 'version-0000000000000000'
function Set-OldVersion {
    Rename-Item $roblox.Directory $old
    $state = Get-Content "$base\RobloxState.json" -Raw | ConvertFrom-Json
    $state.Player.VersionGuid = $old
    $state | ConvertTo-Json -Depth 10 | Set-Content "$base\RobloxState.json"
}
Set-OldVersion

# a new file, so it can only be in Roblox's folder if this run applied the mods
$mod = "$base\Modifications\content\vunestrap-test-upgrades.txt"
Set-Content $mod 'a new mod'
Set-UpdateRoblox $false
Invoke-App $app '-player', '-quiet', '-nolaunch'
Assert ((Get-RobloxFolders) -eq $old) "with upgrades off only the old version is installed (got $(Get-RobloxFolders))"
Assert ((Get-PlayerVersion) -eq $old) 'RobloxState.json still names the old version'
Assert (Test-Path "$base\Versions\$old\content\vunestrap-test-upgrades.txt") 'the mod arrived in the old version'

Invoke-App $app '-player', '-quiet', '-nolaunch', '-force'
Assert (Test-Path "$base\Versions\$old\RobloxPlayerBeta.exe") "a forced reinstall doesn't delete a version that Roblox no longer offers"

Remove-Item "$base\Versions\$old\RobloxPlayerBeta.exe"
Invoke-App $app '-player', '-quiet', '-nolaunch' -Seconds 300
Assert ((Get-RobloxFolders) -eq $newest) "without RobloxPlayerBeta.exe the newest version is installed instead (got $(Get-RobloxFolders))"

Set-OldVersion
Set-UpdateRoblox $true
# unpacks all of Roblox again
Invoke-App $app '-player', '-quiet', '-nolaunch' -Seconds 300
Assert ((Get-RobloxFolders) -eq $newest) "with upgrades on only the newest version is installed (got $(Get-RobloxFolders))"
Assert (-not (Test-Path "$base\Versions\$old")) 'the old version folder is gone'
Assert ((Get-PlayerVersion) -eq $newest) 'RobloxState.json names the newest version'
Assert (Test-Path $roblox) 'the newest Roblox is back where it was'
Remove-Item $mod

Write-Host '--- start Roblox, with GitHub out of reach'
Start-Process $app '-player'
Wait-For { Select-String "$base\Logs\*.log" -Pattern 'Started Roblox \(PID' -Quiet } 120 'VuneStrap started Roblox'
Wait-For { -not (Get-Process VuneStrap*) } 60 'VuneStrap closed after that'

Write-Host '--- a game'
# Roblox closes itself on these machines, when Fishstrap starts it too. This takes its place: a window, and the log lines of someone who joins and leaves.
$game = Join-Path $env:RUNNER_TEMP 'game.cs'
Set-Content $game @'
using System;
using System.IO;
using System.Threading;
using System.Windows.Forms;

static class Game
{
    static void Play()
    {
        string log = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Roblox\logs\0.1.0.1_20260101T000000Z_Player_TEST_last.log");

        foreach (string line in new[] {
            "[FLog::Output] ! Joining game '11111111-2222-3333-4444-555555555555' place 1818 at 10.0.0.1",
            "[FLog::GameJoinLoadTime] Report game_join_loadtime: placeid:1818, universeid:13058, userid:1",
            "[FLog::Network] serverId: 10.0.0.1|5000",
            "[FLog::Network] Time to disconnect replication data: 1" })
        {
            File.AppendAllText(log, "2026-01-01T00:00:00.000Z,0.1,1,6 " + line + "\n");
            Thread.Sleep(4000);
        }

        Environment.Exit(0);
    }

    static void Main()
    {
        var window = new Form { Text = "Roblox" };
        window.Shown += delegate { new Thread(Play).Start(); };
        Application.Run(window);
    }
}
'@
& "$env:SystemRoot\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe "/out:$($roblox.FullName)" $game
Assert ($LASTEXITCODE -eq 0) 'the stand-in for Roblox is in place'

Start-Process $app '-player'
Wait-For { (Get-CimInstance Win32_Process -Filter "Name = 'VuneStrap.exe'").CommandLine -like '*-watcher*' } 60 'VuneStrap watches the game'
Wait-For { Select-String "$base\Logs\*.log" -Pattern 'Joined Game \(1818/' -Quiet } 60 'it sees the player join'
Wait-For { Select-String "$base\Logs\*.log" -Pattern 'Disconnected from Game' -Quiet } 60 'it sees the player leave'
Wait-For { -not (Get-Process VuneStrap*) } 60 'it closes after the game'

Uninstall-App
Assert-OthersUntouched

Write-Host 'All installer checks passed.'
