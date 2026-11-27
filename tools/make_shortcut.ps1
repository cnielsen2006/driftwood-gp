# Creates a "Driftwood GP" shortcut on the desktop that starts the built Windows player, with the game's icon.
#   powershell -ExecutionPolicy Bypass -File tools/make_shortcut.ps1
# The shortcut starts unity\Builds\Windows\DriftwoodGP.exe as it is: rebuild it first (F5 "Windows player" in VS Code, or bash tools/run.sh windows) after changing the game.
$root = Split-Path -Parent $PSScriptRoot
$exe  = Join-Path $root 'unity\Builds\Windows\DriftwoodGP.exe'
$ico  = Join-Path $root 'branding\driftwood.ico'
if (-not (Test-Path $exe)) { Write-Error "Build the Windows player first: $exe is missing"; exit 1 }
if (-not (Test-Path $ico)) { Write-Error "$ico is missing (python tools/make_icon.py)"; exit 1 }
$desktop = [Environment]::GetFolderPath('Desktop')
$lnk = Join-Path $desktop 'Driftwood GP.lnk'
$sh = New-Object -ComObject WScript.Shell
$s = $sh.CreateShortcut($lnk)
$s.TargetPath = $exe
$s.WorkingDirectory = Split-Path -Parent $exe
$s.IconLocation = "$ico,0"
$s.Description = 'Driftwood GP - beach kart racing'
$s.Save()
Write-Host "Created $lnk"
