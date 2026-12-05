'PROCS:'
Get-Process Unity -ErrorAction SilentlyContinue | Format-Table Id,StartTime,Responding,MainWindowTitle -AutoSize | Out-String -Width 220
'SETUP:'
Get-Content 'C:\Users\seung\mossbot\Library\LastSceneManagerSetup.txt' -ErrorAction SilentlyContinue
'NRE CONTEXT:'
$c = Get-Content 'C:\Users\seung\mossbot\play.log'
$hits = Select-String -Path 'C:\Users\seung\mossbot\play.log' -Pattern 'NullReferenceException'
if ($hits) {
  $n = $hits[-1].LineNumber
  $c[([Math]::Max(0,$n-8))..([Math]::Min($c.Count-1,$n+25))]
}
'EXIT:'
Select-String -Path 'C:\Users\seung\mossbot\play.log' -Pattern 'Exiting|error CS|Reloading assemblies|Entered Play|Loaded scene' | Select-Object -Last 20 | ForEach-Object { $_.Line }
'DLL=' + (Get-Item 'C:\Users\seung\mossbot\Library\ScriptAssemblies\MossBot.dll').LastWriteTime
