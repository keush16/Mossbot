Select-String -Path C:\Users\seung\mossbot\play.log -Pattern 'Exception|Error|Fountain|Valve|NullRef|수리' | Select-Object -Last 40 | ForEach-Object { $_.Line }
'---TAIL---'
Get-Content C:\Users\seung\mossbot\play.log -Tail 20
'---NOW---'
Get-Date -Format HH:mm:ss
Get-Item C:\Users\seung\mossbot\play.log | Format-List Length,LastWriteTime | Out-String
