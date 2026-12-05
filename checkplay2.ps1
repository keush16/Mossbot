Start-Sleep 15
'TITLE=' + ((Get-Process Unity -ErrorAction SilentlyContinue | ForEach-Object { $_.MainWindowTitle }) -join ' || ')
'---PLAY---'
Select-String -Path 'C:\Users\seung\mossbot\play.log' -Pattern 'play mode|Entered Play|isPlaying|MossPlay|CoreTree|World\.|Bootstrap|Exception|NullReference|error CS|PlayerLoop|Application\.isPlaying' | Select-Object -Last 30 | ForEach-Object { $_.Line }
'---TAIL---'
Get-Content 'C:\Users\seung\mossbot\play.log' -Tail 25
'---NOW---'
Get-Date -Format 'HH:mm:ss'
