# Rapport — Skyshards Quest Markers

Rapport de production de `SkyshardsQuestMarkers.esp` et de ses scripts. Les valeurs d'environnement sont
détectées par `dotnet run --project src/SkyshardsQuestMarkers -- env`, qui les réécrit dans
`work/environment.json` (non versionné) à chaque exécution. Les chemins propres à la machine n'apparaissent
que là.

## Environnement

### Mod Organizer 2

| Élément | Valeur |
|---|---|
| Instance | globale : `%LOCALAPPDATA%\ModOrganizer\Skyrim Special Edition Global\ModOrganizer.ini` |
| Version | MO2 2.5.2, `gameName=Skyrim Special Edition`, édition Steam |
| Dossier de base | dossier local de l'instance (chemin relevé dans `work/environment.json`) |
| `mods` / `downloads` / `profiles` / `overwrite` | valeurs par défaut, relatives au dossier de base |
| Profil actif | `Default` (`selected_profile`) |

### Jeu

| Élément | Valeur |
|---|---|
| Dossier | bibliothèque Steam locale, `…\steamapps\common\Skyrim Special Edition` |
| `SkyrimSE.exe` | 1.7.104.0 (≥ 1.6.1130) ; header retenu : 1.70, voir décision 12 |
| Prérequis du MCM | SkyUI activé (`+SkyUI`, `SkyUI_SE.esp` chargé) ; SKSE installé dans le dossier du jeu (`skse64_loader.exe`, build pour 1.7.104) |

### Skyshards dans le profil `Default`

| Mod MO2 | Nexus | Version | Contenu | Priorité dans `modlist.txt` |
|---|---|---|---|---|
| `Skyshards - Tweaks and ESLed` | 115820 | 1.0.0 (1.1.0 publiée, voir *Publication*) | `Skyshards.esp` seul, flag ESL, FormIDs compactés | au-dessus : **gagnant** |
| `Skyshards` | 60748 | 1.6.0 | `Skyshards.esp` (non ESL, 96 138 octets) + `Skyshards.bsa` | en dessous |

- Les deux mods sont activés (`+`) ; `Skyshards.esp` est chargé (`*Skyshards.esp` dans `plugins.txt`).
- Le `Skyshards.esp` de *Tweaks and ESLed* écrase celui du mod d'origine. Ses FormIDs sont compactés
  (`NextObjectID` 0x044A9A → 0x000991) : un patch construit sur l'un ne fonctionne pas avec l'autre. Les deux
  sont des releases Nexus, d'où un patch par release (décision 1).
- En dehors de ce patch (décision 16), aucun plugin n'a `Skyshards.esp` en master (overwrite, mods activés
  et `Data` du jeu scannés) : aucun patch tiers n'override les quêtes de hold.
- Copies de travail : `work/plugins/<mod MO2>/Skyshards.esp`, une par fournisseur. SHA-256 des releases :
  esl `0616B20B9DE2F110D2F9641AF79A4DD2D1F356E3EF07B0AF7CBE29BE39FBB671`, original
  `24F1F5CDFAE1CCBD291006537A3E76B6D4EEDA4692EF9FCE7947FBDDB6B44006`. Les originaux ne sont jamais ouverts en
  écriture.

### Outillage

| Outil | Version / état |
|---|---|
| SDK .NET | cible `net10.0`, SDK 10.0.x épinglé par `global.json` (`rollForward: latestFeature`). Au 2026-12-20, le poste n'a plus que 9.0.321 et 11.0.101 : installer un SDK 10.0.x pour `build`/`verify` en local ; la CI l'installe depuis `global.json` |
| Mutagen | `Mutagen.Bethesda.Skyrim` 0.54.4 |
| git | 2.56.0 |
| 7-Zip | absent, inutile : Skyshards est installé, aucune archive à extraire |
| Sources Papyrus de Skyshards | `https://github.com/Deadmano/skyrim-se-skyshards` cloné dans `work/skyrim-se-skyshards` (révision `286ebe7`, tag 1.6.0 + 2 commits de doc). Seuls les `.psc` servent : le `Data/Skyshards.esp` du dépôt (96 130 octets) n'est pas la build publiée sur Nexus. |
| Compilateur Papyrus | `<jeu>\Papyrus Compiler\PapyrusCompiler.exe` (Creation Kit) ; sources vanilla de `Data\Scripts.zip`, extraites dans `work/papyrus/` ; en-têtes du SDK SkyUI 5.2 téléchargés au commit `8354287` et contrôlés par SHA-256 |
| Tests | xunit.v3 4.0.4 : 146 tests (`dotnet test --solution SkyshardsQuestMarkers.slnx`) |

## Décisions

1. **Un patch par release de `Skyshards.esp`** (au départ : le seul `Skyshards.esp` gagnant).
   - Les deux releases Nexus n'ont pas les mêmes FormIDs. `build` produit une variante par release présente
     parmi les fournisseurs MO2, reconnue à son SHA-256 : `esl` (Tweaks and ESLed 1.0, Nexus 115820) et
     `original` (Skyshards 1.6.0, Nexus 60748), publiées dans `dist/<variante>/` et `docs/<variante>/`.
   - Tout autre `Skyshards.esp` (traduction, autre ESL-ification) passe par `--base` et sort dans
     `work/custom/` : `dist/` ne contient que les patchs des releases.
2. **Garde-fou contre les overrides tiers.** Le pipeline s'arrête si un plugin actif override une QUST de
   `Skyshards.esp` : le patch, chargé après lui, écraserait ses modifications. Aujourd'hui aucun plugin
   tiers n'a `Skyshards.esp` en master.
3. **Mapping par la logique du jeu, contrôles en appui.** La source primaire est le VMAD de
   `DMN_SkyshardsQuestData`. `holdQuest[k]` y est associé à `holdQuestHelper[k]`, et l'index `k` est codé
   en dur dans chaque script `DMN_SkyshardsQuests<Hold>`. S'y ajoute la règle Papyrus de
   `DMN_SkyshardsFunctions` : absorber la ref de l'alias `id` du helper complète l'objectif `10 × (1 + id)`
   de la quête de hold. Ce contrat est revérifié dans les sources clonées à chaque exécution ; une dérive
   des scripts bloque le pipeline. Les trois contrôles (nommage, géographie, énigme) ne changent jamais une
   association, ils fixent seulement la confiance. Un marqueur doit désigner la ref dont l'absorption
   complète l'objectif, même quand la géographie vanilla classe le lieu dans une autre hold.
4. **Lieux connus = marqueurs de carte des masters officiels.**
   - Sources : `Skyrim.esm`, `Update.esm` et les trois DLC. On prend le nom anglais (langue des énigmes et
     du jeu installé), le type et la position exacte.
   - Les marqueurs des worldspaces enfants dessinés à l'échelle 1 sur la carte de Tamriel sont inclus,
     translatés de leur offset de carte : villes fortifiées, Japhet's Folly, Sky Haven Temple, Fort Dawnguard.
   - Les worldspaces à une autre échelle sont exclus (Blackreach, Forgotten Vale…), ainsi que le Creation
     Club, absent des énigmes et pas forcément installé.
   - Pourquoi pas les locations (LCTN) : certaines pointent le marqueur d'un autre lieu
     (`KnifepointRidgeLocation` pointe celui de Robber's Gorge), et les cellules sauvages n'en ont pas.
5. **Hold géographique d'une ref.**
   - Méthode : on remonte la location de la cellule extérieure (XLCN) jusqu'à une location de hold vanilla.
   - À défaut, deux votes : la hold majoritaire de l'anneau de cellules voisines le plus proche, et celle
     du marqueur de carte le plus proche à moins de 6 cellules (≈ 350 m).
   - Statut : *ok* si tous les votes désignent la hold de la quête, *partiel* si un seul, *échec* si aucun.
6. **Relecture des énigmes versionnée.** Chaque énigme a été confrontée aux marqueurs proches et aux objets
   placés autour du Skyshard (cascades, ossements, campements, ruines…). Les verdicts (*cohérente*,
   *plausible*, *incohérente*) sont versionnés dans `data/riddle-review.csv`, et `map` les relit : la
   confiance reste reproductible.
7. **Règle de confiance.** *haute* : nommage, géographie et énigme ok. *faible* : nommage et géographie en
   échec. *moyenne* : les autres cas.
8. **Alias : flags identiques à ceux des alias helper (0x282).** Les quêtes helper de l'auteur pointent déjà
   ces mêmes refs avec ces flags :
   - *Optional* (exigé par le brief) : un alias non rempli ne bloque jamais le démarrage de la quête ;
   - *AllowDisabled* : un Skyshard absorbé, désactivé si l'option est active, remplit quand même son alias
     au (re)démarrage de la quête ;
   - *AllowReserved* : une ref réservée par l'alias d'une autre quête reste éligible.

   L'alias porte l'EditorID de la ref (`DMN_SkyshardWhiterun01`…), ce qui le rend lisible dans `sqv`.
   Comme le Creation Kit, on écrit un VTCK nul.
9. **AliasID et ANAM.** Le premier ID est le plus grand de deux valeurs : les ID existants + 1 et l'ANAM
   d'origine. Les ID se suivent dans l'ordre des objectifs, et l'ANAM vaut le dernier ID + 1. Whiterun
   (ANAM 6, aucun alias) reçoit les ID 6 à 23 et passe à ANAM 24. Les autres holds reçoivent 0 à n−1 et
   passent à ANAM n.
10. **Objectif ciblé par position.** L'index d'un objectif n'est pas garanti unique dans un record. Chaque
    target est donc posée sur l'objectif à la position donnée par le mapping, après avoir contrôlé que son
    index est celui attendu. La target n'a ni flag ni condition : quand Skyshards complète l'objectif, le
    marqueur disparaît de lui-même.
11. **Masters : `Skyrim.esm`, puis `Skyshards.esp`.**
    - Les QUST overridées n'exigent strictement que `Skyshards.esp`.
    - Reprendre aussi son master garde l'encodage des FormIDs des records d'origine : l'index de master
      est 01 des deux côtés, ce qui rend possible le diff octet par octet de l'étape 5.
    - Coût nul en jeu, puisque Skyshards exige déjà `Skyrim.esm`.
    - *Trade-off* : un master de plus que le strict minimum du brief.
12. **En-tête : HEDR 1.70 par défaut** (le brief imposait 1.71 pour un exe ≥ 1.6.1130).
    - 1.70 est lu par tous les runtimes, 1.5.97 compris. Les runtimes antérieurs à 1.6.1130 ne lisent un
      header 1.71 qu'avec Backported Extended ESL Support : un fichier publié doit marcher partout.
    - 1.71 n'apporte que l'extension de la plage de FormID ESL sous 0x800, inutile ici : les deux quêtes
      ajoutées sont en 0x800 et 0x801.
    - `--header auto` rétablit la règle du brief, `--header 1.71` force 1.71.
    - Flag ESL ; `NextObjectID` 0x802. La description du plugin donne le nom, la version, la base et le
      crédit à Deadmano (GPL-3.0).
13. **Publication conditionnée à la vérification.**
    - `build` génère le dossier de mod dans `work/build/<variante>/` et le vérifie (15 contrôles depuis la 1.3.0).
    - Il ne publie dans `dist/<variante>/`, avec `docs/<variante>/verification.md`, que si tout passe. Sinon
      le rapport d'échec reste dans `work/build/verification-<variante>.md` et `dist/` n'est pas touché.
    - La génération du plugin est déterministe, et les scripts compilés sont repris tant que leurs sources
      ne changent pas (décision 21) : relancer `build` redonne les mêmes octets.
14. **Deux lecteurs indépendants.**
    - Un lecteur TES4 écrit pour le projet contrôle le format, l'en-tête, les flags et les masters, et fait
      le diff octet par octet de chaque QUST avec l'original.
    - Mutagen relit le plugin pour le contrôle sémantique : alias, targets et ANAM confrontés au mapping,
      quêtes ajoutées et tableaux de leur script.
    - Les deux lectures sont aussi comparées entre elles : un défaut de sérialisation de Mutagen ne peut pas
      passer inaperçu à sa propre relecture.
    - Des tests par mutation (un défaut injecté par contrôle) prouvent qu'aucun contrôle n'est vide.
15. **Dépôt MO2** (le brief : « ne remplacer que le `.esp` » ; étendu aux scripts livrés).
    - `deploy` revérifie `dist/<variante>/` (celle du `Skyshards.esp` gagnant) contre l'environnement
      courant. Chaque fichier est lu une fois et contrôlé contre son hash vérifié avant la première écriture ;
      ce sont ces octets-là qui sont écrits, puis recontrôlés sur disque.
    - Premier dépôt : dossier `Skyshards Quest Markers` avec un `meta.ini` minimal en ASCII
      (`gameName=SkyrimSE`, `version=1.0.0`, et `modid=0` pour ne pas rattacher le dossier à la page Nexus
      de Skyshards).
    - Dépôts suivants : seuls les fichiers livrés qui diffèrent sont réécrits, par une copie temporaire
      suivie d'un renommage, le plugin en dernier pour qu'il n'arrive jamais sans ses scripts. Rien n'est
      supprimé, et `meta.ini` n'est jamais réécrit.
    - `modlist.txt` et `plugins.txt` ne sont jamais écrits. Le profil est seulement lu, pour lister ce qu'il
      reste à faire dans MO2.
16. **Le patch activé n'est pas un override tiers.** Une fois actif, `SkyshardsQuestMarkers.esp` a
    `Skyshards.esp` en master et override les QUST de hold. Le garde-fou de la décision 2 l'ignore, sinon il
    bloquerait tout rebuild.
17. **Scripts et quêtes ajoutées, à la demande du mainteneur** (dérogation au brief : « pas de script Papyrus,
    pas de nouvel objet »).
    - Besoin : les alias forcés ne se remplissent qu'au démarrage d'une quête. Sans aide, une quête de hold
      déjà lancée à l'installation reste sans marqueur, sauf bascule Lite → Full dans le livre de config.
    - `SkyshardsQM_SyncQuest` (0x800), Papyrus vanilla : remplit (`ForceRefTo`) les alias vides des
      Skyshards encore à trouver dans les quêtes de hold en cours, 5 s après l'installation (`OnInit`) et
      après chaque chargement (alias Player, `OnPlayerLoadGame`). Ni SKSE ni SkyUI requis.
    - `SkyshardsQM_ConfigQuest` (0x801), MCM SkyUI : actualisation à la demande avec l'état courant, infos
      d'installation, statut par hold. Sans SkyUI, le script ne se lie pas et la quête reste inerte.
    - FormIDs fixes, à ne jamais changer : les sauvegardes les référencent.
    - Les FormIDs propres à chaque variante sont des propriétés VMAD (tableaux parallèles remplis par le
      patcher depuis le mapping) : les mêmes scripts servent aux deux variantes.
18. **Mauvaise variante détectée en jeu.** Installée sur l'autre `Skyshards.esp`, une variante pointe des
    FormIDs qui ne résolvent rien ou d'autres formes. La quête de synchro vérifie, une fois par chargement,
    que chaque Skyshard placé a bien la base `SkyshardBase` et que chaque quête de hold existe ; sinon elle
    affiche une notification et ne remplit aucun alias. La doc demande de remplacer le fichier sans
    promettre davantage : l'effet des overrides de l'autre variante n'est pas garanti.
19. **Appels natifs limités.** Un appel natif sur une forme peut attendre la frame suivante : les scans
    interrogent `IsRunning` une fois par hold, ne lisent que les alias des Skyshards encore à trouver dans
    les quêtes en cours, et le contrôle de variante est mis en cache jusqu'au chargement suivant.
20. **Contenu du dossier de mod.** Le plugin, les 3 scripts compilés (`Scripts/`), leurs sources et le texte
    de la GPL (`Source/Scripts/`) : la GPL impose de fournir les sources avec les binaires. Les fichiers
    texte livrés sont en CRLF et en ASCII quel que soit le checkout (`.gitattributes` : `*.pex binary`,
    `dist/** -text`).
21. **Compilateur Papyrus non déterministe.** Deux compilations des mêmes sources ne donnent pas les mêmes
    octets (ordre de la table de chaînes). `build` reprend donc les `.pex` d'un dossier publié dont les
    sources livrées sont identiques à `src/Papyrus`, et ne compile qu'après un changement de source ou avec
    `--recompile`. Chaque `.pex` compilé est normalisé (date, utilisateur, machine, chemin source) : aucun
    nom local ne part dans les fichiers publiés.
22. **Limite de `verify` sur les scripts.** Le contrôle porte sur les déclarations : en-tête et objet des
    `.pex`, propriétés `Auto` identiques aux propriétés VMAD, valeurs de type compatible, sources identiques
    à `src/Papyrus`. Il ne prouve rien sur le code compilé : son comportement est à tester en jeu.
23. **Archives de release (`package`, `package --from-dist`).** `package` (local) : revérification de chaque variante, puis archive des seuls octets
    vérifiés, à la racine, dans l'ordre du layout, avec un horodatage fixe (2026-01-01) et une compression
    maximale. L'archive est relue en mémoire avant de remplacer l'ancienne, et `SHA256SUMS.txt` suit le
    format de `sha256sum`. Deux exécutions donnent les mêmes archives (même runtime .NET, dont le zlib
    produit les octets compressés). Une release absente de MO2 est signalée ; une variante jamais construite
    bloque. `package --from-dist` (CI, sans jeu) archive le `dist/<variante>/` commité dans `artifacts/` (ignoré par
    git, effacé et reconstruit à chaque exécution) avec `SHA256SUMS.txt`, sans revérification contre les masters : il
    contrôle par variante le jeu de fichiers exact du layout, les octets contre la table « Fichiers » de
    `docs/<variante>/verification.md` commité, une description de plugin qui commence par `PatchSettings.VersionStamp`, HEDR
    1.70, le flag ESL, les masters exactement `Skyrim.esm`, `Skyshards.esp` dans cet ordre, un `verification.md` de la
    bonne variante (résultat N/N sans section d'échecs, base « fichier de la release » et SHA-256 de la release Nexus de
    Skyshards) et le mapping : les marqueurs du plugin commité (target de chaque objectif, alias forcé, ref) doivent être
    exactement ceux des 108 lignes de `docs/<variante>/mapping.csv`.
24. **LICENSE canonique.** Texte de `gnu.org/licenses/gpl-3.0.txt` à l'octet près (SHA-256
    `3972dc9744f6499f0f9b2dbf76696f2ae7ad8af9b23dde66d6af86c9dfb36986`), livré sous le nom
    `SkyshardsQM_LICENSE.txt` pour ne pas écraser la licence d'un autre mod dans `Data`.
25. **Documentation publique en anglais** (README, CONTRIBUTING, CHANGELOG, modèles d'issues, `docs/nexus/`) :
    elle s'adresse aux joueurs de Nexus et aux contributeurs. Ce rapport et les rapports de vérification
    restent en français.
26. **Brief de travail retiré de l'index.** Le fichier d'instructions interne à la racine reste sur le
    disque, exclu par `.git/info/exclude` : la règle ne laisse aucune trace dans le dépôt publié.
    La branche de travail, qui le contient encore dans son historique, reste locale (décision 29).
27. **Publication Nexus.**
    - Aucun Donation Point. Rien n'est publié sans l'accord de Deadmano, ni le fichier `esl` sans celui de
      WhereDeadAngelsLie (brouillons dans `docs/nexus/outreach.md`).
    - Pas de fichier principal désigné : les boutons de téléchargement listent les deux variantes, chaque
      joueur choisit la sienne.
    - Les affirmations sur d'autres mods se limitent à ce qui est vérifiable : les mentions de Nolvus,
      introuvables, ont été retirées.
28. **CI GitHub.** `windows-latest`, build Release, tests unitaires, `package --from-dist`, notes de release et
    contrôle hors ligne du publieur Nexus sur chaque push sur `main` et chaque pull request. Actions épinglées par
    commit, permissions en lecture seule pour le build, `persist-credentials: false`. Les autres verbes du pipeline
    n'y tournent pas : ils exigent le jeu, MO2 et les `Skyshards.esp` des releases. La publication (job `release`,
    sans checkout) et l'envoi Nexus (`nexus.yml`, derrière `NEXUS_PUBLISH`) ne partent que sur `main` avec une section
    de changelog datée : voir `docs/TECHNICAL.md`.
29. **Fusion dans `main` en squash.** L'historique de la branche de travail contient le brief interne et,
    dans d'anciennes versions de ce rapport, des chemins locaux (nom d'utilisateur Windows, dossiers MO2 et
    Steam). `main` reçoit donc l'état final de la branche, recommité par sujet, et seul `main` est poussé.
    La branche de travail reste locale : à ne jamais pousser, supprimable.
30. **Racine allégée.** `CHANGELOG.md` et `CONTRIBUTING.md` sont dans `.github/`, où GitHub reconnaît le
    guide de contribution ; ce rapport est dans `docs/`. Restent à la racine les fichiers qui doivent y
    être : `README.md` (page d'accueil du dépôt), `LICENSE` (détection de licence par GitHub ; le patcher
    le relit pour la licence livrée), `global.json`, `Directory.*.props` et la solution (découverte par le
    SDK .NET).
31. **Visuels tirés de la couverture de Skyshards.** À la demande du mainteneur, la bannière et la couverture Nexus
    (`banner.png`, `nexus-cover.png`) sont composées à partir de la couverture Nexus de Skyshards (Deadmano). Source :
    URL Nexus déclarée dans `tools/visuals/compose.py`, SHA-256 épinglé, téléchargée dans `work/visuals-src/`, jamais
    versionnée. Composition Pillow déterministe (`python -I tools/visuals/compose.py`). Les SVG de bannière et de
    couverture sont supprimés ; `render.py` ne produit plus que les trois schémas. La permission de Deadmano est
    demandée dans `docs/nexus/outreach.md` ; en cas de refus, les deux visuels sont à remplacer
    (`docs/images/CREDITS.md`).
32. **Dépôt public avant les accords des auteurs.** Décision du mainteneur (2026-12-20) : le dépôt passe public
    avant les réponses de Deadmano et de WhereDeadAngelsLie, avec la variante `esl` (overrides des records du
    plugin ESLed) et les visuels tirés de la couverture de Skyshards. Les messages de `docs/nexus/outreach.md`
    renvoient vers ce dépôt public. Aucun envoi Nexus avant leurs réponses ; en cas de refus, les fichiers
    concernés sortent du dépôt et de la page.
33. **Visuels rendus depuis les fichiers du jeu** (remplace la décision 31, caduque). À la demande du mainteneur,
    les cinq images de `docs/images/` sont refaites à partir de Skyrim Special Edition installé, et la couverture de
    Deadmano n'est plus utilisée ni téléchargée (`compose.py`, `rasterize.sh` et les SVG sont supprimés ; la demande
    d'usage de sa couverture sort de `docs/nexus/outreach.md`, la décision 32 ne porte plus que sur la variante
    `esl`). Une commande, `python -I tools/visuals/build.py` : l'outil C# `tools/visuals/GameAssets` (Mutagen,
    dans la solution, compile sans le jeu) copie en lecture seule les fichiers listés de `Skyrim - *.bsa` et exporte
    de `Skyrim.esm` le relief de Tamriel (VHGT, contrôle des arêtes communes entre cellules), les niveaux d'eau et
    les marqueurs de carte, dans `work/game-assets/` (gitignoré) ; `render.py` compose en Pillow + numpy. Carte :
    textures LOD du terrain, ombrage du relief, eau sous le niveau de chaque cellule ; marqueur de quête =
    forme vectorielle `QuestTargetMarker` de `interface/map.swf` (lecteur SWF maison, `swf.py`), emblèmes des
    capitales de la même source ; texte dans les polices du jeu (`fonts_en.swf`, rasterisées depuis leurs
    contours, aucune police versionnée) ; liseré lumineux du HUD et parchemin des notes pour l'habillage.
    Projection contrôlée à chaque rendu (cellule de chaque Skyshard, hauteur médiane au-dessus du terrain ≈ 160).
    Aucun logo du jeu (logo du mod : décision 38), aucun fichier du jeu versionné : seuls les PNG le sont. Rendu déterministe (deux exécutions,
    mêmes octets). Les PNG montrent du contenu de Skyrim (ZeniMax / Bethesda) : ils ne sont pas sous GPL dans
    leur ensemble (`docs/images/CREDITS.md`).
34. **Illustrations en attendant les captures en jeu.** Le mainteneur ne peut pas encore capturer en jeu ; la galerie
    Nexus reçoit cinq illustrations rendues depuis les fichiers du jeu par la même commande
    (`tools/visuals/illustrations.py`, branché dans `build.py`) : carte de Whiterun, notification de restauration,
    boussole, page Quêtes du journal, page MCM. **Ce ne sont pas des captures** : nommées `illustration-*.png`,
    estampillées « Illustration rendered from the game files — not an in-game screenshot » par leur unique fonction
    d'écriture, légendées « Illustration: » ; les tests et les vraies captures restent ouverts
    (`publication-checklist.md`) et chaque capture remplacera l'illustration de son sujet. Pièces d'interface =
    formes vectorielles de `hudmenu.swf`, `quest_journal.swf` et `map.swf`, placées comme les place le film (scène
    1280x720 mise à l'échelle), champs de texte avec la police, la taille, la couleur et l'espacement du film ;
    libellés de menu de `translate_english.txt` ; ce que le menu remplit à l'exécution (listes, cap et marqueurs de la
    boussole) est mis en page ici. Chaînes uniquement depuis les sources : énigmes de `mapping.csv`, nom de quête et
    entrée de journal lus dans `dist/original/SkyshardsQuestMarkers.esp` (`plugin.py`), textes du MCM et de la
    notification contrôlés mot pour mot contre `src/Papyrus/*.psc`, noms de hold, version et « Built for » lus dans
    les sources du patcher. Scénario unique, cohérence vérifiée à chaque rendu : Whiterun suivie, Skyshard de
    l'objectif 160 (« Wishes to one day become a horse whisperer. ») absorbé → 17 marqueurs, « 17 to find » ;
    Falkreath en cours non suivie (4/10, « 6 to find ») ; Haafingar « Completed » ; les autres « Not started » ;
    23 marqueurs restaurés au chargement (« Up to date » ensuite). **Non simulé, volontairement** : aucune scène 3D
    (pas de paysage derrière la boussole ni de paire avant/après d'absorption) — une image du monde passerait pour
    une preuve en jeu ; la carte est une vue de dessus assumée (la vraie est une vue 3D inclinée avec nuages) ; pas
    de date, niveau, icônes de touches ni quêtes vanilla inventés ; pas de liseré sous la notification (le HUD n'en
    dessine pas sous ses messages). Le MCM est un panneau sobre aux polices du jeu : l'habillage MCM appartient à
    SkyUI, dont aucun fichier n'est lu. Ordre des objectifs et de la liste de quêtes : décidé par le moteur, ici
    ordre des index. Rendu déterministe, illustrations comprises.
35. **Publication sans demande préalable aux auteurs** (remplace la condition « aucun envoi Nexus avant leurs
    réponses » de la décision 32). Décision du mainteneur (2026-12-20) : les sources de Skyshards, plugin compris,
    sont sous GPL-3.0-or-later ; le patch est distribué sous la même licence, avec crédits et liens vers les deux mods,
    sans Donation Points. Aucun message n'est envoyé ; si Deadmano ou WhereDeadAngelsLie demande un changement ou un
    retrait, il est traité à ce moment-là (au pire, le fichier construit sur leur travail sort de Nexus et du dépôt).
    Le fichier ESL reste le plus exposé : aucune licence ouverte connue pour le plugin de Tweaks and ESLed. La page
    Nexus est créée en **brouillon non publié** (mod 204115) : textes, images, les deux fichiers de la release
    `v1.0.0`, prérequis, permissions et crédits (`docs/nexus/permissions.md`). Identifiants reportés dans
    `release/nexus.json`. Restent au mainteneur : la déclaration d'usage d'IA générative et la réponse « contenu
    tiers » du formulaire, qui l'engagent, puis la publication.
36. **Interrupteur « Show quest markers » (1.1.0), à la demande du mainteneur.** L'état est une variable de script de
    `SkyshardsQM_Sync` (`markersHidden`), gardée dans la sauvegarde ; sa valeur par défaut est « affiché », donc les
    sauvegardes 1.0.0 et les jeux sans SkyUI sont inchangés. Ce n'est pas une propriété `Auto` : ni le VMAD ni le
    générateur ne changent. Version du MCM 1 → 2, sans `OnVersionUpdate` (la page est reconstruite à chaque
    `OnPageReset`).
    - Décoché : `Clear()` de tous les alias ajoutés par le patch dans les quêtes de hold en cours ; les alias d'origine
      ne sont jamais touchés.
    - Recoché : remplissage immédiat des alias des Skyshards restants (le chemin de Refresh), la mise à jour en attente
      est annulée, donc pas de notification de restauration.
    - Le moteur remplit à nouveau les alias forcés à chaque (re)démarrage de quête. Tant que l'interrupteur est coupé,
      une `RegisterForSingleUpdate` toutes les 2 s lit un alias témoin par quête en cours (celui du premier Skyshard
      existant) ; s'il est rempli, toute la quête est vidée. Le premier passage après un chargement vide tout.
    - Écartés : un script d'alias sur les quêtes de hold (il irait dans leur VMAD, hors du diff alias/targets/ANAM
      vérifié) ; une condition `GetVMQuestVariable` sur les targets (réévaluation par le moteur invérifiable hors jeu) ;
      la relecture des 108 alias à chaque passage (trop coûteuse).
    - Limites : une quête qui démarre interrupteur coupé montre ses marqueurs jusqu'à 2 s environ ; la boucle tourne
      tant que l'interrupteur est coupé (un `IsRunning` par hold et une lecture d'alias par quête en cours) ; une
      bascule pendant un passage peut laisser un alias, rattrapé au chargement suivant.
    - Interrupteur coupé : Refresh est grisé (« Off ») et ne restaure rien ; aucune notification de restauration au
      chargement ; l'avertissement de mauvais fichier est gardé.
37. **Installeur FOMOD dans les archives (1.1.0), à la demande du mainteneur.** Chaque archive porte `fomod/info.xml`,
    `fomod/ModuleConfig.xml` et `fomod/images/banner.png` (copie de `docs/images/banner.png`) : une étape, un groupe
    `SelectAll` et un plugin `Thanks` de type `Required`, donc coché et non décochable. Les fichiers du mod passent par
    `requiredInstallFiles` (plugin, `Scripts/`, `Source/`) : `fomod/` n'est pas installé. Les XML sont générés par
    `FomodInstaller` depuis la version, la variante et `ModLayout`, sérialisés de façon déterministe (UTF-8 sans BOM,
    CRLF) : les zips restent reproductibles. Écarté : des XML figés dans le dépôt, qui pourraient diverger de la
    version et de la variante. Non vérifié dans MO2 ni Vortex hors du test du mainteneur.
38. **Le Skyshard sur les visuels, logo du mod (1.1.0), à la demande du mainteneur.** Le cristal est rendu depuis le
    modèle de Skyshards (Deadmano, GPL-3.0-or-later) : `Skyshard.nif` et ses textures `Skyshard_*.dds`, lus dans le
    clone `work/skyrim-se-skyshards` (révision `286ebe7`, SHA-256 épinglés dans `tools/visuals/skyshard.py`), jamais
    versionnés. Lecteur NIF maison (`nif.py`, format Skyrim LE BS 83, chaque bloc contrôlé contre sa taille d'en-tête)
    et rendu logiciel numpy (`skyshard.py`) : z-buffer suréchantillonné 4x4, shaders du NIF approchés (multilayer
    parallax, glow map, coque additive), bloom, lumière posée en mélange écran. L'emblème est le cristal surmonté du
    `QuestTargetMarker` de `map.swf` : en héros sur la couverture et la bannière (les marqueurs de carte qu'il
    recouvrirait sont retirés : 27 sur la couverture, 3 sur la bannière), en tête de la légende de `skyshards-map`,
    dans la case « Skyshard » de `how-it-works`. `pipeline.png` et les illustrations sont inchangés : une scène 3D y
    passerait pour une capture. Nouveau `docs/images/logo.png` (1024x1024) : l'emblème sur une pastille ronde sombre,
    lisible à 64 px sur fond clair comme sombre. Rendu déterministe. Les rendus du Skyshard suivent la GPL de
    Deadmano (`docs/images/CREDITS.md`). L'en-tête d'export du NIF (`tgreco`, `PE Static Art`) laisse penser que le
    mesh dérive d'un asset Bethesda : non vérifié.
39. **Page MCM sans calcul (1.1.1), sur retour de test du mainteneur.** La page restait vide 30 à 40 s à la première
    ouverture, environ 5 s ensuite : SkyUI n'affiche la page qu'au retour d'`OnPageReset`, qui appelait le contrôle de
    variante (108 `GetBaseObject`), un scan des alias (`Scan(False)`) et un décompte d'objectifs par hold, soit plusieurs
    centaines d'appels natifs, chacun pouvant attendre une frame. La page ne lit plus que des valeurs calculées hors
    menu : contrôle de variante et états des holds à chaque chargement, résultat du dernier scan. Le cache des états de
    hold a une clé par hold (stage courant et état d'exécution) : Skyshards règle le stage d'une quête de hold en cours
    sur dix fois ses Skyshards trouvés, donc chaque absorption invalide la hold concernée, recalculée seule à
    l'ouverture. Règle ajoutée au contrat Papyrus ; les scripts de `Skyshards.bsa` 1.6.0 installés dans MO2 sont
    identiques octet pour octet à ceux du clone (`286ebe7`), le mod ESLed ne remplaçant que l'`.esp`. Valeur pas encore
    calculée : *Checking...*. L'interrupteur n'écrit que le choix et programme une mise à jour, exécutée à la fermeture
    du menu (pas de mise à jour en mode menu) ; réactiver affiche donc la notification de restauration. Écartés : un
    remplissage asynchrone de la page (`SetTextOptionValue` après coup), qui écrirait dans la page d'un autre mod si le
    joueur en change entre-temps ; les compteurs globaux de Skyshards par hold, qui demanderaient de nouvelles
    propriétés VMAD, que les sauvegardes existantes ne recevraient pas. Variables de script uniquement : rien ne change
    dans le plugin hors la version du patch. Confirmé en jeu par le mainteneur : la page s'affiche désormais
    rapidement.
40. **Textes dans la langue du joueur sans réglage (1.3.0), à la demande du mainteneur.** L'extension MO2 de la 1.2.0
    demandait une copie manuelle à côté de `ModOrganizer.exe` et ne servait qu'à MO2 : retirée. Un plugin SKSE en C++
    (`src/QuestText/`, CommonLibSSE NG) rétablit en mémoire les titres, objectifs et entrées du journal du dernier plugin
    qui définit la quête avant le patch. Écartés : un script Papyrus (aucune fonction, SKSE compris, ne change le texte
    d'un objectif ou d'une entrée du journal) ; un ESP par langue (une version à maintenir par traduction, et le joueur
    doit choisir) ; Dynamic String Distributor (prérequis de plus, et textes à livrer dans chaque langue). Compromis :
    premier code natif du mod, donc une DLL par nature liée à la version du jeu. Limité ainsi : les marqueurs n'en
    dépendent pas ; une seule fonction du jeu détournée, seulement si un texte diffère et si son début est reconnu ;
    sans SKSE ou sans Address Library, on retombe sur l'anglais de la 1.2.0. Le plugin déclare à SKSE ne pas exiger
    Address Library : SKSE afficherait sinon une erreur à chaque lancement aux joueurs qui ne l'ont pas. Encodage
    vérifié dans l'exe 1.7.104 : pour un plugin non localisé, la lecture des chaînes (Address Library AE 15461) copie
    les octets du fichier sans conversion, seul un préfixe `<ID=xxxxxxxx>` est sauté.
41. **Provenance de la DLL.** Deux compilateurs donnent des octets différents : comme pour les `.pex`, `dist/` garde sa DLL
    tant que ses sources n'ont pas changé. CMake y inscrit l'empreinte SHA-256 des sources, que `build`, `verify` et les
    tests recalculent. La CI la recompile et rejoue ses tests, sans remplacer celle de `dist/`.

## Mapping objectifs ↔ Skyshards

Commande `dotnet run --project src/SkyshardsQuestMarkers -- map`. Pour chaque variante, elle produit
`docs/<variante>/mapping.csv` (colonnes du brief) et `docs/<variante>/mapping-controles.csv`, qui détaille par
ligne l'alias helper, le nommage, la location de la cellule, les votes de hold, les 5 marqueurs les plus
proches et la relecture de l'énigme. Les deux variantes donnent les mêmes associations et les mêmes positions ;
seuls les FormIDs diffèrent.

| Contrôle | Résultat |
|---|---|
| Contrat Papyrus | vérifié sur les sources @ `286ebe7` |
| Bijection | 108 objectifs ↔ 108 refs Skyshard, sans doublon ni orphelin |
| Répartition | Eastmarch 12, Falkreath 10, Haafingar 8, Hjaalmarch 12, The Pale 10, The Reach 15, The Rift 15, Whiterun 18, Winterhold 8 : conforme |
| Nommage | 108 / 108 : nom d'alias helper = EditorID de la ref = `DMN_Skyshard<Hold>NN` attendu |
| Géographie | 93 ok, 3 partiel, 12 échec |
| Énigmes | 105 cohérentes, 3 plausibles, 0 incohérente |
| **Confiance** | **93 haute, 15 moyenne, 0 faible** |

### Lignes à vérifier en priorité en jeu

Les 15 lignes en confiance moyenne sont toutes des cas de frontière. L'énigme correspond au lieu voisin
du Skyshard, mais Skyshards range ce lieu dans une autre hold que la hiérarchie vanilla, ou la cellule
est sauvage et située entre deux holds. L'association vient de la logique du jeu : le marqueur sera sur
la ref qui complète l'objectif. Il reste à constater en jeu qu'il s'affiche bien au lieu de l'énigme.

| Hold | Obj. | Ref | Énigme | Lieu | Écart géographique |
|---|---|---|---|---|---|
| Eastmarch | 30 | `DMN_SkyshardEastmarch03` (000806) | At the peak of a waterfall adorning the throat of the world. | cascade sur le flanc de la Throat of the World | cellule sauvage, voisinage Whiterun / The Pale |
| Eastmarch | 40 | `DMN_SkyshardEastmarch04` (00088C) | At the bow of a once proud vessel of war. | Wreck of the Winter War | location vanilla dans Winterhold |
| Eastmarch | 110 | `DMN_SkyshardEastmarch11` (000940) | Hiding from bandits who have claimed a once-proud warship. | Wreck of the Winter War | cellule sauvage, voisinage Winterhold / Eastmarch |
| Haafingar | 50 | `DMN_SkyshardHaafingar05` (0008ED) | Keeping tabs on a select few Orcs at a local stronghold. | Mor Khazgur | location vanilla dans The Reach |
| Hjaalmarch | 30 | `DMN_SkyshardHjaalmarch03` (00083C) | Witness to a horrifying caravan ambush. | caravane attaquée | cellule sauvage, voisinage Hjaalmarch / Haafingar |
| Hjaalmarch | 60 | `DMN_SkyshardHjaalmarch06` (0008E4) | Barely visible from the peak of elders. | Eldersblood Peak | cellule sauvage, voisinage Hjaalmarch / Whiterun |
| The Pale | 30 | `DMN_SkyshardThePale03` (000898) | Outside a dilapidated building which was once a proud home. | ferme incendiée | cellule sauvage, voisinage Hjaalmarch |
| The Pale | 40 | `DMN_SkyshardThePale04` (00089B) | Atop rubble of a ruined tower at a site of forbidden experiments. | Fellglow Keep | location vanilla dans Whiterun |
| The Pale | 70 | `DMN_SkyshardThePale07` (000918) | Calling the giant's bluff from a safe distance. | Stonehill Bluff | location vanilla dans Hjaalmarch |
| The Reach | 40 | `DMN_SkyshardTheReach04` (000883) | Part of a devious ritual devised by an assortment of mushrooms. | cercle de champignons près de Bilegulch Mine | location vanilla dans Falkreath |
| Whiterun | 10 | `DMN_SkyshardWhiterun01` (00080B) | Overlooking the sacred giant's encampment. | Secunda's Kiss | location vanilla dans Falkreath |
| Whiterun | 40 | `DMN_SkyshardWhiterun04` (000811) | Innocent bystander to an unorthodox mammoth graveyard. | ossements de mammouths près de Bleak Falls Barrow | location vanilla dans Falkreath |
| Whiterun | 70 | `DMN_SkyshardWhiterun07` (00087B) | Amongst the ruins that claimed the life of Kjoric the White. | Fort Sungard (énigme *plausible*) | location vanilla dans The Reach |
| Whiterun | 130 | `DMN_SkyshardWhiterun13` (000930) | Snuck out behind yet another ruined Nordic tower. | Bleakwind Bluff | location vanilla dans The Reach |
| Whiterun | 180 | `DMN_SkyshardWhiterun18` (000975) | Dusting off from a cairn recently explored. | Dustman's Cairn | location vanilla dans The Reach |

Deux lignes en confiance haute ont une énigme seulement *plausible*. Elles sont à regarder en second :

- `DMN_SkyshardHaafingar07` : Fort Hraggstad à 50 m ; le « pic » et la vue sur le couchant ne sont pas vérifiables dans les données.
- `DMN_SkyshardHjaalmarch10` : rivière et ossements de mammouths, mais aucun braconnier placé à proximité.

Les FormIDs ci-dessus sont ceux du `Skyshards.esp` ESLé (préfixe de mod omis) ; ceux de la variante `original`
sont dans `docs/original/mapping.csv`.

## Génération et vérifications

Commande `dotnet run --project src/SkyshardsQuestMarkers -- build`. Le détail par contrôle, par quête et par
fichier est dans [`docs/esl/verification.md`](esl/verification.md) et
[`docs/original/verification.md`](original/verification.md).

| Variante | Base | Plugin | SHA-256 du plugin |
|---|---|---|---|
| `esl` | Tweaks and ESLed 1.0 | 33 788 octets | `E370E1B8AD1FA83FA5E9C829769CC12BE3D197E309883DFEB7E142C64F65FF20` |
| `original` | Skyshards 1.6.0 | 33 749 octets | `8B2315AC69837A43FA42E0C68E06C382481594D9A020C1E28B3F59D67CBDAC12` |

- Contenu de chaque plugin : 9 overrides QUST (108 ReferenceAlias, 108 targets, 9 ANAM) et les 2 quêtes du
  patch ; aucun autre record. Masters `Skyrim.esm`, `Skyshards.esp` ; HEDR 1.70 ; flag ESL.
- Dossier de mod : le plugin et 7 fichiers de scripts (3 `.pex`, 3 `.psc`, la licence).
- **Résultat : 15/15 contrôles OK pour chaque variante.**

| Contrôle | Ce qui est prouvé |
|---|---|
| Format TES4 | lecture brute complète ; HEDR numRecords = records + GRUP |
| Header | HEDR conforme à l'option `--header` (1.70 par défaut) |
| Flag ESL | ESL, pas ESM, Localized comme l'original ; FormIDs alloués 0x800 et 0x801, fixes ; nextObjectId 0x802 |
| Masters | liste et ordre exacts |
| Contenu | les 9 QUST de hold et les 2 quêtes du patch, rien d'autre |
| Diff vs original (brut) | seuls changements : 108 QSTA en fin d'objectif, 108 blocs d'alias ajoutés, 9 ANAM |
| Relecture Mutagen | lecture Mutagen identique à la lecture brute |
| Diff vs original (Mutagen) | données, stages, objectifs (textes compris), alias et targets d'origine inchangés |
| Alias | 108 alias, un par Skyshard, forcés sur la bonne ref, flags 0x282, sans condition |
| AliasID | uniques, au-dessus des ID existants et de l'ANAM d'origine |
| ANAM | supérieur au plus grand AliasID de chaque quête |
| Targets | 108, une par objectif mappé, vers l'alias de sa ref ; aucune sur les autres objectifs |
| Quêtes ajoutées | Start Game Enabled sans Run Once, alias Player forcé, scripts attendus ; tableaux du script de synchro conformes au mapping |
| Plugin SKSE | DLL compilée depuis les sources actuelles de `src/QuestText`, mentions des bibliothèques identiques |
| Scripts | 10 fichiers exactement ; `.pex` normalisés, sources identiques à `src/Papyrus`, propriétés VMAD = propriétés `Auto` |

## Dépôt dans MO2

Commande `dotnet run --project src/SkyshardsQuestMarkers -- deploy` (variante `esl`, celle du `Skyshards.esp`
gagnant). Dernier dépôt : 1.3.0, le 30 décembre 2026.

- Dossier `<mods>\Skyshards Quest Markers\` : les 10 fichiers de `dist/esl/`, plus le `meta.ini` du premier dépôt, que
  `deploy` ne réécrit pas (MO2 affiche donc encore la version 1.1.1).
- Le mod est activé dans le profil `Default` et `SkyshardsQuestMarkers.esp` se charge après `Skyshards.esp`
  (constat en lecture : `modlist.txt`, `plugins.txt` et `loadorder.txt` identiques avant et après).
- Le dossier `<mods>\Skyshards Quest Markers - TEST traduction\` (le `Skyshards.esp` de « Tweaks and ESLed » marqué par
  `tools/quest-text/mock_translation.py`), créé pour le test en jeu des textes, a été supprimé après ce test.

## Archives de release

Commande `dotnet run --project src/SkyshardsQuestMarkers -- package`, sortie dans `work/release/` (`package --from-dist`, sortie `artifacts/`, donne les mêmes archives depuis le `dist/` commité) :

| Archive | SHA-256 |
|---|---|
| `SkyshardsQuestMarkers-1.3.0-esl.zip` | `1a96e7f72147d9b4ab7fc3976a288eaee6f80e89cd657c396d129137c6fa4d88` |
| `SkyshardsQuestMarkers-1.3.0-original.zip` | `e2a3eec2d166734eaa2a142ed7bcffafc306d51dc15f67712b48dc089c3dce4a` |

Chaque archive porte aussi l'installeur FOMOD (`fomod/`, décision 37).

Deux exécutions successives donnent les mêmes empreintes ; `sha256sum -c SHA256SUMS.txt` passe.

## Publication

Vérifications faites pour la publication sur Nexus :

| Point | Résultat |
|---|---|
| Permissions de Skyshards (60748) | publication ailleurs interdite ; modification et réutilisation des assets sur permission ; Donation Points sur permission. Le dépôt GitHub de l'auteur est sous GPL-3.0-or-later. |
| Permissions de Tweaks and ESLed (115820) | modification et réutilisation des assets sur permission |
| Conséquence | publication sans demande préalable, sur la base de la GPL de Skyshards, crédits gardés, sans Donation Points ; changement ou retrait si un auteur le demande (décision 35, `docs/nexus/permissions.md`) |
| Tweaks and ESLed 1.1.0 | seuls ses fichiers optionnels « Lite » changent ; le `Skyshards.esp` ESL de la release reste celui de la 1.0 : pas de rebuild |
| Patch équivalent existant | aucun marqueur de quête pour le système Full trouvé sur Nexus |
| Mods qui déplacent des Skyshards, Skyshards Randomized | compatibles : l'alias pointe la ref, pas une position ; un Skyshard retiré est un objectif complété |
| Traductions | plugin SKSE pour les textes intégrés au `Skyshards.esp` actif, ou génération avec `--base` |

Tout le matériel est dans `docs/nexus/` : description BBCode, résumé, fichiers, prérequis, permissions,
changelog, post épinglé, liste des captures et checklist de publication. Les visuels sont dans `docs/images/`,
générés par `tools/visuals/`.

## Cycle de vie des quêtes de hold

Ce cycle est tiré des sources Papyrus (`DMN_SkyshardsQuestData`, `DMN_SkyshardsQuestManager`,
`DMN_SkyshardsFunctions`) et des données du plugin.

- **Système Full actif par défaut.** Le global `DMN_SkyshardsQuestSystem` vaut 1.
- **Déclencheur.** Chaque absorption appelle `beginQuestUpdates`, qui relance les quêtes helper ;
  `updateSideQuestProgress(hold)` s'exécute alors pour chaque hold.
- **Démarrage.** Une quête de hold démarre (`Start()`, puis stage 10) dès qu'un Skyshard de la hold est
  absorbé, c'est-à-dire désactivé ou en *IgnoringFriendlyHits*. **Les alias du patch se remplissent à ce
  moment-là** ; pour une quête déjà en cours à l'installation, c'est la quête de synchro qui les remplit.
- **Objectifs.** Tous les objectifs `10 × (1 + id)` s'affichent (toutes les énigmes de la hold), et ceux des
  Skyshards absorbés sont complétés. Le stage vaut 10 × le nombre de Skyshards absorbés.
- **Fin.** Quand tous les Skyshards de la hold sont absorbés : `CompleteAllObjectives`, `CompleteQuest`,
  puis `Stop`.
- **Bascule Full → Lite.** Les objectifs sont masqués, le stage et l'objectif 500 sont posés (« I have
  decided not to actively track individual Skyshards. »), puis la quête est complétée et arrêtée. Le MCM
  affiche alors *Not tracked*.
- **Bascule Lite → Full.** Les quêtes des holds qui ont au moins un Skyshard trouvé redémarrent et leurs
  alias se remplissent. C'était le seul moyen d'équiper une partie existante avant la quête de synchro
  (décision 17).

### Refs désactivées (Skyshards absorbés)

- Un Skyshard absorbé est soit désactivé (option du mod), soit en *IgnoringFriendlyHits*. Dans les deux cas,
  Skyshards complète son objectif, et un objectif complété n'affiche pas de marqueur, que l'alias soit
  rempli ou non.
- Au (re)démarrage d'une quête, *AllowDisabled* remplit aussi les alias des Skyshards désactivés : `sqv`
  doit donc montrer tous les alias remplis. La quête de synchro, elle, ne remplit que ceux des Skyshards
  encore à trouver.
- *Optional* garantit que la quête démarre même si une ref manquait, par exemple supprimée par un autre mod.
- Un Skyshard désactivé sans avoir été absorbé est compté comme absorbé par Skyshards, qui complète son
  objectif : aucun marqueur ne peut donc pointer vers une ref invisible.

### Boussole

La boussole affiche au plus 16 marqueurs de quête à la fois ; la carte, elle, les affiche tous. Comme une
quête démarre au premier Skyshard absorbé, Whiterun commence avec 17 objectifs ouverts : elle est la seule
hold à dépasser la limite à elle seule, d'un marqueur, jusqu'à la deuxième absorption. The Reach et The Rift
commencent à 14. La limite vaut pour l'ensemble des quêtes suivies.

## Testé en jeu

- **Textes (1.3.0), le 30 décembre 2026**, par le mainteneur : Skyrim 1.7.104, SKSE 2.3.1, variante `esl`, avec un
  `Skyshards.esp` marqué par `tools/quest-text/mock_translation.py`. Les textes marqués s'affichent.
  `SkyshardsQuestMarkers.log` : 252 textes repris sur 252 dans les 9 quêtes, fonction du journal détournée, entrée de
  l'étape 30 de Haafingar remplacée. `skse64.log` : DLL chargée sans erreur.

## Reste à tester en jeu

À faire par le mainteneur, avec la variante `esl` déjà déposée et activée dans le profil `Default`.

1. Nouvelle partie : absorber un premier Skyshard dans une hold, puis `sqv DMN_SkyshardsSkyrim<Hold>` :
   tous les alias `DMN_Skyshard<Hold>NN` sont remplis. Suivre la quête et ouvrir la carte : un marqueur par
   Skyshard restant, aucun sur celui qui vient d'être absorbé. En absorber un autre : son marqueur disparaît.
2. Partie existante avec des quêtes de hold en cours : environ 5 s après le chargement, notification
   « Skyshards Quest Markers: N quest markers restored. » et marqueurs présents. Recharger : plus de
   notification (rien à restaurer).
3. MCM : la page « Skyshards Quest Markers » apparaît ; *Refresh quest markers* affiche son message ; les
   statuts par hold sont justes ; bascule Full → Lite : *Not tracked*, puis Lite → Full : marqueurs revenus.
4. Variante `original` : dans un profil de test avec Skyshards seul (sans Tweaks and ESLed), mêmes contrôles.
5. Mauvaise variante (`esl` sur Skyshards seul, puis l'inverse) : notification au chargement, aucun marqueur.
6. Les 15 lignes en confiance moyenne, puis les 2 énigmes *plausibles* : le marqueur tombe au lieu décrit.
7. Whiterun : comportement de la boussole avec 17 marqueurs.
8. Captures d'écran pour Nexus (`docs/nexus/screenshots.md`).
9. Textes (1.3.0), cas non couverts par le test ci-dessus : avec le `Skyshards.esp` anglais, 0 texte repris et fonction du
   journal non détournée (`SkyshardsQuestMarkers.log`) ; une vraie traduction ; la variante `original` ; une version du
   jeu autre que la 1.7.104, dont la 1.5.97.
   Sans chercher de Skyshard, sur une partie à ne pas sauvegarder : `startquest DMN_SkyshardsSkyrimWinterhold`, puis
   `setstage DMN_SkyshardsSkyrimWinterhold 10` et `setobjectivedisplayed DMN_SkyshardsSkyrimWinterhold 10 1`.

## Avant publication

- **Historique git.** Réglé par la décision 29 : `main` ne contient que l'état final, recommité par sujet.
- **Ouverture.** Faite : dépôt public, release `v1.0.0` publiée par la CI (deux archives, `SHA256SUMS.txt`,
  attestation), page Nexus 204115 publiée le 2026-12-20 en 1.1.1 par le mainteneur. Envoi automatique des versions
  suivantes activé (`NEXUS_PUBLISH=true`). La suite est dans `docs/nexus/publication-checklist.md`.
