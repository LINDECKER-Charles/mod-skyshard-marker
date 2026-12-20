# Publication checklist

Détail des champs et de l'envoi : `README.md`.

## 1. Dépôt GitHub public

- [x] Rendre le dépôt public (fait le 2026-12-20 ; la description Nexus le cite comme open source).
- [ ] Vérifier que `docs/images/nexus-cover.png` est joignable par `raw.githubusercontent.com/LINDECKER-Charles/mod-skyshard-marker/main/docs/images/nexus-cover.png`.

## 2. Permissions

- [x] Publication sans demande préalable aux auteurs, sur la base de la GPL de Skyshards (décision du 2026-12-20, `permissions.md`). Changement ou retrait si un auteur le demande.
- [ ] Choisir la réponse « Third-party content » du formulaire (`permissions.md`) : elle engage le mainteneur.

## 3. Tests en jeu

- [ ] Nouvelle partie, build ESL avec Skyshards - Tweaks and ESLed : le premier Skyshard d'une hold lance la quête ; marqueurs sur la carte et la boussole ; marqueur retiré à l'absorption.
- [ ] Nouvelle partie, build Original avec Skyshards 1.6.0 seul : mêmes contrôles.
- [ ] Sauvegarde existante avec des quêtes de hold en cours : marqueurs restaurés environ 5 secondes après le chargement, avec la notification.
- [ ] MCM : « Refresh quest markers » donne un nombre ; statuts par hold corrects ; mode Lite affiche « Not tracked ».
- [ ] Mauvais fichier (build ESL sur Skyshards original et l'inverse) : avertissement, marqueurs coupés.
- [ ] Limite de boussole de Whiterun : 17 marqueurs au départ, 16 sur la boussole, tous sur la carte.
- [ ] `sqv` sur au moins deux holds.

## 4. Captures

- [ ] Prendre les captures en jeu (`screenshots.md`). Les `illustration-*.png` ne valent ni capture ni test : elles tiennent la galerie en attendant, et chaque capture prise remplace l'illustration du même sujet.
- [ ] Si `docs/original/mapping.csv`, les scripts Papyrus, `dist/original/` ou les visuels ont changé : `python -I tools/visuals/build.py` (jeu installé requis, `tools/visuals/README.md`), puis relire les onze PNG (logo, cinq visuels, cinq illustrations).

## 5. Build local et release GitHub

- [x] `dotnet run --project src/SkyshardsQuestMarkers -- build`
- [x] `dotnet run --project src/SkyshardsQuestMarkers -- verify`
- [x] Commiter `dist/` **et** `docs/esl/`, `docs/original/` (rapport de vérification **et** `mapping.csv`) s'ils ont changé : la CI contrôle les octets de `dist/` contre ces rapports, la version du plugin, les masters et les marqueurs contre `mapping.csv`.
- [x] Dater la section `1.0.0` de `.github/CHANGELOG.md` (pas `Unreleased`).
- [x] `python -m release.nexus check --version 1.0.0` passe.
- [x] Pousser sur `main` : la CI publie la release GitHub `v1.0.0` (deux zips, `SHA256SUMS.txt`, attestation).
- [x] Télécharger la release (`gh release download v1.0.0 --dir work/nexus-upload`, jamais dans `artifacts/`), contrôler les SHA-256 et le contenu des archives (liste dans `README.md`).

## 6. Page Nexus et premier envoi manuel

- [x] Créer la page (jeu Skyrim Special Edition, catégorie Patches, contenu adulte non) : champs dans `README.md`. Brouillon non publié, mod 204115.
- [x] Résumé, description, requirements, permissions et crédits, changelog.
- [x] Déclaration « Generative AI usage » (champ obligatoire de l'onglet General) : choisie par le mainteneur, elle l'engage.
- [ ] Vérifier que les Donation Points sont désactivés pour ce mod (réglages Donation Points du compte).
- [x] Images : couverture en premier, ordre et légendes de `screenshots.md` (légendes des illustrations commençant par « Illustration: »).
- [x] Envoyer à la main les deux fichiers de la release GitHub, pris dans `work/nexus-upload/` (`README.md`, section Fichiers), sans fichier principal unique.
- [ ] Créer le post épinglé (`sticky-post.bbcode`).
- [x] Publier, puis relire la page en ligne : liens, spoilers, `{{` oubliés. Publié le 2026-12-20 en 1.1.1, par le mainteneur depuis un onglet Chrome ordinaire : un onglet piloté par une extension d'automatisation reçoit un défi Cloudflare (`403`, `cf-mitigated: challenge`) sur la publication.

## 7. Automatisation

- [x] Reporter `page`, `modId` et les `fileId` de `esl` et `original` dans `release/nexus.json` ; `python -m release.nexus check --version 1.0.0`.
- [x] Créer l'environnement `nexus-mods`, restreint à la branche `main`, et son secret `NEXUS_API_KEY`, **avant** `NEXUS_PUBLISH` (sinon GitHub crée l'environnement sans restriction au premier run).
- [x] Définir la variable de dépôt (pas d'environnement) `NEXUS_PUBLISH=true` (seulement une fois `modId` et les deux `fileId` renseignés : sinon chaque push d'une version publiée échoue). Fait le 2026-12-20, après l'envoi manuel de la 1.1.1 : la version suivante part de la CI.
- [x] Ajouter le lien de la page Nexus au README du dépôt.

## 8. Post-release

- [ ] Surveiller les onglets Bugs et Posts les premiers jours.
- [ ] Répondre en renvoyant au post épinglé ; demander les informations listées.
- [ ] Noter les problèmes récurrents pour une 1.0.1.
