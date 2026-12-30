# Fonctionnement de Skyshards Quest Markers

[English](TECHNICAL.md) | **Français**

Pour les contributeurs. La description côté joueur est dans le [README](../README.fr.md) ; le journal de production
complet (environnement, décisions numérotées, résultats de vérification) est [`REPORT.md`](REPORT.md). Cette page donne
le modèle et renvoie au code. Les chemins sont relatifs à la racine du dépôt.

## Ce qui est livré

Un dossier de mod, identique dans `dist/<variante>/`, dans le dossier de mod MO2 et dans l'archive de release
(`src/SkyshardsQuestMarkers/ModLayout.cs`) :

| Fichier | Rôle |
|---|---|
| `SkyshardsQuestMarkers.esp` | plugin généré : 9 surcharges de quête et 2 quêtes ajoutées, aucun autre record |
| `SKSE/Plugins/SkyshardsQuestMarkers.dll`, `SkyshardsQuestMarkers_NOTICES.txt` | plugin SKSE qui rétablit les textes de quête du Skyshards installé, et les mentions de ses bibliothèques |
| `Scripts/*.pex` | les 3 scripts compilés |
| `Source/Scripts/*.psc`, `SkyshardsQM_LICENSE.txt` | leurs sources et la licence GPL qui doit les accompagner |

Le plugin est généré par le patcher C# (`src/SkyshardsQuestMarkers/`, bâti sur Mutagen) et jamais édité à la main ; les
scripts sont écrits à la main dans `src/Papyrus/`. La DLL, seul code natif, est écrite en C++ dans `src/QuestText/` : les
marqueurs n'en dépendent pas.

## Deux variantes, et pourquoi

Le patch désigne des formes de `Skyshards.esp` par leur FormKey (plugin et FormID). Deux `Skyshards.esp` circulent, avec
des FormIDs différents :

| Variante | Cible | Comment on la reconnaît |
|---|---|---|
| `esl` | « Skyshards - Tweaks and ESLed » (Nexus 115820) : FormIDs compactés, flag ESL | drapeau d'en-tête `Small` |
| `original` | Skyshards 1.6.0 (Nexus 60748) | pas de drapeau `Small` |

(`Skyshards/SkyshardsVariant.cs`.) Chaque variante a son plugin, son association et son rapport de vérification sous
`dist/<variante>/` et `docs/<variante>/`, et sa propre archive. La logique d'association et les scripts sont les mêmes.
Un plugin installé sur le mauvais `Skyshards.esp` pointerait vers des formes sans rapport : le script de synchro le
détecte (toutes ses références de Skyshard doivent se résoudre vers l'activator Skyshard), reste inactif et affiche une
notification.

`build --base <fichier>` patche n'importe quel autre `Skyshards.esp` (traduction, autre ESL-ification). Son SHA-256 est
comparé à ceux des releases Nexus ; s'il diffère, la sortie va dans `work/custom/`, jamais dans `dist/`.

## Association objectif / Skyshard

Chaque quête de hold (`DMN_SkyshardsSkyrim<Hold>`) a un objectif à énigme par Skyshard. Le patch doit connaître, pour
chaque objectif, la référence qui le complète. La source primaire est la logique de Skyshards elle-même, recoupée avec
la géographie (`Mapping/`, `Skyshards/`) :

1. **Logique du jeu.** `DMN_SkyshardsQuestData` associe chaque quête de hold à une quête auxiliaire dont les alias sont
   les références de Skyshard. Dans `DMN_SkyshardsFunctions`, le Skyshard tenu par l'alias auxiliaire N pilote
   l'objectif `10 * (1 + N)` de la quête de hold (affiché, puis complété à l'absorption). C'est lu dans les données du
   plugin (propriétés VMAD).
2. **Contrôle du contrat.** `Skyshards/PapyrusContract.cs` revérifie cette règle dans les sources Papyrus GPL de
   Skyshards, clonées dans `work/` à une révision consignée : une mise à jour de Skyshards ne peut donc pas invalider
   l'association en silence.
3. **Géographie.** Le Skyshard doit se trouver dans la hold de sa quête (location de la cellule extérieure, hiérarchie
   des holds, marqueurs de carte les plus proches) et l'énigme doit correspondre au lieu nommé le plus proche
   (`GeographyIndex`, `RiddleMatcher`, et la relecture manuelle de `data/riddle-review.csv`).

Les violations structurelles sont des erreurs qui arrêtent la chaîne : une bijection stricte 108 pour 108 sans doublon
ni orphelin, le nombre attendu par hold (Eastmarch 12, Falkreath 10, Haafingar 8, Hjaalmarch 12, The Pale 10, The Reach
15, The Rift 15, Whiterun 18, Winterhold 8) et aucun index d'objectif en double. Le nommage (nom d'alias égal à
l'EditorID de la référence), la géographie et l'énigme ne font que noter la confiance de chaque ligne (93 haute, 15
moyenne, 0 faible) ; les lignes moyennes sont listées dans `REPORT.md` pour vérification en jeu.

Sorties : `docs/<variante>/mapping.csv` et `mapping-controles.csv` (détail par ligne : alias auxiliaire, location de la
cellule, votes de hold, marqueurs proches, relecture de l'énigme).

Le patcher refuse aussi de tourner quand un autre plugin actif surcharge une quête de Skyshards
(`Plugins/QuestOverrideGuard.cs`) : le patch en annulerait silencieusement les modifications.

## Ce que le plugin change dans les quêtes

`Patching/PatchBuilder.cs`, `Patching/MarkerAliases.cs`. Pour chacune des 9 quêtes de hold, prise comme surcharge du
record du `Skyshards.esp` gagnant :

- un **alias de référence** par Skyshard, *Specific Reference* forcé sur la référence placée du Skyshard, nommé d'après
  son EditorID (donc `sqv` lit `DMN_SkyshardWhiterun01`), drapeaux `0x282` : *Optional* (un alias impossible à remplir
  ne bloque jamais le démarrage de la quête), *Allow Disabled* (les Skyshards absorbés peuvent être désactivés), *Allow
  Reserved*. Ce sont les drapeaux des alias auxiliaires de l'auteur sur ces mêmes références ;
- une **cible** sur l'objectif dont l'énigme le décrit, qui pointe vers cet alias ;
- **`ANAM` (NextAliasID)** relevé au-dessus du dernier alias ajouté. Les nouveaux AliasID commencent au-dessus de tous
  les ID existants et pas sous l'`ANAM` d'origine : ils sont donc uniques dans la quête.

Les *index* d'objectif ne sont pas des clés uniques dans un record QUST : la cible est ajoutée à la **position** de
l'objectif, et la construction échoue si l'index à cette position n'est pas celui de l'association. Rien d'autre ne
change : textes d'objectif, stages, alias et cibles d'origine sont conservés (et vérifiés, voir plus bas).

Pourquoi un alias et non une cible directement sur la référence : une cible d'objectif ne peut désigner qu'un alias de
quête.

Skyshards absorbés : Skyshards complète l'objectif d'un Skyshard absorbé (désactivé, ou qui ignore les coups), et un
objectif complété n'affiche aucun marqueur, que son alias soit rempli ou non. Au (re)démarrage d'une quête, *Allow
Disabled* remplit aussi les alias des Skyshards désactivés : `sqv` les montre donc tous remplis. Voir `REPORT.md`,
« Cycle de vie des quêtes de hold ».

### Quêtes ajoutées

Le plugin ajoute deux quêtes sans contenu autre que des scripts, avec *Start Game Enabled* (`Patching/PatchQuests.cs`),
aux FormIDs fixes `0x800` et `0x801` (une sauvegarde indexe les données de script par FormID : ils ne doivent jamais
changer d'une release à l'autre) :

- `SkyshardsQM_SyncQuest` porte `SkyshardsQM_Sync` et un alias joueur avec `SkyshardsQM_PlayerAlias` ;
- `SkyshardsQM_ConfigQuest` porte `SkyshardsQM_Config` (MCM SkyUI) sur l'alias joueur de SkyUI.

## Scripts Papyrus

`src/Papyrus/`, Papyrus vanilla uniquement ; le `SKI_ConfigBase` de SkyUI est nécessaire pour compiler le script MCM,
pas pour faire tourner le mod.

- **`SkyshardsQM_Sync`**. Le moteur ne remplit les alias forcés qu'au démarrage de la quête : une quête de hold déjà
  lancée à l'installation du patch a donc des alias de marqueur vides. Le script contient des tableaux parallèles
  renseignés par le patcher via des propriétés VMAD (référence du Skyshard, index de hold, AliasID du marqueur, index
  d'objectif). Il s'exécute 5 s après le démarrage de la quête et 5 s après chaque chargement de sauvegarde
  (`OnPlayerLoadGame` dans `SkyshardsQM_PlayerAlias` l'appelle), puis, pour chaque quête de hold en cours, remplit
  l'alias de marqueur vide de chaque Skyshard dont l'objectif n'est pas complété. Il vérifie aussi qu'il correspond au
  `Skyshards.esp` installé ; sinon il ne fait rien et affiche la notification. Il porte aussi le choix
  marche/arrêt du MCM (`MarkersHidden`, gardé dans la sauvegarde, activé par défaut ; voir plus bas).
- **`SkyshardsQM_Config`**. La page de menu SkyUI : l'interrupteur *Show quest markers*, un rafraîchissement manuel, le
  système de quêtes (lu dans le global `DMN_SkyshardsQuestSystem`, 1 = Full), la version construite et celle du patch,
  et un état par hold (*Not started*, *N to find*, *Completed*, *Not tracked* quand Skyshards a arrêté la quête avec son
  système Lite, stage 500). Sans SkyUI le script ne se lie pas, les marqueurs restent actifs et la synchro fonctionne
  quand même.

### Coût de la page MCM

SkyUI n'affiche une page qu'au retour d'`OnPageReset`, et un appel natif sur une forme peut attendre la frame suivante :
une page qui parcourt les Skyshards (contrôle de variante, 108 `GetBaseObject` ; lectures d'objectif et d'alias de
chaque Skyshard restant) reste vide plusieurs secondes, plusieurs dizaines dans un gros ordre de chargement. La page ne
lit donc que des valeurs que la synchro calcule hors du menu :

- le contrôle de variante, calculé à chaque chargement (`InstalledSkyshardsCheck()` : 1, -1, ou 0 tant qu'il n'a pas
  tourné) ;
- les marqueurs que le dernier scan a laissés vides (`MissingMarkers()`, -1 jusqu'au premier scan après un chargement
  ou après la réactivation des marqueurs) ;
- les états des holds (`HoldStatuses`), calculés à chaque chargement et mis en cache avec une clé par hold : deux fois
  le stage courant, plus un, plus un si la quête tourne. Skyshards règle le stage d'une quête de hold en cours sur dix
  fois le nombre de ses Skyshards trouvés (`setQuestStage`) : chaque absorption change la clé et seule cette hold est
  recalculée à l'ouverture de la page, deux appels natifs par hold au lieu d'un par Skyshard. Le contrat Papyrus de
  `map`/`build` vérifie cette règle dans les sources de Skyshards (les scripts de `Skyshards.bsa` 1.6.0 sont
  identiques octet pour octet à ces sources).

Une valeur pas encore calculée affiche *Checking...*. L'interrupteur ne fait qu'enregistrer le choix et programmer une
mise à jour, qui s'exécute à la fermeture du menu (les mises à jour ne tournent pas en mode menu) ; le *Refresh quest
markers* explicite scanne toujours dans le menu, sa valeur affichant *Working...* pendant ce temps.

### Désactiver les marqueurs

*Show quest markers* décoché vide (`Clear()`), à la fermeture du menu, tous les alias de marqueur ajoutés par le patch
dans les quêtes de hold en cours, Skyshards absorbés compris ; les alias d'origine de Skyshards ne sont jamais touchés.
Recoché (ou *Default*, `OnOptionDefault`), la synchro remplit les alias des Skyshards encore à trouver à la fermeture
du menu, comme le rafraîchissement manuel, et notifie les marqueurs restaurés. Tant que les marqueurs sont désactivés, *Refresh quest markers* est grisé (valeur *Off*), un chargement de
sauvegarde ne restaure rien et n'affiche pas la notification de restauration ; l'avertissement de mauvais fichier
reste : avec le mauvais fichier, la ligne de rafraîchissement affiche toujours *Wrong file* et basculer l'interrupteur
affiche le message de mauvais fichier.

Le moteur remplit à nouveau tous les alias forcés à chaque (re)démarrage d'une quête de hold : premier Skyshard absorbé
dans une hold, ou retour de Skyshards de Lite à Full. Aucun événement Papyrus ne signale le démarrage d'une quête à une
autre quête, et un script sur un alias des quêtes de hold modifierait leur VMAD, hors du diff alias/targets/`ANAM` que
la vérification autorise. Donc, tant que les marqueurs sont désactivés, une mise à jour unique interroge les quêtes de
hold toutes les 2 s (et 5 s après un chargement). Pour chaque quête en cours, elle lit les alias de ses deux premiers
Skyshards existants (deux, pour qu'une référence que le moteur ne peut pas remplir, supprimée par un autre mod, ne
masque pas un redémarrage). Un démarrage les remplit tous, Skyshards désactivés compris, et le vidage les vide tous ;
si l'un est rempli, tous les alias de marqueur de la quête sont vidés. Coût par passage : un `IsRunning` par hold,
`IsCompleted`/`GetStageDone(500)` pour les quêtes arrêtées, au plus deux lectures d'alias par quête en cours.
Conséquence : une quête de hold qui démarre marqueurs désactivés montre ses marqueurs jusqu'à 2 s environ. Le premier
passage après chaque chargement vide tous les alias de marqueur des quêtes en cours, quoi qu'indiquent les alias
témoins : un alias manqué par un passage (interrupteur basculé pendant un passage, désactivé alors que le mauvais
fichier était installé) est rattrapé au plus tard au chargement suivant.

La boucle n'est pas réarmée une fois les marqueurs réactivés, ni quand plus aucune quête de hold ne peut démarrer :
toutes complétées avec tous leurs Skyshards absorbés (le stage 500, *Not tracked*, compte comme redémarrable, puisque
Skyshards relance la quête au retour en Full). Un chargement refait le contrôle.

L'état est relu avant chaque `Clear()` et `ForceRefTo()`, car les appels natifs rendent la main et le joueur peut
basculer entre-temps ; un rafraîchissement ne compte, et ne notifie, que les alias qu'il a réellement remplis.

**État gardé dans la sauvegarde.** Le choix est `MarkersHidden`, une propriété auto `Bool` déclarée `Hidden` : jamais
renseignée par le plugin (la vérification échoue si le VMAD renseigne une propriété `Hidden`), fausse (marqueurs
affichés) par défaut, donc les sauvegardes 1.0.0 et les jeux sans SkyUI gardent leurs marqueurs. Comme c'est une
propriété, elle se remet à zéro depuis la console quand les marqueurs ont été désactivés puis SkyUI retiré :
`setpqv SkyshardsQM_SyncQuest MarkersHidden 0` (les marqueurs reviennent en 2 s environ, ou au chargement suivant,
avec la notification de restauration). Le MCM n'a pas besoin d'`OnVersionUpdate` : la version du menu passe de 1 à 2, la page est reconstruite
à chaque ouverture.

**Propriétés figées dans la sauvegarde.** Une sauvegarde garde les valeurs de propriétés que le script a reçues à sa
première installation ; un plugin plus récent ne les change pas. Le VMAD du script de synchro ne contient donc que des
valeurs stables d'une release à l'autre pour une variante (quêtes, Skyshards, AliasID, index d'objectif, `BuiltFor`).
La version est une chaîne littérale renvoyée par `Version()`, que la vérification compare à `PatchSettings.Version` (la
1.0.0 avait une propriété `ModVersion` : une sauvegarde 1.0.0 affichait « 1.0.0 » après une mise à jour). Limite
connue : passer une sauvegarde existante à l'autre variante garde les tableaux de la première, et la synchro reste
inactive (« mauvais fichier ») sur cette sauvegarde.

Le compilateur Papyrus n'est pas déterministe : `build` réutilise donc les `.pex` déjà présents dans `dist/` tant que les
`.psc` livrés sont identiques à `src/Papyrus/`, et normalise les scripts compilés (ni date, ni utilisateur, ni nom de
machine). Compiler demande le compilateur du Creation Kit et ne se fait qu'après une modification des scripts, ou avec
`--recompile` (`Papyrus/`, [CONTRIBUTING](../.github/CONTRIBUTING.md#scripts)).

## Textes des quêtes (plugin SKSE)

Un plugin qui surcharge une quête en porte tous les textes : le patch afficherait donc les siens, en anglais, quelle que
soit la langue de Skyshards. `src/QuestText/` annule cela en mémoire à chaque démarrage du jeu. La règle : afficher le
texte qu'aurait la quête sans le patch, c'est-à-dire celui du dernier plugin qui la définit avant lui.

- `core/` ne connaît pas le jeu et se teste hors ligne : il lit les titres (`FULL`), objectifs (`NNAM`) et entrées du
  journal (`CNAM`) des quêtes d'un plugin, en octets bruts, compare deux plugins et mesure le début d'une fonction.
- `plugin/` applique le résultat une fois les données du jeu chargées. Le jeu garde les titres et les objectifs en
  mémoire : ils y sont remplacés. Il ne garde **aucune** entrée du journal : `TESQuestStageItem::GetLogEntry` (Address
  Library 24778 / 25259) la relit dans le dernier plugin de la quête à chaque affichage, c'est donc cette fonction qui est
  détournée. L'entrée qu'elle renvoie n'est remplacée que si c'est celle du patch.

Le jeu garde tels quels les octets d'un plugin non localisé, sans aucune conversion, et la DLL aussi : une traduction
s'affiche comme elle le ferait sans le patch, quel que soit son encodage.

Ce qu'il ne fait pas :

- Il ne remplace un texte que si le texte courant est celui du patch : un texte changé par un autre mod reste.
- Il ne touche pas au jeu quand il n'y a rien à faire : textes identiques (Skyshards anglais), quête de hold gagnée par un
  autre plugin, plugin localisé, Address Library absente, Skyrim VR. La fonction n'est pas détournée si aucune entrée du
  journal ne diffère, ni si ses premières instructions ne sont pas celles attendues ; un détournement déjà en place est
  gardé et appelé.
- Il n'écrit dans aucun fichier ni aucune sauvegarde, sauf son journal : `SKSE/SkyshardsQuestMarkers.log` dans le dossier
  de documents du jeu, avec le nombre de textes repris pour chaque quête, leur provenance, et les premières entrées du
  journal remplacée et gardée.

`tools/quest-text/mock_translation.py` fabrique un `Skyshards.esp` dont tous les textes de quête commencent par
`[TEST é]`, pour vérifier en jeu sans traduction.

**Le compiler** demande Visual Studio avec les outils C++ (MSVC 14.52 ou plus récent), CMake, Ninja et vcpkg
(`VCPKG_ROOT`) : `./src/QuestText/build.ps1` construit la DLL dans `work/skse/`, lance les tests, puis vérifie qu'elle n'a besoin que
de DLL de Windows et du runtime Visual C++. CommonLibSSE NG est figé par empreinte. `build` prend ensuite cette DLL, ou garde celle de `dist/` tant que
ses sources n'ont pas changé : deux compilateurs donnent des octets différents.

## Vérification

`Verification/` relit le dossier de mod généré, au niveau des octets (`RawPlugin`) et via Mutagen, et produit
`docs/<variante>/verification.md`. Rien n'atteint `dist/` sans que les 15 contrôles passent :

- format TES4, version d'en-tête, drapeau ESL avec FormIDs fixes, masters exacts ;
- contenu : les 9 QUST de hold et les 2 quêtes ajoutées, rien d'autre ;
- diff avec les records de quête d'origine, brut puis via Mutagen : seules diffèrent 108 cibles ajoutées, 108 blocs
  d'alias ajoutés et 9 `ANAM` ; données, stages, objectifs (textes compris), alias et cibles d'origine sont inchangés ;
- 108 alias, un par Skyshard, forcés sur la bonne référence, drapeaux `0x282` ; AliasID uniques et au-dessus des ID
  existants et de l'`ANAM` d'origine ; `ANAM` au-dessus de chaque AliasID ; 108 cibles, exactement une par objectif
  associé, aucune ailleurs ;
- quêtes ajoutées (drapeaux, alias joueur, scripts attendus, tableaux de synchro égaux à l'association) ;
- scripts : exactement les fichiers attendus, `.pex` normalisés, `.psc` identiques à `src/Papyrus`, propriétés VMAD
  égales aux propriétés `Auto` hors propriétés `Hidden` (jamais dans le VMAD), `SkyshardsQM_Sync.Version()` égal à
  `PatchSettings.Version` ;
- plugin SKSE : la DLL porte l'empreinte des sources actuelles de `src/QuestText`, et ses mentions sont celles du dépôt.

Les tests unitaires (`tests/SkyshardsQuestMarkers.Tests/`, xUnit) utilisent des plugins synthétiques et n'ont besoin
d'aucune donnée du jeu.

## Chaîne de build et de release

```
PatchSettings.Version  -->  dist/<variante>/  -->  archives  -->  release GitHub  -->  Nexus
  (source unique)            (commité)          (construites     (CI, provenance)   (workflow)
                                                 par la CI)
```

**Version.** La source unique est `PatchSettings.Version` dans `src/SkyshardsQuestMarkers/Patching/PatchSettings.cs`.
Elle nomme les archives, figure dans la description du plugin et, avec la section datée de `.github/CHANGELOG.md`,
décide de la release.

**Maintenance locale** (demande le jeu et MO2). `dotnet run --project src/SkyshardsQuestMarkers -- build` puis `verify`
régénèrent et vérifient `dist/esl/` et `dist/original/`, qui sont commités avec leurs rapports
`docs/<variante>/verification.md`. Verbes de la chaîne : `env`, `dump`, `map`, `build`, `verify`, `deploy`, `package`,
et `version` ([CONTRIBUTING](../.github/CONTRIBUTING.md#pipeline)). Le patcher ne fait que lire en dehors du dépôt ;
`deploy` est la seule exception et n'active jamais le mod.

**Deux façons d'archiver.** `package` (local) revérifie chaque release Nexus trouvée dans MO2 contre son
`Skyshards.esp` et écrit `work/release/`. `package --from-dist` (CI, sans jeu) archive le `dist/<variante>/` commité
dans `artifacts/` (ignoré par git, effacé et reconstruit à chaque exécution) avec `SHA256SUMS.txt`, après avoir contrôlé
par variante : exactement les fichiers de `ModLayout`, des octets égaux à la table « Fichiers » de
`docs/<variante>/verification.md` commité, une description de plugin commençant par `PatchSettings.VersionStamp`, HEDR 1.70,
le flag ESL, les masters exactement `Skyrim.esm`, `Skyshards.esp` dans cet ordre, un `verification.md` de la bonne
variante qui affiche un résultat N/N sans section d'échecs, avec la base « fichier de la release » et le SHA-256 de la
release Nexus de Skyshards de cette variante, et le mapping : les marqueurs du plugin commité (target de chaque
objectif, alias forcé, ref) doivent être exactement ceux des 108 lignes de `docs/<variante>/mapping.csv`. Les deux écrivent des zips reproductibles (horodatage fixe), terminés par un installeur FOMOD généré par `FomodInstaller` (`fomod/info.xml`, `fomod/ModuleConfig.xml`, `fomod/images/banner.png` copié de `docs/images/banner.png`) : une étape, une option « Thanks » dans un groupe `SelectAll` (plugin de type `Required`, cochée et verrouillée), et `requiredInstallFiles` qui installe exactement les fichiers de `ModLayout` ; `fomod/` lui-même n'est jamais installé. Version et variante viennent du code.
Conséquence pour une nouvelle version : changer `PatchSettings.Version`, relancer `build` (et `verify`) en local,
recommiter `dist/` **et** `docs/<variante>/` (rapport de vérification **et** `mapping.csv`), puis ajouter ou dater la section de `.github/CHANGELOG.md` ; sinon la
pull request échoue.

**CI** (`.github/workflows/ci.yml`), à chaque push et pull request :

- restauration, build et tests .NET ;
- `version` (affiche `PatchSettings.Version`, au format `X.Y.Z` avec suffixe SemVer facultatif) ;
- `package --from-dist` : les deux archives de release et `SHA256SUMS.txt`, construites depuis le `dist/` commité (voir
  ci-dessus). La CI n'a pas de `Skyshards.esp` : elle ne les revérifie donc pas contre les masters, ce qui se fait en
  local avant de commiter `dist/` ;
- `release/notes.ps1` : les notes de la version, extraites de `.github/CHANGELOG.md`. Échec si la section est absente,
  vide ou si son titre n'est ni `## [X.Y.Z] - AAAA-MM-JJ` ni `- Unreleased` ; renvoie `true` seulement pour une section
  datée ;
- les tests du publieur Nexus (Python 3.13, bibliothèque standard seule, `release/nexus`) et
  `python -m release.nexus check --version <version>`, hors ligne ;
- le dépôt des archives et des notes comme artefact du workflow.

**Release.** Sur un push vers `main`, le job `release` (jeton en écriture et identité de signature, **sans checkout** :
il ne manipule que les archives produites et testées par le job de build) publie la release GitHub quand son tag
`v<version>` n'existe pas **et** que la section de `.github/CHANGELOG.md` est datée (`## [X.Y.Z] - AAAA-MM-JJ`, pas
`Unreleased`). Il contrôle `SHA256SUMS.txt`, atteste la provenance (SLSA) et crée la release avec
`SkyshardsQuestMarkers-<version>-esl.zip`, `SkyshardsQuestMarkers-<version>-original.zip`, `SHA256SUMS.txt` et les notes
([SECURITY](../SECURITY.md#verify-a-release)). Un suffixe SemVer (`-beta.1`) en fait une pré-release. Les tags `v*` sont
immuables et `main` n'accepte pas de force-push. Quand le tag existe déjà, le job échoue si le contenu des archives
diffère de la release existante (« `dist/` a changé sans nouvelle version »).

**Nexus.** Le job `nexus` de `ci.yml` ne tourne sur `main` que si la section est datée, et appelle
`.github/workflows/nexus.yml` (environnement `nexus-mods`, secret `NEXUS_API_KEY`), qui ne s'exécute que si la variable
de dépôt `NEXUS_PUBLISH` vaut `true`. Il télécharge les assets de la release, les contrôle contre `SHA256SUMS.txt` et
envoie chaque archive vers son fichier Nexus déclaré dans `release/nexus.json` (`python -m release.nexus publish
--version <v> --file <esl|original> --archive <zip>`) ; une version déjà présente sur un fichier n'est pas renvoyée, et
le publieur refuse de faire redescendre la version d'un fichier Nexus. Aucune pré-release SemVer n'est envoyée sur Nexus
(pré-release GitHub seulement). La re-tentative automatique ne vaut que tant que `PatchSettings.Version` reste la
version concernée ; sinon, lancer `nexus.yml` à la main (`workflow_dispatch`). `NEXUS_PUBLISH` est une **variable de
dépôt**, pas d'environnement. Ne la poser qu'une fois la page créée et tous les `fileId` renseignés (avant, chaque push
d'une version publiée échoue), et seulement après avoir créé l'environnement `nexus-mods` restreint à `main` : sinon
GitHub le crée sans restriction au premier run. Le premier envoi est manuel : voir
[`nexus/`](nexus/publication-checklist.md).

**Outils de sécurité.** CodeQL (C#, Python, Actions) et Dependabot (NuGet, Actions) tournent chaque semaine.

## Limites

- **Système de quêtes Full uniquement.** Le système Lite est une seule quête globale sans objectif par Skyshard : rien à
  marquer. Passer Skyshards en Lite arrête les quêtes de hold (leurs marqueurs avec) ; de retour en Full, elles
  redémarrent et leurs alias sont remplis de nouveau.
- **Aucun marqueur avant le démarrage de la quête d'une hold**, c'est-à-dire avant l'absorption du premier Skyshard de la
  hold. Les balises restent le moyen de trouver celui-là.
- **16 marqueurs de quête sur la boussole** à la fois (limite du moteur ; la carte les affiche tous). Une quête de hold
  démarre avec tous ses Skyshards sauf un : Whiterun commence avec 17 objectifs ouverts, la seule hold à dépasser la
  limite à elle seule, jusqu'à l'absorption suivante ; The Reach et The Rift commencent à 14. La limite vaut pour
  l'ensemble des quêtes suivies.
- **Un autre plugin qui surcharge une quête de hold** est en conflit : le dernier chargé l'emporte, et le patcher refuse
  de construire par-dessus.
- **Traductions**. Les deux ESP distribués contiennent les textes anglais, remplacés en mémoire par le
  [plugin SKSE](#textes-des-quêtes-plugin-skse). Cas non couverts : plugins localisés (textes dans des fichiers
  `.STRINGS`), Skyrim VR, jeu sans SKSE ou sans Address Library. Un patch construit depuis un fichier traduit avec
  `--base` n'a besoin de rien de tout cela.
- **Pas de rétroactivité côté moteur**, d'où la quête de synchro ; non testé en jeu avec Skyshards Randomized
  (compatibilité attendue : un Skyshard retiré est un objectif complété).
