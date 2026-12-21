$ErrorActionPreference = 'Stop'
$version = '1.14.10'
$name = "sing-box-$version-windows-amd64.zip"
$api = "https://api.github.com/repos/SagerNet/sing-box/releases/tags/v$version"
$headers = @{ Accept='application/vnd.github+json' }
if ($env:GH_TOKEN) { $headers.Authorization = "Bearer $env:GH_TOKEN" }
$release = Invoke-RestMethod $api -Headers $headers
$asset = @($release.assets | Where-Object name -eq $name)
if ($asset.Count -ne 1 -or $asset[0].digest -notmatch '^sha256:[a-f0-9]{64}$') { throw 'Missing release digest' }
$zip = Join-Path $PSScriptRoot 'windows/core.zip'
$tmp = "$zip.download"
Invoke-WebRequest "https://github.com/SagerNet/sing-box/releases/download/v$version/$name" -OutFile $tmp
if ("sha256:$((Get-FileHash $tmp -Algorithm SHA256).Hash)" -ne $asset[0].digest) { throw 'Core checksum mismatch' }
Move-Item $tmp $zip -Force
Write-Host "$name verified"