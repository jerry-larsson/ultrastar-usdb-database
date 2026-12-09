# Ultrastar Database for Adistar

This plugin connects Adistar to [Ultrastar Database](https://usdb.aditi.se/). It downloads a compressed catalog on the first sync. Subsequent syncs use ETags, delta updates and chart hashes to skip unchanged data. You can also run a full sync and browse your private playlists and published playlists.

## Installation

1. Close Adistar and download **ultrastar-usdb-database-windows-x64.zip** from the [latest release](https://github.com/jerry-larsson/ultrastar-usdb-database/releases/latest). To verify the download, compare the output of `Get-FileHash .\ultrastar-usdb-database-windows-x64.zip` with the value in `SHA256SUMS.txt`.
2. Create a `plugins` folder next to `Adistar.exe` if needed. Extract the ZIP into that folder. The plugin DLL should be at `plugins/database/Adistar.Source.Database.dll`.
3. Start the game, open **Settings → Plugins and sources**, and select **Ultrastar Database**. Enter your personal API key from [Ultrastar Database](https://usdb.aditi.se/).

The plugin works on its own with a plugin-compatible Windows build of Adistar. Keep your credentials and API keys private. To uninstall, close the game and remove the `plugins/database` folder. Your saved song folders remain available.

## Disclaimer

This independent client connects to usdb.aditi.se. Follow the service's terms and use only material you have permission to download and use. The release contains software and documentation. The [MIT license](LICENSE) covers the plugin source code. Recordings, lyrics, charts and artwork require their own permissions.

## Build and test

Install the .NET 10 SDK and obtain the catalog library from a [plugin-compatible Adistar release](https://sing.aditi.se/). Set the path to the runtime folder in the extracted Windows build, then run these commands from the repository root.

```powershell
$env:AdistarRuntime = 'C:\Games\Adistar\data_Adistar_windows_x86_64'
dotnet test tests/Adistar.Source.Tests.csproj -c Release
./package.ps1
```

The ZIP and SHA-256 checksum are written to `release`.
