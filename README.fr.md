<p align="center"><img src="docs/images/banner.png" alt="Skyshards Quest Markers : un marqueur de quête sur chaque Skyshard, sur la carte et sur la boussole" width="100%"></p>

# <img src="docs/images/logo.png" alt="" width="48" align="top"> Skyshards Quest Markers

[English](README.md) | **Français**

[![CI](https://github.com/LINDECKER-Charles/mod-skyshard-marker/actions/workflows/ci.yml/badge.svg)](https://github.com/LINDECKER-Charles/mod-skyshard-marker/actions/workflows/ci.yml)
[![CodeQL](https://github.com/LINDECKER-Charles/mod-skyshard-marker/actions/workflows/codeql.yml/badge.svg)](https://github.com/LINDECKER-Charles/mod-skyshard-marker/actions/workflows/codeql.yml)
[![Licence : GPL-3.0-or-later](https://img.shields.io/badge/licence-GPL--3.0--or--later-blue.svg)](LICENSE)

Un patch pour [Skyshards](https://www.nexusmods.com/skyrimspecialedition/mods/60748) de Deadmano, pour Skyrim
Special Edition. Il ajoute un marqueur de quête, sur la carte et sur la boussole, à chacun des 108 objectifs à énigme
des quêtes de hold de Skyshards : suivez la quête d'une hold et les Skyshards qu'il lui reste à trouver s'affichent.
Les énigmes ne changent pas, et c'est toujours Skyshards qui pilote les quêtes.

Téléchargez la version qui correspond à votre Skyshards sur
[Nexus Mods](https://www.nexusmods.com/skyrimspecialedition/mods/204115) ou dans les
[releases](https://github.com/LINDECKER-Charles/mod-skyshard-marker/releases) : les archives des deux variantes ont la même organisation.

## Fonctionnalités

- 108 marqueurs de quête, un par Skyshard, dans les 9 holds.
- Un marqueur disparaît dès que son Skyshard est absorbé.
- Textes des énigmes et logique propre de Skyshards intacts.
- Fonctionne sur une sauvegarde en cours : les quêtes de hold déjà lancées reçoivent leurs marqueurs quelques
  secondes après le chargement.
- Page de menu SkyUI facultative : interrupteur pour afficher ou masquer les marqueurs, rafraîchissement manuel et état
  de chaque hold.
- Titres, énigmes et entrées du journal dans la langue de votre Skyshards, avec SKSE : aucun réglage.
- Les marqueurs fonctionnent sans SKSE (les textes des quêtes sont alors en anglais).
- Plugin ESL avec en-tête 1.70 : Skyrim SE 1.5.97 et 1.6.x / AE.

## De quel fichier ai-je besoin ?

Les deux versions livrent un plugin du même nom, `SkyshardsQuestMarkers.esp`. N'en installez qu'une.

| Votre installation de Skyshards | Fichier |
|---|---|
| Skyshards 1.6.0 avec [Skyshards - Tweaks and ESLed](https://www.nexusmods.com/skyrimspecialedition/mods/115820) (son patch ESL) | `SkyshardsQuestMarkers-<version>-esl.zip` |
| Skyshards 1.6.0 seul | `SkyshardsQuestMarkers-<version>-original.zip` |

Les deux `Skyshards.esp` n'ont pas les mêmes FormIDs : chaque version ne fonctionne qu'avec le sien. Installée par-dessus
l'autre `Skyshards.esp`, une version reste inactive et le dit au chargement : *« Skyshards Quest Markers: this file is
for &lt;build&gt;. Install the file that matches your Skyshards. »* Remplacez-la par la bonne avant de continuer à jouer.

## Prérequis

- Skyrim Special Edition ou Anniversary Edition, 1.5.97 ou 1.6.x.
- Skyshards 1.6.0, plus Skyshards - Tweaks and ESLed pour la version `esl`.
- Le système de quêtes **Full** de Skyshards, son réglage par défaut. Le système Lite, une seule quête globale, n'est
  pas pris en charge.
- Facultatif : [SkyUI](https://www.nexusmods.com/skyrimspecialedition/mods/12604), pour la page de menu.

## Installation

1. Installez l'archive avec votre gestionnaire de mods (MO2, Vortex) ou extrayez-la dans `Data`. MO2 et Vortex
   ouvrent un petit installeur avec la bannière du mod et une seule option *Thanks*, cochée et verrouillée : rien à
   choisir, il suffit de valider. Rien de son dossier `fomod/` n'arrive dans le dossier du mod.
2. Activez `SkyshardsQuestMarkers.esp` et chargez-le **après** `Skyshards.esp`, son master. LOOT le trie ainsi.

## Quand les marqueurs apparaissent-ils ?

Skyshards lance la quête d'une hold, *Skyshards in Skyrim: &lt;Hold&gt;*, quand vous absorbez le **premier** Skyshard de
cette hold. Toutes les énigmes de la hold s'affichent alors, et chaque Skyshard restant reçoit un marqueur. Avant cela,
la hold n'a ni quête ni marqueur : les balises lumineuses des Skyshards restent le moyen de trouver le premier.

Comme tout marqueur de quête, ils s'affichent pour les quêtes que vous suivez : ouvrez le Journal et suivez la quête de
la hold.

## Sauvegardes existantes

Le moteur ne remplit les alias de quête qu'au démarrage de la quête : une quête de hold déjà lancée quand vous avez
installé le patch n'a donc d'abord aucun marqueur. Le patch règle cela tout seul : environ 5 secondes après le
chargement d'une sauvegarde, il remplit les marqueurs manquants des quêtes de hold en cours et affiche
*« Skyshards Quest Markers: N quest markers restored. »* Il n'y a rien à faire, et inutile de passer le système de
quêtes en Lite puis de revenir en Full dans le livre Configurator de Skyshards.

Avec SkyUI, la page de menu **Skyshards Quest Markers** montre la même chose, et davantage :

| Entrée | Contenu |
|---|---|
| Show quest markers | Activé par défaut. Appliqué à la fermeture du menu. Désactivé : les marqueurs quittent les quêtes de hold en cours, et une quête de hold qui démarre plus tard perd les siens en 2 secondes environ. Réactivé : les marqueurs des Skyshards restants reviennent, sans recharger, avec la notification *« N quest markers restored. »* Enregistré dans la sauvegarde. Sans SkyUI, les marqueurs restent toujours actifs. |
| Refresh quest markers | Restaure les marqueurs manquants tout de suite. Sa valeur indique *Up to date*, *N missing* ou *Wrong file*, ou *Checking...* pendant les premières secondes après un chargement ou après la réactivation des marqueurs ; grisé (*Off*) tant que les marqueurs sont désactivés, et le chargement d'une sauvegarde n'en restaure alors aucun. |
| Quest system | *Full* ou *Lite*, lu depuis Skyshards. |
| Built for, Version | Le fichier Skyshards visé par cette version, et la version du patch. |
| Hold quests | Chaque hold : *Not started*, *N to find*, *Completed*, ou *Not tracked* (arrêtée par le système Lite) ; *Checking...* pendant les premières secondes après un chargement. |

## Compatibilité

- **Mods qui déplacent des Skyshards** (Skyshards - Tweaks - Patches, patchs Orc Stronghold et Winterhold
  Restored...) : compatibles. Un marqueur suit la référence du Skyshard, pas une position.
- **Skyshards Randomized** : compatibilité attendue. Un Skyshard retiré est un objectif complété, il n'a donc pas de
  marqueur. Non testé en jeu.
- **Traductions de Skyshards**. Avec SKSE et Address Library, les quêtes de hold gardent les titres, énigmes et entrées
  du journal de votre Skyshards, quelle que soit sa langue, ou d'un plugin de traduction chargé entre Skyshards et ce
  patch. Rien à régler : le mod les lit à chaque démarrage du jeu. Prenez la version qui correspond à votre Skyshards.
  Sans SKSE, ces textes sont en anglais. La page de menu et les notifications sont toujours en anglais.
- **Autres plugins qui modifient les 9 quêtes de hold** (`DMN_SkyshardsSkyrim<Hold>`) : conflit, le dernier chargé
  l'emporte.

## Limites

- Système de quêtes Full uniquement.
- Aucun marqueur dans une hold dont la quête n'a pas encore démarré.
- Les textes d'une traduction rangés dans des fichiers `.STRINGS` séparés (plugin *localisé*) ne sont pas lus : ils
  restent en anglais.
- La boussole affiche au plus 16 marqueurs de quête à la fois, une limite du moteur ; la carte les affiche tous.
  Whiterun à elle seule (17 Skyshards restants au démarrage de sa quête), ou plusieurs holds suivies ensemble,
  peuvent dépasser cette limite : suivez une hold à la fois.
- Comme pour tout mod à scripts, la désinstallation en cours de partie est déconseillée : aucun dégât connu, mais des
  données de script restent dans la sauvegarde.

## Dépannage

Si une hold n'affiche aucun marqueur, vérifiez dans l'ordre :

1. La quête de la hold est suivie dans le Journal.
2. *Show quest markers* est activé dans la page de menu. SkyUI retiré après avoir désactivé les marqueurs ? Ouvrez
   la console et tapez `setpqv SkyshardsQM_SyncQuest MarkersHidden 0` : les marqueurs reviennent en quelques
   secondes, ou au chargement suivant.
3. Un Skyshard de cette hold a été absorbé (sinon sa quête n'a pas démarré).
4. Skyshards utilise son système de quêtes Full (livre Configurator, ou page de menu).
5. La version installée correspond à votre `Skyshards.esp` : une mauvaise version affiche une notification au
   chargement.
6. `SkyshardsQuestMarkers.esp` est activé et chargé après `Skyshards.esp`.
7. Dans la console, `sqv DMN_SkyshardsSkyrim<Hold>`, avec `<Hold>` parmi `Eastmarch`, `Falkreath`, `Haafingar`,
   `Hjaalmarch`, `ThePale`, `TheReach`, `TheRift`, `Whiterun` et `Winterhold` : les alias nommés d'après les Skyshards
   (`DMN_SkyshardWhiterun01`...) sont remplis pour chaque Skyshard restant.

Signalez un problème avec le [gabarit d'issue](https://github.com/LINDECKER-Charles/mod-skyshard-marker/issues/new/choose),
en joignant cette sortie de `sqv` et les lignes de votre journal Papyrus qui contiennent `SkyshardsQM`.

## Comment ça marche

<p align="center"><img src="docs/images/how-it-works.png" alt="Chaque objectif à énigme reçoit une cible qui pointe vers un alias de référence forcé sur son Skyshard ; absorber le Skyshard complète l'objectif et retire le marqueur." width="100%"></p>

Le plugin surcharge les 9 quêtes de hold. Pour chaque Skyshard, il ajoute un alias de référence forcé sur le Skyshard
(*Specific Reference*, avec le drapeau *Optional* pour qu'un alias impossible à remplir ne bloque jamais la quête) et
une cible, sur l'objectif dont l'énigme le décrit, qui pointe vers cet alias. Rien d'autre ne change dans ces quêtes :
les alias, stages et textes d'objectif existants sont conservés tels quels.

Deux petites quêtes l'accompagnent : `SkyshardsQM_SyncQuest`, en Papyrus vanilla, remplit les alias des quêtes de hold
déjà en cours après une installation ou un chargement ; `SkyshardsQM_ConfigQuest` porte la page de menu SkyUI et reste
inerte sans SkyUI. Leurs sources sont livrées dans l'archive (`Source/Scripts`) et vivent dans
[`src/Papyrus`](src/Papyrus).

L'association objectif / Skyshard vient de Skyshards lui-même : chaque hold a une quête auxiliaire dont les alias
tiennent ses Skyshards, et le code Papyrus de Skyshards complète l'objectif 10 × (N + 1) de la quête de hold quand le
Skyshard de l'alias N est absorbé. Chaque paire est ensuite recoupée avec la géographie (le Skyshard doit se trouver
dans la hold de la quête, et l'énigme doit correspondre au lieu nommé le plus proche), avec une correspondance stricte
108 pour 108 et le nombre attendu par hold : voir [`docs/original/mapping.csv`](docs/original/mapping.csv).

<p align="center"><img src="docs/images/skyshards-map.png" alt="Carte des 108 positions de Skyshards, colorées par hold" width="80%"></p>

## Compiler depuis les sources

<p align="center"><img src="docs/images/pipeline.png" alt="Chaîne du patcher : env, dump, map, build, verify, puis deploy ou package" width="100%"></p>

Le plugin est généré, jamais édité à la main : une application console C# bâtie sur
[Mutagen](https://github.com/Mutagen-Modding/Mutagen) lit `Skyshards.esp`, associe les objectifs, écrit le patch, le
vérifie, et seulement alors le publie.

Prérequis : Windows, le SDK .NET fixé par [`global.json`](global.json), Skyrim SE et une instance Mod Organizer 2 avec
Skyshards installé (détectés automatiquement). Compiler les scripts Papyrus demande aussi le Creation Kit, mais
seulement après une modification de `src/Papyrus` : voir [CONTRIBUTING.md](.github/CONTRIBUTING.md#scripts).

```sh
dotnet run --project src/SkyshardsQuestMarkers -- build     # génère, vérifie et publie dist/<variante>/
dotnet run --project src/SkyshardsQuestMarkers -- verify    # revérifie les versions publiées, n'écrit rien
dotnet run --project src/SkyshardsQuestMarkers -- deploy    # copie la version vérifiée dans son propre dossier de mod MO2
dotnet run --project src/SkyshardsQuestMarkers -- package   # zips de release reproductibles dans work/release/ (revérifiés)
dotnet test --solution SkyshardsQuestMarkers.slnx                      # tests unitaires, sans données du jeu
```

Compiler demande le jeu et MO2 : c'est une tâche de mainteneur, faite en local. `dist/` est commité, et la CI compile
et teste le code, puis emballe le `dist/` commité dans les archives de release (`package --from-dist`, contrôlé contre
le `docs/<variante>/verification.md` commité). Une release part quand une nouvelle
version arrive sur `main` avec une section de changelog datée : voir
[Releases](.github/CONTRIBUTING.md#releases) et
[`docs/TECHNICAL.fr.md`](docs/TECHNICAL.fr.md#chaîne-de-build-et-de-release). Pour vérifier un téléchargement, voir
[SECURITY.md](SECURITY.md#verify-a-release).

- `build --base <Skyshards.esp>` construit pour un autre `Skyshards.esp`, une traduction par exemple. Sauf si ce
  fichier est l'une des releases Nexus, les sorties vont dans `work/custom/` et `dist/` reste intact.
- Chaque version est contrôlée avant d'atteindre `dist/` : lecture brute du plugin et relecture Mutagen, diff avec les
  records de quête d'origine, alias, ANAM, cibles, quêtes ajoutées et scripts livrés. Les résultats sont dans
  `docs/<variante>/verification.md`.
- Le patcher ne fait que lire en dehors du dépôt. `deploy` est la seule exception : il écrit dans son propre dossier de
  mod MO2, et n'active jamais le mod.

Chaque verbe et chaque option est décrit dans [CONTRIBUTING.md](.github/CONTRIBUTING.md).

| Chemin | Contenu |
|---|---|
| `src/SkyshardsQuestMarkers/` | le patcher (C#, Mutagen) |
| `src/Papyrus/` | sources des scripts livrés |
| `tests/SkyshardsQuestMarkers.Tests/` | tests unitaires (xUnit) |
| `data/riddle-review.csv` | relecture manuelle des énigmes, une entrée de l'association |
| `docs/<variante>/` | association, contrôles de l'association et rapport de vérification de chaque version |
| `dist/<variante>/` | le dossier de mod vérifié de chaque version |
| `docs/images/`, `tools/visuals/` | visuels et leur générateur, `build.py`, qui les rend depuis le jeu installé et le modèle du Skyshard de Skyshards ([crédits](docs/images/CREDITS.md)) |
| `docs/nexus/` | page Nexus, fichiers, permissions et checklist de publication |
| `docs/TECHNICAL.fr.md` | fonctionnement du patch, pour les contributeurs ([English](docs/TECHNICAL.md)) |
| `docs/REPORT.md` | rapport de production : environnement, décisions, résultats de vérification (en français) |
| `release/` | publieur Nexus (Python, bibliothèque standard seule) |
| `.github/` | CI, gabarits d'issue et de pull request, [guide de contribution](.github/CONTRIBUTING.md), [changelog](.github/CHANGELOG.md) |

## Crédits et licence

- **Deadmano** : [Skyshards](https://www.nexusmods.com/skyrimspecialedition/mods/60748), le mod pour lequel ce patch est
  construit ([sources](https://github.com/Deadmano/skyrim-se-skyshards), GPL-3.0-or-later).
- **WhereDeadAngelsLie** : [Skyshards - Tweaks and ESLed](https://www.nexusmods.com/skyrimspecialedition/mods/115820),
  le `Skyshards.esp` ESL visé par la version `esl`.
- **Équipe SkyUI** : l'API MCM.

Signalez une faille de sécurité en privé : voir [SECURITY.md](SECURITY.md).

Skyshards Quest Markers est un logiciel libre sous [licence publique générale GNU v3.0 ou ultérieure](LICENSE). Le
plugin embarque les records de quête de hold de Skyshards, énigmes comprises, qui restent l'œuvre de Deadmano.
