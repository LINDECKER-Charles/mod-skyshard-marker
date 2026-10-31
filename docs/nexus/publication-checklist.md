# Publication checklist

## 1. Permissions

- [ ] Send the message to Deadmano (`outreach.md`).
- [ ] Send the message to WhereDeadAngelsLie (`outreach.md`).
- [ ] Wait for answers. Do not publish the ESL file without WhereDeadAngelsLie's answer, nor any file without Deadmano's.
- [ ] Fill the `{{PERMISSION_STATUS_*}}` placeholders in `permissions.md`; review that file.

## 2. Final in-game tests

- [ ] New game, ESL build with Skyshards - Tweaks and ESLed: first Skyshard of a hold starts the quest; markers on map and compass; marker gone after absorbing.
- [ ] New game, Original build with plain Skyshards 1.6.0: same checks.
- [ ] Existing save with running hold quests: markers restored about 5 seconds after load, with the notification.
- [ ] MCM: "Refresh quest markers" reports a count; statuses per hold are correct; Lite mode shows "Not tracked".
- [ ] Wrong file (ESL build on original Skyshards and the reverse): warning shown, markers off.
- [ ] Whiterun compass limit: 17 markers at start, 16 shown on the compass, all on the map.
- [ ] `sqv` check on at least two holds.

## 3. Build and package

From the repo root:

- [ ] `dotnet run --project src/SkyshardsQuestMarkers -- build`
- [ ] `dotnet run --project src/SkyshardsQuestMarkers -- verify`
- [ ] `dotnet run --project src/SkyshardsQuestMarkers -- package`
- [ ] Zips are in `work/release/`: `SkyshardsQuestMarkers-1.0.0-esl.zip` and `SkyshardsQuestMarkers-1.0.0-original.zip`, with `SHA256SUMS.txt`. `package` re-verifies each mod folder and reads every archive back before writing it; open one anyway and compare with the content list in `files.md`.

## 4. Screenshots

- [ ] Take the in-game shots (`screenshots.md`).

## 5. Nexus page

- [ ] Create the mod: game Skyrim Special Edition, category Patches, adult content no.
- [ ] Name `Skyshards Quest Markers`, version `1.0.0`, summary from `summary.txt`.
- [ ] Description from `description.bbcode`; replace `{{COVER_IMAGE_URL}}` and `{{AUTHOR_NEXUS_NAME}}` / other placeholders.
- [ ] Requirements from `requirements.md`.
- [ ] Permissions and credits from `permissions.md`; Donation Points disabled.
- [ ] Upload both main files with the names and descriptions from `files.md`.
- [ ] Upload images, cover first, in the gallery order of `screenshots.md`, with captions.
- [ ] Changelog from `changelog.md`.
- [ ] Create the sticky post from `sticky-post.bbcode` and pin it.
- [ ] Link the GitHub source in the page, publish.
- [ ] Reread the live page: links, spoilers, placeholders left over (search for `{{`).

## 6. GitHub

- [ ] Make the repository public.
- [ ] Tag `v1.0.0` on `main`.
- [ ] Create the GitHub release `v1.0.0` with the same two zips and `SHA256SUMS.txt`, notes from `.github/CHANGELOG.md`.
- [ ] Put the Nexus page link in the README.

## 7. Post-release

- [ ] Watch the Bugs and Posts tabs for the first days.
- [ ] Answer reports by pointing to the sticky post; ask for the requested info.
- [ ] Note recurring issues for a 1.0.1.
