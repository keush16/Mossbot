$deadline = (Get-Date).AddSeconds(50)
do {
  Start-Sleep 3
  $dll = Get-Item 'C:\Users\seung\mossbot\Library\ScriptAssemblies\MossBot.dll'
  $log = Get-Content 'C:\Users\seung\mossbot\play.log' -Tail 40 -ErrorAction SilentlyContinue
  $t = (Get-Process Unity -ErrorAction SilentlyContinue | ForEach-Object { $_.MainWindowTitle }) -join ' || '
} while ((Get-Date) -lt $deadline -and $dll.LastWriteTime -lt (Get-Date).AddSeconds(-20) -and $t -notmatch 'error')
'TITLE=' + $t
'DLL=' + $dll.LastWriteTime + ' len=' + $dll.Length
'GAME.CS=' + (Get-Item 'C:\Users\seung\mossbot\Assets\Scripts\Runtime\Game.cs').LastWriteTime
'MT.CS=' + (Get-Item 'C:\Users\seung\mossbot\Assets\Scripts\Runtime\MultiTool.cs').LastWriteTime
'WORLD.CS=' + (Get-Item 'C:\Users\seung\mossbot\Assets\Scripts\Runtime\World.cs').LastWriteTime
'---HASH---'
Get-FileHash 'C:\Users\seung\mossbot\Assets\Scripts\Runtime\Game.cs','C:\Users\seung\mossbot\Assets\Scripts\Runtime\MultiTool.cs','C:\Users\seung\mossbot\Assets\Scripts\Runtime\World.cs' -Algorithm MD5 | ForEach-Object { $_.Hash.ToLower() + '  ' + $_.Path }
'---COMPILE---'
Select-String -Path 'C:\Users\seung\mossbot\play.log' -Pattern 'error CS|ReloadAssembly|Tundra build|CompileScripts|Exception' | Select-Object -Last 15 | ForEach-Object { $_.Line }
'---TAIL---'
Get-Content 'C:\Users\seung\mossbot\play.log' -Tail 12
'---WIRE---'
Select-String -Path 'C:\Users\seung\mossbot\Assets\Scripts\Runtime\Game.cs' -Pattern 'Valve.Repaired|Valve.Done && !Progress' | ForEach-Object { $_.LineNumber.ToString() + ': ' + $_.Line.Trim() }
