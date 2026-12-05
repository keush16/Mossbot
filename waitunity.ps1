$deadline = (Get-Date).AddSeconds(90)
while ((Get-Date) -lt $deadline) {
  Start-Sleep 4
  $raw = ''
  if (Test-Path 'C:\Users\seung\mossbot\play.log') {
    $raw = Get-Content 'C:\Users\seung\mossbot\play.log' -Raw -ErrorAction SilentlyContinue
  }
  $titles = @(Get-Process Unity -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowTitle } | ForEach-Object { $_.MainWindowTitle })
  $t = $titles -join ' || '
  if ($t -match 'Main' -or $raw -match 'Exiting without' -or $raw -match 'Entered Play Mode' -or $raw -match 'isPlaying') {
    if ($t -notmatch 'Opening project') { break }
  }
}
'TITLE=' + $t
'ALIVE=' + ((Get-Process Unity -ErrorAction SilentlyContinue | Measure-Object).Count)
'---TAIL---'
Get-Content 'C:\Users\seung\mossbot\play.log' -Tail 40
'---SETUP---'
Get-Content 'C:\Users\seung\mossbot\Library\LastSceneManagerSetup.txt'
'---HIER HINT---'
Select-String -Path 'C:\Users\seung\mossbot\play.log' -Pattern 'Main.unity|EnterPlaymode|Play Mode|CoreTree|ShelfWall|Exception|error CS' | Select-Object -Last 25 | ForEach-Object { $_.Line }
