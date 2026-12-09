$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $stage = Join-Path 'dist' ([guid]::NewGuid().ToString('N'))
    $folder = Join-Path $stage 'database'
    dotnet publish src/Database.csproj -c Release -o $folder -p:DebugType=None
    if ($LASTEXITCODE) { throw 'Plugin build failed.' }
    Copy-Item README.md,LICENSE $folder
    if (Test-Path notices) { Copy-Item -Recurse notices $folder }
    New-Item -ItemType Directory -Force release | Out-Null
    $zip = 'release/ultrastar-usdb-database-windows-x64.zip'
    Compress-Archive -LiteralPath $folder -DestinationPath $zip -Force
    $hash = (Get-FileHash $zip).Hash.ToLowerInvariant()
    "$hash  ultrastar-usdb-database-windows-x64.zip" | Set-Content release/SHA256SUMS.txt -Encoding ascii
} finally { Pop-Location }
