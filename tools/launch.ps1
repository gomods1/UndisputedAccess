# Restart the game (kills any running instance by name first). Prints the new PID.
Get-Process Undisputed -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep 2
$p = Start-Process -FilePath "S:\steam\steamapps\common\Undisputed\Undisputed.exe" -WorkingDirectory "S:\steam\steamapps\common\Undisputed" -PassThru
$p.Id
