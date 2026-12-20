# Vérification de SkyshardsQuestMarkers.esp, variante esl

Généré par `dotnet run --project src/SkyshardsQuestMarkers -- build` (étape 5). Le plugin est relu deux fois :
par un lecteur TES4 indépendant de Mutagen (format, en-tête, diff octet par octet avec les quêtes d'origine),
puis par Mutagen (alias et targets confrontés à `mapping.csv`, quêtes ajoutées et tableaux de leur script).
Les scripts livrés sont confrontés à leurs sources et à ce que le plugin leur attache. Le dossier de mod n'est
publié dans `dist/` que si tous les contrôles passent.

| | |
|---|---|
| Dossier | `dist/esl`, 8 fichiers (liste en fin de rapport) |
| Plugin | `SkyshardsQuestMarkers.esp`, 33788 octets, SHA-256 `160FF2D0D82E8C15E529BCC4C9F4C92D4A33387FF1F54449A19FCCBDEB57C419` |
| Base | `Skyshards.esp` de « Skyshards - Tweaks and ESLed » (Nexus 115820), SHA-256 `0616B20B9DE2F110D2F9641AF79A4DD2D1F356E3EF07B0AF7CBE29BE39FBB671`, fichier de la release |
| Header | 1.70 (`--header 1.70`) |
| Masters | Skyrim.esm, Skyshards.esp |

**Résultat : 14/14 contrôles OK.**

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
| Scripts | OK | 8 fichiers exactement ; 3 PEX normalisés (date, utilisateur, machine), objet et parent de leur source ; sources identiques à src/Papyrus (CRLF, ASCII), propriétés Auto identiques à celles des PEX, SkyshardsQM_Sync.Version() = PatchSettings.Version ; VMAD : propriétés = propriétés Auto hors Hidden, valeurs de type compatible ; licence identique à LICENSE |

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
| `SkyshardsQuestMarkers.esp` | 33788 | `160FF2D0D82E8C15E529BCC4C9F4C92D4A33387FF1F54449A19FCCBDEB57C419` |
| `Scripts/SkyshardsQM_Sync.pex` | 8226 | `4DE25EEF36412F49AABAE2C1239018C43F6032C0C412A910CCC2C887B65077B5` |
| `Scripts/SkyshardsQM_PlayerAlias.pex` | 706 | `63F717EB42F63957C96712BC97458339C8D14E45E606631A0064D837D8A0CF03` |
| `Scripts/SkyshardsQM_Config.pex` | 4684 | `54203541482B7E15C97310E14383D3CFC4732ACF7D9C0EA1B3F357D3AB3E4452` |
| `Source/Scripts/SkyshardsQM_Sync.psc` | 11588 | `E511E623B9E9F1888D38D88AFD4A2F0F114518F08BB037A5233EEEFED390EEDE` |
| `Source/Scripts/SkyshardsQM_PlayerAlias.psc` | 822 | `6ECDC53DDA3D590CC4A42F5AEE204ECEB61BE6A1B3E3F4C9F9F5B38D7DABEAA3` |
| `Source/Scripts/SkyshardsQM_Config.psc` | 4435 | `920470362D8BDC4895787F3A7273D79D5A889FFBDB2A995F595ACAAC079312FF` |
| `Source/Scripts/SkyshardsQM_LICENSE.txt` | 35823 | `230184F60BAE2FEAF244F10A8BAC053C8FF33A183BCC365B4D8B876D2B7F4809` |
