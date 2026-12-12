# Writes publish\THIRD-PARTY-NOTICES.txt, the file that goes with OmniTab.exe in a release
# (docs/release.md). The exe holds the .NET runtime and Windows Desktop (WPF, Windows Forms),
# whose MIT licenses ask for their notice with every copy; the runtime also lists the
# third-party code inside it. The text comes from the runtime packs the last publish used.
# Run from the repo folder, after `dotnet publish src/OmniTab -p:PublishProfile=win-x64`:
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools/make-notices.ps1

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$deps = Join-Path $root 'src\OmniTab\obj\Release\net10.0-windows\win-x64\OmniTab.deps.json'
$out = Join-Path $root 'publish\THIRD-PARTY-NOTICES.txt'
$packages = if ($env:NUGET_PACKAGES) { $env:NUGET_PACKAGES } else { Join-Path $env:USERPROFILE '.nuget\packages' }

# The publish's deps file names each runtime pack with its version, such as
# "runtimepack.Microsoft.NETCore.App.Runtime.win-x64/10.0.15".
$packs = @((Get-Content $deps -Raw | ConvertFrom-Json).libraries.PSObject.Properties.Name |
    Where-Object { $_ -like 'runtimepack.*/*' } | Sort-Object)
if ($packs.Count -eq 0) { throw "No runtime packs in $($deps): publish first." }

$text = New-Object System.Text.StringBuilder
[void]$text.AppendLine('OmniTab.exe contains the .NET runtime and Windows Desktop (WPF and Windows Forms) by')
[void]$text.AppendLine('Microsoft and the .NET Foundation. Their licenses, and the notices for the third-party')
[void]$text.AppendLine("code they hold, follow as they come in the packs this copy was built with. OmniTab's own")
[void]$text.AppendLine('license is LICENSE in its repo.')
foreach ($pack in $packs) {
    $name, $version = ($pack -replace '^runtimepack\.', '') -split '/'
    $folder = Join-Path $packages (Join-Path $name.ToLowerInvariant() $version)
    $files = @(Get-ChildItem $folder -File | Where-Object { $_.Name -match '^(LICENSE|THIRD-PARTY-NOTICES)' } | Sort-Object Name)
    if ($files.Count -eq 0) { throw "No license file in $folder." }
    foreach ($file in $files) {
        [void]$text.AppendLine()
        [void]$text.AppendLine("==== $name $version`: $($file.Name) ====")
        [void]$text.AppendLine()
        [void]$text.AppendLine((Get-Content $file.FullName -Raw).TrimEnd())
    }
}
[System.IO.File]::WriteAllText($out, $text.ToString(), (New-Object System.Text.UTF8Encoding $false))
"Wrote $out ($((Get-Item $out).Length) bytes) from: $($packs -join ', ')"
