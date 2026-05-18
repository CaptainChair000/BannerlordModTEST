# Build & Deploy

## Gereksinimler
- Visual Studio 2019+ (MSBuild)
- `config.json` içinde doğru `modsDir`
- Bannerlord + `Bannerlord.Harmony` modülü aktif

## Yollar
| | Yol |
|-|-----|
| Bannerlord exe | `F:\Games\Mount and Blade II Bannerlord\bin\Win64_Shipping_Client\` |
| Modules | `F:\Games\Mount and Blade II Bannerlord\Modules\` |
| Game Saves | `%USERPROFILE%\Documents\Mount and Blade II Bannerlord\Game Saves\` |

## deploy.ps1 (otomatik)
1. `config.json`'dan version okur, patch+1 artırır, geri yazar
2. `deploy/bin/` temizler
3. `template/SubModule.xml` → `${name}` + `${version}` doldurur
4. DLL'leri `deploy/bin/Win64_Shipping_Client/` altına kopyalar
5. `modsDir` varsa `Modules/Coop/` klasörüne deploy eder

## Manuel Deploy
```
deploy\SubModule.xml  →  Modules\Coop\SubModule.xml
source\Coop\bin\Debug\{Coop,LiteNetLib,RailgunNet,NLog,Stateless}.dll
  →  Modules\Coop\bin\Win64_Shipping_Client\
```

## Coop.csproj AfterBuild (henüz eklenmedi)
```xml
<Target Name="AfterBuild">
  <Exec Command="powershell -ExecutionPolicy Bypass -File &quot;$(SolutionDir)..\deploy.ps1&quot; -SolutionDir &quot;$(SolutionDir)&quot; -TargetDir &quot;$(TargetDir)&quot; -TargetFileName &quot;$(TargetFileName)&quot; -Libs &quot;LiteNetLib.dll,RailgunNet.dll,NLog.dll,Stateless.dll&quot;" />
</Target>
```

## Filtrelenmiş Build
```powershell
# VS 2019: ${env:ProgramFiles(x86)}\Microsoft Visual Studio\2019\Community\MSBuild\Current\Bin\MSBuild.exe
# VS 2022: ${env:ProgramFiles}\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\MSBuild.exe
& $msbuild source\Coop.sln /p:Configuration=Debug 2>&1 |
    Where-Object { $_ -match '(error|warning|deploy\.ps1|Version bumped|Deployed)' }
```
