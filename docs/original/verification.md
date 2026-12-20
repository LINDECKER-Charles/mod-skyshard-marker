# Vérification de SkyshardsQuestMarkers.esp, variante original

Généré par `dotnet run --project src/SkyshardsQuestMarkers -- build` (étape 5). Le plugin est relu deux fois :
par un lecteur TES4 indépendant de Mutagen (format, en-tête, diff octet par octet avec les quêtes d'origine),
puis par Mutagen (alias et targets confrontés à `mapping.csv`, quêtes ajoutées et tableaux de leur script).
Les scripts livrés sont confrontés à leurs sources et à ce que le plugin leur attache. Le dossier de mod n'est
publié dans `dist/` que si tous les contrôles passent.

| | |
|---|---|
| Dossier | `dist/original`, 8 fichiers (liste en fin de rapport) |
| Plugin | `SkyshardsQuestMarkers.esp`, 33770 octets, SHA-256 `C96523E5EFD835C5774E275D3BFDAC5BB6A50F0DF1784116B2BE0E2D320A73C3` |
| Base | `Skyshards.esp` de « Skyshards » (Nexus 60748), SHA-256 `24F1F5CDFAE1CCBD291006537A3E76B6D4EEDA4692EF9FCE7947FBDDB6B44006`, fichier de la release |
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
| Scripts | OK | 8 fichiers exactement ; 3 PEX normalisés (date, utilisateur, machine), objet et parent de leur source ; sources identiques à src/Papyrus (CRLF, ASCII), propriétés Auto identiques à celles des PEX ; VMAD : propriétés = propriétés Auto, valeurs de type compatible ; licence identique à LICENSE |

## Quêtes overridées

| Hold | Quête | FormKey | Objectifs mappés | Alias ajoutés | AliasID | ANAM avant → après | Targets ajoutées |
|---|---|---|---:|---:|---|---|---:|
| Eastmarch | DMN_SkyshardsSkyrimEastmarch | `0249A1:Skyshards.esp` | 12 | 12 | 0–11 | 0 → 12 | 12 |
| Falkreath | DMN_SkyshardsSkyrimFalkreath | `0249A3:Skyshards.esp` | 10 | 10 | 0–9 | 0 → 10 | 10 |
| Haafingar | DMN_SkyshardsSkyrimHaafingar | `0249A5:Skyshards.esp` | 8 | 8 | 0–7 | 0 → 8 | 8 |
| Hjaalmarch | DMN_SkyshardsSkyrimHjaalmarch | `024F0C:Skyshards.esp` | 12 | 12 | 0–11 | 0 → 12 | 12 |
| The Pale | DMN_SkyshardsSkyrimThePale | `024F0E:Skyshards.esp` | 10 | 10 | 0–9 | 0 → 10 | 10 |
| The Reach | DMN_SkyshardsSkyrimTheReach | `025472:Skyshards.esp` | 15 | 15 | 0–14 | 0 → 15 | 15 |
| The Rift | DMN_SkyshardsSkyrimTheRift | `025475:Skyshards.esp` | 15 | 15 | 0–14 | 0 → 15 | 15 |
| Whiterun | DMN_SkyshardsSkyrimWhiterun | `022EB2:Skyshards.esp` | 18 | 18 | 6–23 | 6 → 24 | 18 |
| Winterhold | DMN_SkyshardsSkyrimWinterhold | `025477:Skyshards.esp` | 8 | 8 | 0–7 | 0 → 8 | 8 |
| **Total** | | | **108** | **108** | | | **108** |

## Fichiers

| Fichier | Octets | SHA-256 |
|---|---:|---|
| `SkyshardsQuestMarkers.esp` | 33770 | `C96523E5EFD835C5774E275D3BFDAC5BB6A50F0DF1784116B2BE0E2D320A73C3` |
| `Scripts/SkyshardsQM_Sync.pex` | 7557 | `7042D6463BA6635E02FB747622ADEC9964D74E3B8CC91E90F2739D955B7F6BEF` |
| `Scripts/SkyshardsQM_PlayerAlias.pex` | 706 | `4005D3154739AB612E54CEA2A43BF4318A12CD2B310B8F24680251F5C27DADC1` |
| `Scripts/SkyshardsQM_Config.pex` | 4292 | `92072F0815A60D6F6749768DA83902B38145A5B405988BA64C78A0E63C10E539` |
| `Source/Scripts/SkyshardsQM_Sync.psc` | 10103 | `91C777AD0CA0770D46309A850822E43C0231E0CF446CD60E9A676C588C042A17` |
| `Source/Scripts/SkyshardsQM_PlayerAlias.psc` | 822 | `6ECDC53DDA3D590CC4A42F5AEE204ECEB61BE6A1B3E3F4C9F9F5B38D7DABEAA3` |
| `Source/Scripts/SkyshardsQM_Config.psc` | 4113 | `6D1008586B6E39EBEF03CB2298D1F4FBF4A09613C3B58C4AEE45EAADDB3E8C14` |
| `Source/Scripts/SkyshardsQM_LICENSE.txt` | 35823 | `230184F60BAE2FEAF244F10A8BAC053C8FF33A183BCC365B4D8B876D2B7F4809` |
