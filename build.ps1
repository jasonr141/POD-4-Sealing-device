$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:NUGET_PACKAGES = Join-Path $PSScriptRoot 'dist\packages'
$version = '0.1.0'
$name = "POD-4-Sealing-device-$version-win-x64"
$out = Join-Path $PSScriptRoot ("dist\stage-" + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $out | Out-Null
dotnet publish src -c Release -o $out --disable-build-servers -p:UseSharedCompilation=false
if ($LASTEXITCODE) { throw 'Publish failed' }
$app = Join-Path $out 'SealingDevice.exe'
$test = Start-Process $app -ArgumentList '--self-test' -WindowStyle Hidden -PassThru -Wait
if ($test.ExitCode -ne 0) { throw 'Fixture tests failed' }
Copy-Item LICENSE,NOTICE,README.md,PRIVACY.md,SECURITY.md,Tomlyn-LICENSE.txt -Destination $out
foreach ($id in 'microsoft.netcore.app.runtime.win-x64','microsoft.windowsdesktop.app.runtime.win-x64') {
    $packs = @(Get-ChildItem (Join-Path $env:NUGET_PACKAGES $id) -Directory)
    if ($packs.Count -ne 1) {throw 'Build in a fresh checkout for correct runtime notices'}
    $pack = $packs[0]
    $licences = @(Get-ChildItem $pack.FullName -File | Where-Object Name -Match '^(LICENSE|THIRD-PARTY-NOTICES)')
    if (!$licences.Count) {throw "Missing notices for $id"}
    foreach ($file in $licences) { Copy-Item $file.FullName (Join-Path $out "$id-$($file.BaseName).txt") }
}
$zip = "dist\$name.zip"
Compress-Archive -Path "$out\*" -DestinationPath $zip -Force
$hash = (Get-FileHash $zip -Algorithm SHA256).Hash.ToLowerInvariant()
"$hash  $name.zip" | Set-Content "$zip.sha256" -Encoding ascii
Write-Output "Self-test passed. SHA256 $hash"
