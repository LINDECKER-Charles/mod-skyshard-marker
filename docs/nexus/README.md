# Publication sur Nexus Mods

Page du mod : <https://www.nexusmods.com/skyrimspecialedition/mods/204115>, créée le 2026-12-20 et **publiée** le
même jour en 1.1.1 (jeu **Skyrim Special Edition**, domaine `skyrimspecialedition`, catégorie *Patches*). Ce fichier
garde ce qui va dans chaque champ du formulaire, et dit comment les versions suivantes partent d'elles-mêmes. Tout le
texte destiné aux joueurs est dans ce dossier. L'ordre des étapes est dans `publication-checklist.md`.

**Deux fichiers sur Nexus, tous deux principaux** (même plugin `SkyshardsQuestMarkers.esp`, un seul à installer) :

- `esl` : pour « Skyshards - Tweaks and ESLed » (fichier *ESL Patch*, qui remplace `Skyshards.esp`) ;
- `original` : pour Skyshards 1.6.0 seul.

Les archives sont construites par la CI depuis les dossiers `dist/` commités et publiées sur la release GitHub
`v<version>` (deux zips, `SHA256SUMS.txt`, attestation SLSA). Le workflow `.github/workflows/nexus.yml` les envoie de là
sur Nexus. Le **premier** envoi se fait à la main, avec ces mêmes fichiers (jamais une reconstruction locale).

> Les noms de champs, catégories et tags du formulaire sont indicatifs : reprendre ceux que propose le formulaire, et
> prévisualiser la description dans l'éditeur Nexus avant de publier (balises BBCode `[line]`, `[spoiler]`, `[size]`).

| Fichier | Champ Nexus |
|---|---|
| `summary.txt` | *Brief overview* (350 caractères au plus) |
| `description.bbcode` | *Description* (éditeur en BBCode, puis coller) |
| `esl-description.txt` | Description du fichier `esl` (255 caractères au plus) |
| `original-description.txt` | Description du fichier `original` (255 caractères au plus) |
| `requirements.md` | *Nexus mods requirements*, page, tags |
| `permissions.md` | *Permissions & credits* |
| `changelog.md` / `../../.github/CHANGELOG.md` | *Changelogs* (section de la version) |
| `sticky-post.bbcode` | Post épinglé de l'onglet *Posts* |
| `screenshots.md`, `../images/*.png` | *Images* (1920 × 1080, 16:9) |

## Avant de publier

1. **Dépôt GitHub public** et poussé : la description affiche son image par l'URL
   `raw.githubusercontent.com/LINDECKER-Charles/mod-skyshard-marker/main/docs/images/nexus-cover.png` et renvoie vers le
   dépôt.
2. **Permissions** : publication sans demande préalable aux auteurs, sur la base de la GPL de Skyshards
   (`permissions.md`, décision du 2026-12-20). Les visuels sont rendus depuis les fichiers du jeu et ne contiennent
   aucun art de mod tiers hormis le Skyshard, rendu depuis le modèle GPL de Skyshards (`docs/images/CREDITS.md`).
3. **Release GitHub** : `PatchSettings.Version` arrivée sur `main`, sans tag existant, avec sa section **datée** dans
   `.github/CHANGELOG.md` (pas `Unreleased`) → la CI publie `v<version>` avec
   `SkyshardsQuestMarkers-<version>-esl.zip`, `SkyshardsQuestMarkers-<version>-original.zip`, `SHA256SUMS.txt` et
   l'attestation. Les fichiers de Nexus se prennent sur **cette release** :
   `gh release download v<version> --dir work/nexus-upload` (`work/` est ignoré par git). Pas dans `artifacts/` :
   `package --from-dist` l'efface et le régénère, et l'envoi partirait d'une reconstruction locale.
4. **Vérifier le contenu** de chaque archive et le SHA-256 contre `SHA256SUMS.txt` (liste ci-dessous).

## Créer la page

Formulaire « Add a mod » sur la page du jeu (<https://www.nexusmods.com/skyrimspecialedition>) :

| Champ | Valeur |
|---|---|
| Mod name | `Skyshards Quest Markers` |
| Brief overview | contenu de `summary.txt` |
| Category | *Patches* |
| Language | English |
| Version | `1.0.0` |
| Author | ton pseudo Nexus |
| Adult content | non |
| Description | contenu de `description.bbcode` (éditeur en BBCode avant de coller) |

Compléter ensuite :

- **Requirements** : tableau de `requirements.md` (Skyshards 60748 pour les deux fichiers, Tweaks and ESLed 115820 pour
  le fichier `esl`, SkyUI 12604 optionnel).
- **Permissions & credits** : `permissions.md`, Donation Points désactivés.
- **Images** : couverture en premier, ordre de la galerie et légendes de `screenshots.md`.
- **Tags** : ceux de `requirements.md`, limités à ce que propose le sélecteur.
- **Post épinglé** : `sticky-post.bbcode` dans l'onglet *Posts*, puis l'épingler.
- **Sources** : le lien du dépôt est dans la description (section *Source code*).

## Fichiers

**Deux fichiers, sans fichier principal unique** : ne pas cocher *Set as primary file for download*, pour que la page
liste les deux boutons de téléchargement et que chacun prenne celui qui correspond à son `Skyshards.esp`. Les deux ont
la **même version** (`1.0.0`) et sont envoyés pour la même release.

Le nom d'un fichier tient en **50 caractères**, faits de lettres, chiffres, espaces et `_ ' ( ) . -` ;
`python -m release.nexus check --version <version>` refuse un `displayName` qui en sortirait, comme une description
de plus de 255 caractères. La version proposée par défaut est `1` : toujours saisir celle de `PatchSettings.Version`.

**Premier envoi, à la main** (*Add file*, deux fois) :

| Champ | Fichier `esl` | Fichier `original` |
|---|---|---|
| File | `work/nexus-upload/SkyshardsQuestMarkers-1.0.0-esl.zip` | `work/nexus-upload/SkyshardsQuestMarkers-1.0.0-original.zip` |
| Display name | `Skyshards Quest Markers - Tweaks and ESLed` | `Skyshards Quest Markers - Original Skyshards` |
| File category | Main | Main |
| File version | `1.0.0` (jamais `1`) | `1.0.0` |
| Description | `esl-description.txt` | `original-description.txt` |
| Set as primary file | non coché | non coché |
| Mod manager download | activé (archive standard, déposée telle quelle) | activé |

Contenu de chaque archive : `SkyshardsQuestMarkers.esp`, `Scripts/SkyshardsQM_Sync.pex`,
`Scripts/SkyshardsQM_PlayerAlias.pex`, `Scripts/SkyshardsQM_Config.pex`, `Source/Scripts/*.psc`,
`Source/Scripts/SkyshardsQM_LICENSE.txt`, et l'installeur FOMOD `fomod/info.xml`, `fomod/ModuleConfig.xml`,
`fomod/images/banner.png`. MO2 et Vortex l'affichent à l'installation et ne le copient pas dans le dossier du mod.

Puis reporter dans `release/nexus.json` : `page` (URL de la page), `modId` et, pour `esl` et `original`, le `fileId`.
`modId` (*Unique Mod ID*) et `fileId` (*File ID*) sont les identifiants de l'onglet *Advanced* du fichier
(Manage → Files → ⋮ → Advanced) ; `modId` n'est pas le numéro de l'URL. Tant que `page`, `modId` et les `fileId` valent
`null`, `python -m release.nexus check --version <version>` (lancé aussi par la CI, hors ligne) vérifie le reste
(déclaration, noms, descriptions, changelog, et le texte de la page : résumé de 350 caractères au plus sur une ligne,
BBCode de `description.bbcode` et `sticky-post.bbcode` bien formé avec les seules balises de l'éditeur, aucun `{{…}}`,
liens `http(s)`, images `https`, fichiers `raw.githubusercontent.com` du dépôt existants) et `publish` refuse de partir.

**Aperçu hors ligne** : `python -m release.nexus preview --version <version> [--out <fichier>]` écrit une page HTML
autonome (défaut `work/nexus-preview/index.html`) : résumé, description rendue, les deux fichiers, post épinglé. Les
images du dépôt y pointent vers `docs/images/` du checkout, donc fidèles à la branche courante. Ce n'est pas le rendu de
Nexus : l'éditeur du site reste le dernier contrôle.

## Configuration GitHub

Le workflow `Nexus Mods` (`.github/workflows/nexus.yml`) ne part que de `main` et seulement si :

- l'environnement `nexus-mods` existe, ouvert à la seule branche `main` (sans relecteur requis : une approbation en
  attente bloquerait l'envoi). Le créer et le restreindre **avant** de poser `NEXUS_PUBLISH=true` : sinon GitHub le crée
  sans restriction au premier run ;
- il porte le secret `NEXUS_API_KEY`, la clé d'API Nexus, tirée du coffre du mainteneur :
  `gh secret set -f <fichier> --env nexus-mods`, jamais en clair dans une commande ;
- la **variable de dépôt** (pas d'environnement) `NEXUS_PUBLISH` vaut `true` : la passer à autre chose coupe l'envoi sans toucher au code.

Le job `nexus` de `ci.yml` appelle ce workflow à chaque push sur `main` dont la section de changelog est datée.
À poser **seulement** une fois la page publiée et `release/nexus.json` complété (`modId` et les deux `fileId`) : avant,
chaque push d'une version publiée échoue (`publish` refuse un `modId` ou un `fileId` nul).

## Versions suivantes

1. Relever `PatchSettings.Version`, régénérer `dist/` (`dotnet run --project src/SkyshardsQuestMarkers -- build` puis
   `verify`), recommiter `dist/` **et** `docs/esl/`, `docs/original/` (rapport de vérification **et** `mapping.csv` : la CI
   contrôle les octets du premier et les marqueurs du plugin contre le second) et dater la section de la version dans `.github/CHANGELOG.md`. Pousser sur `main`.
2. La CI vérifie hors ligne la déclaration et le changelog, construit les deux archives depuis `dist/`
   (`package --from-dist`, qui contrôle aussi HEDR 1.70, le flag ESL, les masters exactement `Skyrim.esm`, `Skyshards.esp`,
   la description commençant par la version, un `docs/<variante>/verification.md` de la bonne variante en N/N sans échec
   (base « fichier de la release », SHA-256 de la release Skyshards) et les marqueurs du plugin égaux aux 108 lignes de
   `docs/<variante>/mapping.csv`), publie la release GitHub `v<version>` (zips, `SHA256SUMS.txt`,
   attestation). Si le tag existe déjà et que le contenu des archives diffère, le job `release` échoue (« `dist/` a
   changé sans nouvelle version »).
3. `nexus.yml` télécharge les archives de cette release, contrôle leur SHA-256 et les envoie aux deux fichiers Nexus
   (`esl`, `original`). Une version déjà présente sur Nexus ne repart pas, et le publieur refuse de faire redescendre la
   version d'un fichier. Une pré-release SemVer n'est jamais envoyée sur Nexus (pré-release GitHub seulement). La
   re-tentative automatique ne vaut que tant que `PatchSettings.Version` reste la version concernée ; sinon, à la main :
   `gh workflow run nexus.yml --ref main -f version=<version>` (`workflow_dispatch`).

## Ce qui reste manuel

- Réponse aux auteurs de Skyshards et de Tweaks and ESLed s'ils demandent un changement ou un retrait.
- Tests en jeu et captures.
- Création de la page, **premier envoi** des deux fichiers, report des ids dans `release/nexus.json`, publication :
  faits (mod 204115, fichiers `esl` 8650947 et `original` 8650950). Les versions 1.0.0 à 1.1.1 ont été envoyées à la
  main ; les suivantes partent de la CI.
- Environnement `nexus-mods`, secret `NEXUS_API_KEY`, variable `NEXUS_PUBLISH=true` : en place depuis le 2026-12-20.
- Publication et modifications de la page depuis un navigateur piloté par une extension d'automatisation : Cloudflare
  y répond par un défi (`403`, en-tête `cf-mitigated: challenge`) sur les appels `api/flamework` du formulaire. Les
  enregistrements passent en général au second essai, la publication non : la faire depuis un onglet ordinaire.
- Description de la page, résumé, images, requirements, post épinglé : non gérés par la CI, seuls les fichiers et leur
  changelog suivent les versions. Les mettre à jour à la main quand ils changent.
- Suivi des onglets *Bugs* et *Posts* après publication.
