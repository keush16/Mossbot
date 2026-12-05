Start-Sleep 12
'TITLE=' + ((Get-Process Unity -ErrorAction SilentlyContinue | ForEach-Object { $_.MainWindowTitle }) -join ' || ')
'---PLAY LINES---'
Select-String -Path 'C:\Users\seung\mossbot\play.log' -Pattern 'EnterPlay|play mode|isPlaying|MossPlay|MossBot|World|CoreTree|ShelfWall|Exception|error CS|Loaded scene|Maximize' | Select-Object -Last 40 | ForEach-Object { $_.Line }
'---TAIL---'
Get-Content 'C:\Users\seung\mossbot\play.log' -Tail 20
