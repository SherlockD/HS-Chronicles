# Working in the HS-Chronicles repository

For people and coding agents alike. Be direct and brief.

## Project scope and communication

- HS-Chronicles is an offline single-player mod for the player's installed Hearthstone client.
  Develop the plugin, campaign rules, local progression and supporting tools around that client.
  The installed client supplies the original game assets.
- In user-facing card explanations, use the Russian (`ruRU`) card name followed by the exact card ID
  in parentheses. Put only the ID in parentheses, as in `Огненный шар (CS2_029)`. If the selected
  snapshot has no Russian name for an archival entry, use its ID and report the localization gap.

## Campaign card sets

- Use `hs-campaign-card-set` for catalog preparation, historical verification and integration. For a full collection,
  reconcile the expected playable IDs against the verified IDs before calling the card work complete. Continue with
  each remaining group while its data and checks are available. A client-side blocker only holds the checks that need it.
- Report card coverage, the campaign lifecycle in HsSim, native packet checks and live client acceptance by their actual
  results. Activate an era in the release build and push it to `main` once the requested verification is complete,
  including the required live client checks. A local preview can be staged for acceptance.

## Build and test

- Build and test with one command: `python3 tests/run.py`. CI runs the same suites with `--ci`. It needs the .NET SDK that `global.json` names and Python 3.10 or newer, and no Hearthstone file (the `fx-harmony` suite also needs `mono` on `PATH`).
- `python3 tests/run.py --client <your Hearthstone folder>` also runs the `client`-tier suites and checks that need your own client; a suite that cannot run is skipped with a printed reason and counted, and CI treats a skip as a failure (see [docs/TESTING.md](docs/TESTING.md)).
- [docs/TESTING.md](docs/TESTING.md) says what each suite covers and which to run for which change.
  [docs/BUILDING.md](docs/BUILDING.md) builds the plugin, the launcher and the installer.
- Run the suites that cover what you changed before you open a pull request. Do not re-record a golden file to make a
  test pass; read [docs/TESTING.md](docs/TESTING.md) first.
- A change to what a played card sends to the client must also pass admission rule R7 in the `native-match` suite and
  a live check with a real mouse drag, because the client predicts a dragged play and silently ignores part of its
  history. See [Client drop prediction](docs/TESTING.md#client-drop-prediction).
- When a card asks a question many cards ask, such as which minions effects can see or which minion is left-most,
  use the engine's shared helper (for which minions effects can see, `BoardZone.Interactable` and its
  `Any`/`Count`/`First`/`LastInteractable` forms), not a loop of its own. If there is no helper and the same check
  is already written out in several cards, add one helper and move them onto it, and fix a bug in such a check
  there, not card by card. Copies drift: before #216, skipping Untouchable minions was written into some cards and
  missing from others.

## Branches, commits and pull requests

- HS-Chronicles is maintained by one developer. By default, commit and push changes directly to `main`.
- Follow the commit message style in [docs/GIT.md](docs/GIT.md).
- Run the scan before you push: `python3 tools/release_scan.py --source . --skip-git --allow-no-private-config --strict --trust-public-rules --public-rules tools/release_scan.public.json`.
- Contributions to `plugin/` and `installer/` come with the permission in `LICENSE-ADDITIONAL-PERMISSION.md`; see [.github/CONTRIBUTING.md](.github/CONTRIBUTING.md).
- Commit under your own name and an email you are happy to have public. Never rewrite published history, force-push,
  or skip the checks (`--no-verify`).

## Hard rules

- **No Hearthstone client files or assets.** Commit no client binaries, libraries, art, sound, decompiled code, or
  screenshots of game art. Your own client's libraries stay in the ignored `references/` folder.
- **No money, of any kind.** Nothing here takes payment or earns income, and no feature is paid.
- **No servers.** Nothing in this project hosts a server, an online mode or matchmaking.
- Do not commit credentials, keys, tokens, account data, or personal paths and machine names.
- `private/`, `references/`, `evidence/` and the locally built data in `.gitignore` are never committed.
- Card catalogs and their translations live in `facts/`, one catalog per meta.

## Where things are

`engine/` (rules, modified SabberStone, AGPL), `plugin/` (runs inside the game), `installer/` (launcher and setup),
`facts/` and `data/` (card facts, opponents, pools, shop, packs, progression), `tests/` and `sim/` (the public suites).

Keep temporary agent specs, plans and task breakdowns in the configured external workflow directory. Use YAML
frontmatter with `status`, `created`, `project`, `type` and `summary`. Update `status` as work progresses and preserve `created`.
Keep these working documents out of project commits. Leave existing documents in place.
