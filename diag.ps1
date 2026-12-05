Get-Process Unity -ErrorAction SilentlyContinue | Format-Table Id,StartTime,CPU,Responding,MainWindowTitle -AutoSize | Out-String -Width 200
'---PLAY LOG LEN/MTIME---'
Get-Item 'C:\Users\seung\mossbot\play.log' | Format-List Length,LastWriteTime | Out-String
'---EDITOR.LOG---'
$ed = 'C:\Users\seung\AppData\Local\Unity\Editor\Editor.log'
if (Test-Path $ed) { Get-Item $ed | Format-List Length,LastWriteTime | Out-String; Get-Content $ed -Tail 30 }
'---PLAY LOG FULL AFTER RELOAD---'
$c = Get-Content 'C:\Users\seung\mossbot\play.log'
$i = ($c | Select-String 'Reloading assemblies for play mode' | Select-Object -Last 1).LineNumber
if ($i) { $c[$i..($c.Count-1)] }
'---DLL---'
Get-Item 'C:\Users\seung\mossbot\Library\ScriptAssemblies\MossBot.dll' | Format-List LastWriteTime,Length | Out-String
'---MOSSPLAY---'
Get-Content 'C:\Users\seung\mossbot\Assets\Editor\MossPlay.cs'
