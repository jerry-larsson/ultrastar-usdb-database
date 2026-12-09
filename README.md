# Ultrastar Database för Adistar

Fristående katalogtillägg för **usdb.aditi.se**. Synkar katalogen med komprimerat startpaket, ETag/304, ändringspaket och notfilshashar. Du kan köra en fullsynk och läsa kontots privata samt publicerade spellistor.

## Installation

1. Stäng Adistar. Hämta **ultrastar-usdb-database-windows-x64.zip** från [senaste releasen](https://github.com/jerry-larsson/ultrastar-usdb-database/releases/latest). Jämför vid behov resultatet av `Get-FileHash .\ultrastar-usdb-database-windows-x64.zip` med SHA256SUMS.txt.
2. Skapa mappen `plugins` bredvid `Adistar.exe` om den saknas. Packa upp ZIP-filen **i plugins**. Kontrollera sökvägen `plugins/database/Adistar.Source.Database.dll`.
3. Starta spelet och öppna **Inställningar → Tillägg och källor**. Välj **Ultrastar Database**. Ange din personliga API-nyckel från [Ultrastar Database](https://usdb.aditi.se/).

Tillägget fungerar på egen hand i en plugin-kompatibel Windowsversion av Adistar. Håll kontouppgifter och API-nycklar privata. För att avinstallera stänger du spelet och tar bort enbart `plugins/database`. Dina sparade låtmappar finns kvar.

## Ansvarsfriskrivning

Detta är en fristående klient för usdb.aditi.se. Använd tjänsten enligt dess villkor och använd endast material som du har rätt att hämta och använda. [MIT-licensen](LICENSE) gäller pluginens källkod. Den ger inga rättigheter till inspelningar, låttexter, noter eller omslag. Releasen innehåller programkod och dokumentation.

## Bygg och testa

Installera .NET 10 SDK och använd katalogbiblioteket från en [plugin-kompatibel Adistar-version](https://sing.aditi.se/). Sätt sökvägen till den uppackade Windowsversionens körbibliotek och kör från repots rot.

```powershell
$env:AdistarRuntime = 'C:\Spel\Adistar\data_Adistar_windows_x86_64'
dotnet test tests/Adistar.Source.Tests.csproj -c Release
./package.ps1
```

ZIP-filen och SHA-256-kontrollsumman skapas i `release`.
