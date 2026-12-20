# Publication checklist

Détail des champs et de l'envoi : `README.md`.

## 1. Dépôt GitHub public

- [x] Rendre le dépôt public (fait le 2026-12-20, avant les réponses des auteurs, par décision du mainteneur ; la description Nexus et les messages de permission le citent comme open source).
- [ ] Vérifier que `docs/images/nexus-cover.png` est joignable par `raw.githubusercontent.com/LINDECKER-Charles/mod-skyshard-marker/main/docs/images/nexus-cover.png`.

## 2. Permissions

- [ ] Envoyer le message à Deadmano (`outreach.md`).
- [ ] Envoyer le message à WhereDeadAngelsLie (`outreach.md`).
- [ ] Obtenir l'accord de Deadmano pour l'usage de sa couverture (bannière et image Nexus, `docs/images/CREDITS.md`) ; s'il refuse, remplacer `banner.png` et `nexus-cover.png` avant la publication Nexus.
- [ ] Attendre les réponses. Aucun fichier n'est envoyé sur Nexus sans la réponse de Deadmano, ni le fichier ESL sans celle de WhereDeadAngelsLie.
- [ ] Renseigner les `{{PERMISSION_STATUS_*}}` de `permissions.md` et `{{AUTHOR_NEXUS_NAME}}` de `outreach.md` ; relire ces fichiers.

## 3. Tests en jeu

- [ ] Nouvelle partie, build ESL avec Skyshards - Tweaks and ESLed : le premier Skyshard d'une hold lance la quête ; marqueurs sur la carte et la boussole ; marqueur retiré à l'absorption.
- [ ] Nouvelle partie, build Original avec Skyshards 1.6.0 seul : mêmes contrôles.
- [ ] Sauvegarde existante avec des quêtes de hold en cours : marqueurs restaurés environ 5 secondes après le chargement, avec la notification.
- [ ] MCM : « Refresh quest markers » donne un nombre ; statuts par hold corrects ; mode Lite affiche « Not tracked ».
- [ ] Mauvais fichier (build ESL sur Skyshards original et l'inverse) : avertissement, marqueurs coupés.
- [ ] Limite de boussole de Whiterun : 17 marqueurs au départ, 16 sur la boussole, tous sur la carte.
- [ ] `sqv` sur au moins deux holds.

## 4. Captures

- [ ] Prendre les captures en jeu (`screenshots.md`).

## 5. Build local et release GitHub

- [ ] `dotnet run --project src/SkyshardsQuestMarkers -- build`
- [ ] `dotnet run --project src/SkyshardsQuestMarkers -- verify`
- [ ] Commiter `dist/` **et** `docs/esl/`, `docs/original/` (rapport de vérification **et** `mapping.csv`) s'ils ont changé : la CI contrôle les octets de `dist/` contre ces rapports, la version du plugin, les masters et les marqueurs contre `mapping.csv`.
- [ ] Dater la section `1.0.0` de `.github/CHANGELOG.md` (pas `Unreleased`).
- [ ] `python -m release.nexus check --version 1.0.0` passe.
- [ ] Pousser sur `main` : la CI publie la release GitHub `v1.0.0` (deux zips, `SHA256SUMS.txt`, attestation).
- [ ] Télécharger la release (`gh release download v1.0.0 --dir work/nexus-upload`, jamais dans `artifacts/`), contrôler les SHA-256 et le contenu des archives (liste dans `README.md`).

## 6. Page Nexus et premier envoi manuel

- [ ] Créer la page (jeu Skyrim Special Edition, catégorie Patches, contenu adulte non) : champs dans `README.md`.
- [ ] Résumé, description, requirements, permissions et crédits (Donation Points désactivés), changelog.
- [ ] Images : couverture en premier, ordre et légendes de `screenshots.md`.
- [ ] Envoyer à la main les deux fichiers de la release GitHub, pris dans `work/nexus-upload/` (`README.md`, section Fichiers), sans fichier principal unique.
- [ ] Créer le post épinglé (`sticky-post.bbcode`).
- [ ] Publier, puis relire la page en ligne : liens, spoilers, `{{` oubliés.

## 7. Automatisation

- [ ] Reporter `page`, `modId` et les `fileId` de `esl` et `original` dans `release/nexus.json` ; `python -m release.nexus check --version 1.0.0`.
- [ ] Créer l'environnement `nexus-mods`, restreint à la branche `main`, et son secret `NEXUS_API_KEY`, **avant** `NEXUS_PUBLISH` (sinon GitHub crée l'environnement sans restriction au premier run).
- [ ] Définir la variable de dépôt (pas d'environnement) `NEXUS_PUBLISH=true` (seulement une fois `modId` et les deux `fileId` renseignés : sinon chaque push d'une version publiée échoue).
- [ ] Ajouter le lien de la page Nexus au README du dépôt.

## 8. Post-release

- [ ] Surveiller les onglets Bugs et Posts les premiers jours.
- [ ] Répondre en renvoyant au post épinglé ; demander les informations listées.
- [ ] Noter les problèmes récurrents pour une 1.0.1.
