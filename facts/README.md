# Card facts by campaign catalog

The in-game era overview compares the previous and current catalogs for new collectible cards and changes to mana,
Attack, Health, Durability and minion type. The destination's `data/campaign/*-content.xml` can add a bilingual
`Introduction` and `CardChange` entries for changes in effects, including those implemented by an enchantment or
summoned token. Give the player-facing card ID and describe its old and new behavior in `ru` and `en`.

Put card definitions in one JSON file per catalog under `facts/`. The resource stem must match the era's `Content.cards` reference. Register the files for the intended build in `data/campaign/CampaignPackages.props`.

The era's `Content` binds each economy offer to a `Pack` with its `offer` ID and `clientBooster` enum name. Omit `offer` for a single unnamed pack. Set `reward="true"` on the pack awarded by the roadmap. The `ladder` attribute selects a deck catalog, `metaDeckGroup` adds its specified group to the shop, and individual `MetaDeck` entries select opponent decks by ID. The `classicMissions` and `arena` flags enable those activities. An era with both `classicMissions` and an adventure can enable `adventureMissions` for the first boss, first wing and full clear objectives. An adventure with a native client screen names its `clientAdventure` and optional `clientSaveKey` on its declaration.

An era with rule revisions can wrap its base `Content` and dated `Update` entries in `EraContent` in the same packaged descriptor. Include the rules files for the revisions available in each build. The engine selects the latest installed revision and keeps earlier rules available for saved packs.

The engine reads version 1. The root has `schemaVersion`, `meta`, `cards` and `coin`, the ID of the starting coin spell. Each card row has an ID, a numeric ID and integer tag pairs. Optional fields include the name, text, requirements, referenced tags, generated-card IDs and an effect recipe. Keep exact card references and stable collection IDs. The campaign engine tests show a complete original fixture.

For targeted spells, `spell-damage-target` uses the positive base damage from `TAG_SCRIPT_DATA_NUM_1` and applies Spell Damage. Use `damage-target` for fixed damage. A passive `Spell Damage +N` keyword must match the positive `SPELLPOWER` tag.

The `spell-damage-enemy-minions` recipe applies `TAG_SCRIPT_DATA_NUM_1` damage with Spell Damage to opposing minions. The `destroy-target-heal-hero` recipe uses `reqs` for the target and restores `TAG_SCRIPT_DATA_NUM_1` health to the caster's hero after destroying it.

For a discount on the next spell this turn, use `apply-controller-enchantment` on the spell and point `entourage` to one enchantment. The enchantment uses `next-spell-discount`, `TAG_ONE_TURN_EFFECT=1` and a positive discount in `TAG_SCRIPT_DATA_NUM_1`.

For a minion that grants Charge to friendly minions that finish summoning, use `grant-charge-on-friendly-summon`. Set the inclusive attack limit in `TAG_SCRIPT_DATA_NUM_1` and point `entourage` to a `grant-charge` enchantment.

The `draw-from-deck-by-race` recipe selects random matching minions from the caster's deck. Set the number of draws in `TAG_SCRIPT_DATA_NUM_1` and the race in `TAG_SCRIPT_DATA_NUM_2`. The `damage-hero-draw` hero power applies `TAG_SCRIPT_DATA_NUM_1` damage to the caster's hero and draws one card.

The `replace-hero-with-weapon` battlecry expects two `entourage` IDs in order, a replacement hero and a weapon. Link the replacement's hero power in its hero row. Replacement heroes are excluded from starting-hero selection.

A minion with the `COMBO` tag can use `combo-summon` with one minion ID in `entourage`. The `combo-damage-target` recipe uses `REQ_TARGET_FOR_COMBO` and the positive damage amount in `TAG_SCRIPT_DATA_NUM_1`.

The `control-enemy-minion` recipe requires an opposing minion target. Its `reqs` can also set an attack limit and specify the number of free slots needed when a valid target is available with `REQ_MINION_CAP_IF_TARGET_AVAILABLE`. `swap-target-attack-health` uses the target's current attack and health and expects one `set-stats-from-script` enchantment in `entourage` to record the swap.

Use `choose-one` with `CHOOSE_ONE=1` on a minion or spell. Its `entourage` lists two distinct uncollectible spell IDs in the displayed order. Each option supplies its effect and play requirements. The `choose-one-transform` recipe requires `transform-choice-source` on each option with one resulting minion ID in its own `entourage`.

Use `draw`, `gain-armor` or `damage-enemy-hero` with the amount in `TAG_SCRIPT_DATA_NUM_1`. The damage recipe applies Spell Damage when cast by a spell. `equip-weapon` expects one weapon ID in `entourage`. `armor-and-hero-enchantment` gives the stated armor and attaches the one enchantment in `entourage` to the hero.

Use `summon-missing-entourage` with distinct minion IDs and both `REQ_NUM_MINION_SLOTS` and `REQ_ENTIRE_ENTOURAGE_NOT_IN_PLAY`. The recipe chooses among the listed minions absent from the friendly board. `end-turn-heal-friendly-minions` heals friendly minions for the stated amount at the end of the source's controller's turn.

A `stat-enchantment` adds attack from `TAG_SCRIPT_DATA_NUM_1` and health from `TAG_SCRIPT_DATA_NUM_2`, and grants Taunt or Charge when their tags are set. Use `TAG_ONE_TURN_EFFECT=1` for a temporary buff. Provide one enchantment ID in `entourage` to apply it to a target, the hero, friendly characters or friendly minions. `apply-target-enchantment-and-draw` draws the specified number of cards after the buff. Board and adjacency aura recipes require the `AURA` tag and a permanent enchantment. Race-specific auras read the race from `TAG_SCRIPT_DATA_NUM_2`.

Deathrattle, secret and trigger recipes resolve their tokens and enchantments from the same catalog. A minion can use `trigger:<event>:<operation>` with one `entourage` ID for an operation that summons, generates or applies an enchantment. Positive counts and damage use `TAG_SCRIPT_DATA_NUM_1`. Race-specific events read `TAG_SCRIPT_DATA_NUM_2`. `CampaignTriggers.cs` and `CampaignSecrets.cs` list supported events and operations. The `deathrattle-summon` recipe expects one minion ID in `entourage` and defaults to one summoned minion.

Freeze recipes use `FREEZE=1`. `spell-damage-and-freeze` damages and freezes the selected character for a targeted spell, or enemy minions for an untargeted spell. `freeze-or-damage-target` applies damage to an already frozen character. `freeze-enemy-minions` affects only opposing minions. `freeze-damage-adjacent-minions` freezes the selected minion and its neighbors, then damages those same minions.

Use `destroy-target-minion`, `silence-target` and `return-target-to-hand` with minion targeting requirements. `destroy-minion-draw-opponent` additionally draws the stated number of cards for the opponent. `spell-damage-all`, `spell-damage-all-minions` and `spell-damage-enemies` apply Spell Damage to their respective groups. `split-spell-damage` applies Spell Damage to the number of single-point hits.

In combined damage, healing, armor and draw recipes, use `TAG_SCRIPT_DATA_NUM_1` for the first amount and `TAG_SCRIPT_DATA_NUM_2` for the second. The `spell-damage-target-draw-if-dead` and `spell-damage-target-draw-if-alive` recipes draw according to the target's state after the damage. `draw-both` uses one amount for each player. `draw-for-damaged-friends` counts the friendly hero and minions with missing health. `combo-spell-damage-target` reads the normal and Combo damage in that order. `combo-target-enchantment` uses the normal and Combo enchantment IDs in that order.

The `summon-per-enemy-minion` spell recipe requires exactly one minion ID in `entourage`. It counts the enemy minions when the spell resolves and summons up to the available board space. Use `reqs` to declare any separate play restrictions.

A catalog with `"identity":"client"` uses numeric IDs resolved from the installed client. Omit `dbf`, `name`, `text` and the numeric `HERO_POWER` tag in these definitions. Give each hero a `heroPower` string pointing to a hero-power row. Every row must declare an `effect`, using `none` for an entity with no activated effect. The client displays its own names and rules text in the current locale, and the engine uses the tags and effects in the catalog. Use `clientId` to select another installed definition for display while keeping the catalog ID for rules and saves. The plugin refuses missing native IDs and native card types that differ from the catalog. Saves pin the resolved IDs.

For historical `transform-choice-source` spell options that the current client represents as minions, set `clientType` to 4. The resolver checks that native type, and the engine keeps the historical spell type for targeting and effects.

The bundled `data/campaign/<catalog>-stats.xml` supplies authoritative numeric properties for client-identity catalogs with an era snapshot. The engine applies it before constructing the game definitions and includes its bytes in the save fingerprint. An ID or type missing from that snapshot blocks loading. The snapshot describes base stats; effect amounts and dependencies remain in the catalog.

Run `python tools/compare_card.py EX1_095` from the repository root to print a card's definition, historical stats and changes from the preceding snapshot. The command includes encounter-only files when present and exits with status 1 if the ID is absent everywhere.

The optional catalog-level `matchRules` array selects versioned rules for the match. `ogre-redirection/1` enables the historical Ogre and Mogor attack rolls. `random-pool-includes-source/1` lets the generating card appear in its own pool. An empty array disables both. Older snapshots that omit the array use both rules when they include the `gvg-legacy` recipe. Catalogs loaded with the same client identity resolver instance share definitions. Use a separate resolver for each ID table and pass the corresponding catalog in `GameConfig` when restoring a campaign snapshot.

To test client identity mode in `HsSim campaign`, pass a local `client-ids.json` as the last argument. It is a JSON object mapping each `clientId` or unaliased campaign string ID to a numeric ID. The simulator displays string IDs for these cards. This lookup file supplies numeric IDs for headless tests.

Campaign profiles store their rules revision and a fingerprint of the rules that affect persisted progress.
Pack prices, crafting costs and refunds, starting balances and opponent decks can change within a revision.
An existing profile keeps its balances and every card drawn for an unopened pack. Changing the contents of a
pack pool or the card catalog requires a separate migration. A saved match still checks its full catalog fingerprint.
The three original previews declare their published Windows and Linux rules hashes in `legacyHashes`.
The loader accepts those hashes only when the rules match the corresponding `legacyShape`.

For a named update, declare a chronological `Update` with its own `Content` and unique rules ID.
Keep earlier resources available to validate packs that players already own. The installed game selects
the latest available revision and resolves older purchases against the revision recorded on each pack.

Build the campaign with `dotnet build plugin/OfflineProbe.csproj -c Release`. It packages Classic 2014, Curse of Naxxramas, Goblins vs Gnomes and Blackrock Mountain with their content and rules from `data/campaign/`. The campaign uses its own profiles and the installed client's card definitions. Reaching Legend unlocks the next era in the same profile. Naxxramas uses snapshot `1.2.0.6485`, with the Classic pack pool and 29 craftable Naxxramas cards. Every first victory over a Normal boss grants two copies of its original reward card. Completing a wing also grants its original legendary reward, with two legendary cards for the Construct Quarter. The five wings award 36 copies of 21 distinct cards and 2,900 Arcane Dust in total. Each wing grants its dust after its last boss is defeated for the first time. Campaign profiles saved before version 7 receive the dust and adventure objectives for recorded victories when opened. Version 2 profiles also receive the missing card rewards, preserving the original scenario 273 grant.

The Naxxramas ladder starts with training and budget decks and draws from the ten shop recipes from Gold onward. The lists are campaign builds based on archetypes played in 2014. Both themed chapters still yield Classic packs and prioritize eligible cards from the selected deck. Adventure rewards and Dust supply Naxxramas cards.

Goblins vs Gnomes uses snapshot `2.0.0.7234`. The campaign catalog adds all 123 collectible cards and their match definitions to the earlier card pool. The shop offers Classic and Goblins vs Gnomes packs for 100 in-game gold each. The two offers have separate pools. A sealed pack carries the offer and rules it was purchased under, so its cards stay the same after a transition or restart. The GvG ladder uses training, budget and meta decks. Its ten meta decks are available as shop recipes and become ranked opponents from Gold onward. Era quests progress through playing Mechs and Spare Parts in ranked matches. Their themed rewards use the GvG pool, while Classic cards are still available from Classic packs. In `HsSim campaign`, use `buy classic` or `buy gvg`.

Blackrock Mountain uses snapshot `2.4.0.8311`. The catalog adds all 31 collectible Blackrock Mountain cards and 19 match dependencies to the GvG pool. The adventure awards the normal copies. Classic and GvG packs keep their existing card lists. The shop includes the 30-card Patron Warrior list played by Impact in April 2015. The recipe uses owned cards, including two Grim Patrons and Emperor Thaurissan. The catalog retains launch-era Warsong Commander and applies the January 2015 Undertaker change. [Impact’s tournament list](https://www.hearthpwn.com/decks/236640-dh-spring-2015-impacts-grim-patron) · [8311 English snapshot](https://api.hearthstonejson.com/v1/8311/enUS/cards.json) · [8311 Russian snapshot](https://api.hearthstonejson.com/v1/8311/ruRU/cards.json)

The fifteen normal Naxxramas encounters in `CampaignEras.xml` use the published Normal boss deck lists and local encounter rules. Boss decks can use uncollectible cards and specify their own deck size and copy counts. Patchwerk starts with Hook and an empty deck. He skips the opening deal and natural draw, and effects that make him draw still cause fatigue. The campaign loads the boss-only cards and other encounter definitions from `curse-of-naxxramas.encounters.json`. It pins their 6485 base stats in the match catalog fingerprint. The collection profile uses its base-catalog fingerprint.

Run the packaged campaign checks with `dotnet run --project tests/campaign-engine/CampaignEngineTests.csproj -c Release`. These checks exercise the historical card rules, all fifteen encounter starts and hero powers, locked encounters, rewards, profile transition and reuse of the saved hero, deck and unopened packs.

For translated catalogs with their own text, add `<catalog>.<locale>.json` and register it as a `CampaignLocale` in `data/campaign/CampaignPackages.props`. That manifest selects the resources embedded by release and preview builds. A translation is keyed to the English text of the same version. The plugin uses English when a translation is missing or stale.

Record the data source, its version, the rules that were checked and any unresolved differences in the audit.

The previous Violet Hold facts and their proof suites are available at Git revision `e24aa018e0ecc0c87736beab5be1e3d8759e7cdf`.

### Blackrock Mountain encounter sources

The 17 Normal encounters, 17 Heroic encounters and nine class challenges use the mission IDs, localized titles, boss heroes and class heroes from build `2.4.0.8311`. Its board table identifies Blackrock Mountain as board 7. The mission table requires sequential Normal clears within each purchased wing. Clearing the wing unlocks its Heroic bosses and class challenges. Every card grant has a matching golden crafting unlock on the same reward action. Heroic completion grants card back 21. [Scenario and reward tables](https://github.com/HearthSim/hsdata/tree/8311/DBF)

The encounter-only definitions use the original card tags, phase heroes and powers. Boss lists and fixed class decks use the Hearthstone Wiki revisions before August 2015, with the April boss guides used to cross-check counts. The original Heroic Chromaggus deck contains Nozdormu (`EX1_560`). His later replacement with Ysera belongs to a subsequent version. [Build 8311 card definitions](https://github.com/HearthSim/hsdata/blob/8311/CardDefs.xml), [class decks](https://hearthstone.wiki.gg/wiki/Special:PermanentLink/552491), [2015 Chromaggus deck](https://hearthstone.wiki.gg/wiki/Special:PermanentLink/168964), [wing and boss guides](https://www.icy-veins.com/hearthstone/blackrock-mountain-guide)

Four published deck tables disagree on specific entries. The campaign follows the April guides where they agree with the corrected wiki tables. Heroic Coren has two Boulderfist Ogres and 36 cards. Grimstone has The Beast in the disputed legendary slot. Normal Garr has two Rockbiter Weapons and two Volcanic Lumberers. Heroic Garr includes two Marks of the Wild. Geddon has three Flame Imps and two Fireguard Destroyers on both difficulties. For Heroic Razorgore, the build's 30 Health and the 15 Armor reported by two launch-week guides give the starting total of 45. [Coren](https://www.icy-veins.com/hearthstone/coren-direbrew-grim-buzzler-guide-with-cheap-decks-for-blackrock-mountain), [Grimstone](https://www.icy-veins.com/hearthstone/high-justice-grimstone-dark-iron-arena-guide-with-cheap-decks-for-blackrock-mountain), [Garr](https://www.icy-veins.com/hearthstone/garr-guide-with-cheap-decks-for-blackrock-mountain), [Geddon](https://www.icy-veins.com/hearthstone/baron-geddon-guide-with-cheap-decks-for-blackrock-mountain), [HearthPwn](https://www.hearthpwn.com/guides/843-razorgore-the-untamed-boss-guide), [TouchArcade](https://toucharcade.com/2015/04/24/hearthstone-blackrock-mountain-adventure-guide-and-tips-for-normal-and-heroic-blackwing-lair-wing-cheats/)
