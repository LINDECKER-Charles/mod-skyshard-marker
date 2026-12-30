# Vérification de SkyshardsQuestMarkers.esp, variante esl

Généré par `dotnet run --project src/SkyshardsQuestMarkers -- build` (étape 5). Le plugin est relu deux fois :
par un lecteur TES4 indépendant de Mutagen (format, en-tête, diff octet par octet avec les quêtes d'origine),
puis par Mutagen (alias et targets confrontés à `mapping.csv`, quêtes ajoutées et tableaux de leur script).
Les scripts livrés sont confrontés à leurs sources et à ce que le plugin leur attache. Le dossier de mod n'est
publié dans `dist/` que si tous les contrôles passent.

| | |
|---|---|
| Dossier | `dist/esl`, 10 fichiers (liste en fin de rapport) |
| Plugin | `SkyshardsQuestMarkers.esp`, 33788 octets, SHA-256 `63F7EC6DB372B4EB57ECBA4D725681546FD5212484398E606CE657694D81F909` |
| Base | `Skyshards.esp` de « Skyshards - Tweaks and ESLed » (Nexus 115820), SHA-256 `0616B20B9DE2F110D2F9641AF79A4DD2D1F356E3EF07B0AF7CBE29BE39FBB671`, fichier de la release |
| Header | 1.70 (`--header 1.70`) |
| Masters | Skyrim.esm, Skyshards.esp |

**Résultat : 15/15 contrôles OK.**

## Contrôles

| Contrôle | Résultat | Détail |
|---|---|---|
| Format TES4 | OK | lecture brute complète : en-tête TES4, 1 GRUP, 11 records ; HEDR numRecords = 12 |
| Header | OK | HEDR 1.70, attendu 1.70 (option --header) |
| Flag ESL | OK | flags 0x200 : ESL, pas ESM, Localized absent comme l'original ; FormID alloués : 800, 801, fixes, dans la plage ESL ; HEDR nextObjectId 0x802 |
| Masters | OK | Skyrim.esm, Skyshards.esp (ordre compris) |
| Contenu | OK | 11 QUST : un override par quête de hold (9 attendus) et les quêtes du patch SkyshardsQM_SyncQuest, SkyshardsQM_ConfigQuest, rien d'autre |
| Diff vs original (brut) | OK | 9 QUST comparés octet par octet : 108 QSTA insérés en fin d'objectif, 108 blocs d'alias ajoutés après les alias existants, 9 ANAM modifiés ; en-têtes et autres subrecords identiques |
| Relecture Mutagen | OK | flags, version, masters et 11 records identiques à la lecture brute, ainsi que les alias, targets et ANAM ajoutés à chaque quête |
| Diff vs original (Mutagen) | OK | 9 QUST relus : données, stages, objectifs (index, flags, textes), alias et targets d'origine égaux à l'original |
| Alias | OK | 108 ReferenceAlias, un par Skyshard mappé : Specific Reference sur la ref, flags Optional, AllowDisabled, AllowReserved, nom = EditorID de la ref, sans condition ; subrecords ALST ALID FNAM ALFR VTCK ALED |
| AliasID | OK | uniques dans chaque quête, au-dessus des AliasID existants et de l'ANAM d'origine |
| ANAM | OK | ANAM > max AliasID dans les 9 quêtes, jamais inférieur à l'original |
| Targets | OK | 108 targets (Eastmarch 12, Falkreath 10, Haafingar 8, Hjaalmarch 12, The Pale 10, The Reach 15, The Rift 15, Whiterun 18, Winterhold 8) : une par objectif mappé, vers l'alias forcé sur sa ref, sans flag ni condition ; aucune sur les autres objectifs |
| Quêtes ajoutées | OK | SkyshardsQM_SyncQuest et SkyshardsQM_ConfigQuest : Start Game Enabled sans Run Once, ni nom, ni objectif, ni stage, alias Player forcé sur le joueur, scripts SkyshardsQM_Sync/SkyshardsQM_PlayerAlias et SkyshardsQM_Config/SKI_PlayerLoadGameAlias ; tableaux du script de synchro conformes au mapping (108 Skyshards), AliasIds = alias forcés relus dans les quêtes de hold |
| Scripts | OK | 10 fichiers exactement ; 3 PEX normalisés (date, utilisateur, machine), objet et parent de leur source ; sources identiques à src/Papyrus (CRLF, ASCII), propriétés Auto identiques à celles des PEX, SkyshardsQM_Sync.Version() = PatchSettings.Version ; VMAD : propriétés = propriétés Auto hors Hidden, valeurs de type compatible ; licence identique à LICENSE |
| Plugin SKSE | OK | SkyshardsQuestMarkers.dll compilé depuis src/QuestText (empreinte SHA-256 des sources), mentions des bibliothèques identiques |

## Quêtes overridées

| Hold | Quête | FormKey | Objectifs mappés | Alias ajoutés | AliasID | ANAM avant → après | Targets ajoutées |
|---|---|---|---:|---:|---|---|---:|
| Eastmarch | DMN_SkyshardsSkyrimEastmarch | `000858:Skyshards.esp` | 12 | 12 | 0–11 | 0 → 12 | 12 |
| Falkreath | DMN_SkyshardsSkyrimFalkreath | `00085A:Skyshards.esp` | 10 | 10 | 0–9 | 0 → 10 | 10 |
| Haafingar | DMN_SkyshardsSkyrimHaafingar | `00085C:Skyshards.esp` | 8 | 8 | 0–7 | 0 → 8 | 8 |
| Hjaalmarch | DMN_SkyshardsSkyrimHjaalmarch | `000861:Skyshards.esp` | 12 | 12 | 0–11 | 0 → 12 | 12 |
| The Pale | DMN_SkyshardsSkyrimThePale | `000863:Skyshards.esp` | 10 | 10 | 0–9 | 0 → 10 | 10 |
| The Reach | DMN_SkyshardsSkyrimTheReach | `000865:Skyshards.esp` | 15 | 15 | 0–14 | 0 → 15 | 15 |
| The Rift | DMN_SkyshardsSkyrimTheRift | `000867:Skyshards.esp` | 15 | 15 | 0–14 | 0 → 15 | 15 |
| Whiterun | DMN_SkyshardsSkyrimWhiterun | `000854:Skyshards.esp` | 18 | 18 | 6–23 | 6 → 24 | 18 |
| Winterhold | DMN_SkyshardsSkyrimWinterhold | `000869:Skyshards.esp` | 8 | 8 | 0–7 | 0 → 8 | 8 |
| **Total** | | | **108** | **108** | | | **108** |

## Fichiers

| Fichier | Octets | SHA-256 |
|---|---:|---|
| `SkyshardsQuestMarkers.esp` | 33788 | `63F7EC6DB372B4EB57ECBA4D725681546FD5212484398E606CE657694D81F909` |
| `SKSE/Plugins/SkyshardsQuestMarkers.dll` | 623104 | `8B94034791A9A242D91BFE7A1D405736D560B8E526B56C24EE3538339A31D974` |
| `SKSE/Plugins/SkyshardsQuestMarkers_NOTICES.txt` | 7331 | `776AF1A17CF9EBF244D894CC9A52CAC5D9AAF7CFFD946D62368DBBCFA06EF988` |
| `Scripts/SkyshardsQM_Sync.pex` | 9368 | `0D2F6E9C49CC081CF67E936D23C844D70BE4B827904CB9D1B24B6ECC4ECC7D29` |
| `Scripts/SkyshardsQM_PlayerAlias.pex` | 706 | `321E9C55F395FFDB96C38283EBDA93AD185AA344EF72823706D0D3AE5219657C` |
| `Scripts/SkyshardsQM_Config.pex` | 4970 | `E35B063C1D18D43DD6ACB31C05B6045B2E4B9E84E6B659D100E263BCF515DCD0` |
| `Source/Scripts/SkyshardsQM_Sync.psc` | 14923 | `CB382A4C21DE7D3A0E5DEAABF169BE5052A7CD1EC495F8CDFE307B4F7736CB4E` |
| `Source/Scripts/SkyshardsQM_PlayerAlias.psc` | 822 | `6ECDC53DDA3D590CC4A42F5AEE204ECEB61BE6A1B3E3F4C9F9F5B38D7DABEAA3` |
| `Source/Scripts/SkyshardsQM_Config.psc` | 4815 | `91209BB22B1AC3B26304C5ACC15C4ECE2DDE5A3F10C4D2F18100C9AA15137995` |
| `Source/Scripts/SkyshardsQM_LICENSE.txt` | 35823 | `230184F60BAE2FEAF244F10A8BAC053C8FF33A183BCC365B4D8B876D2B7F4809` |
