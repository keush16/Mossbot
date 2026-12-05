$sh = New-Object -ComObject WScript.Shell
$desk = [Environment]::GetFolderPath('Desktop')
"Desktop=" + $desk
Get-ChildItem -LiteralPath $desk -Filter *.lnk | ForEach-Object {
  $l = $sh.CreateShortcut($_.FullName)
  $_.Name + " | " + $l.TargetPath + " | " + $l.WorkingDirectory + " | " + $l.Arguments
}
