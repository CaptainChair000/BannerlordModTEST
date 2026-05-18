# Mimari & Proje Yapısı

## Proje Yapısı

```
BannerlordCOOP/
├── decompiled/              # decompile edilmiş oyun kodları
├── template/SubModule.xml   # ${name}, ${version} yer tutucuları
└── source/Coop/
    ├── Game/
    │   ├── Main.cs                          # NoHarmonyLoader giriş noktası
    │   ├── CoopServer.cs                    # Server lifecycle
    │   ├── CoopClient.cs                    # Client lifecycle + save yükleme
    │   ├── SaveLoad.cs                      # Reflection tabanlı save yardımcısı
    │   ├── CLI/CLICommands.cs               # coop.* komutları
    │   ├── SaveTransfer/SaveTransferServer.cs  # TCP 4202 serve
    │   ├── SaveTransfer/SaveTransferClient.cs  # TCP 4202 indir
    │   ├── Patch/                           # Harmony patch sınıfları
    │   │   ├── CampaignMapMovement.cs       # MobileParty hareket sync
    │   │   ├── TimeControl.cs               # Zaman izleme (pause EKSİK)
    │   │   ├── KingdomDiplomacy.cs
    │   │   ├── BattlePatch.cs / SiegePatch.cs
    │   └── Behaviour/
    │       ├── CoopCharacterCreationBehavior.cs  # BROKEN
    │       ├── CoopHeroSelectBehavior.cs
    │       ├── CoopBattleBehavior.cs
    │       └── CoopSettlementBehavior.cs
    ├── Sync/
    │   ├── FieldWatcher.cs      # Harmony prefix/postfix field izleme
    │   └── SyncFieldGroup.cs    # TGroup: IEnumerable<object> olmalı (object[] DEĞİL)
    ├── Multiplayer/             # LiteNetLib bağlantı yönetimi
    └── Network/                 # Düşük seviye paket protokolü
```
