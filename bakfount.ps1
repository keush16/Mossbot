$dst = 'C:\Users\seung\mossbot\Backups\fountain_fix_pre'
New-Item -ItemType Directory -Force -Path $dst | Out-Null
Copy-Item 'C:\Users\seung\mossbot\Assets\Scripts\Runtime\Game.cs' $dst -Force
Copy-Item 'C:\Users\seung\mossbot\Assets\Scripts\Runtime\MultiTool.cs' $dst -Force
Copy-Item 'C:\Users\seung\mossbot\Assets\Scripts\Runtime\World.cs' $dst -Force
Get-ChildItem $dst | Format-Table Name,Length,LastWriteTime -AutoSize | Out-String
