using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Snapshots;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.Campaigns
{
    /// <summary>A versioned set of card definitions shared by matches that select this catalog.
    /// As with the engine's other canonical definitions, clone a Card before modifying it.</summary>
    public sealed class CampaignCardCatalog
    {
        private static readonly Regex IdPattern = new Regex(@"\A[a-z0-9]+(?:-[a-z0-9]+)*\z");
        private static readonly Dictionary<string, CampaignCardCatalog> WithoutClient = new Dictionary<string, CampaignCardCatalog>();
        private static readonly ConditionalWeakTable<Func<string, CardType, int>, Dictionary<string, CampaignCardCatalog>>
            ByClient = new ConditionalWeakTable<Func<string, CardType, int>, Dictionary<string, CampaignCardCatalog>>();
        private static readonly HashSet<GameTag> SupportedTags = new HashSet<GameTag>
        {
            GameTag.CARDTYPE, GameTag.CLASS, GameTag.CARD_SET, GameTag.COLLECTIBLE, GameTag.RARITY, GameTag.AI_MUST_PLAY,
            GameTag.ELITE, GameTag.CARDRACE, GameTag.FACTION, GameTag.MULTIPLE_CLASSES, GameTag.SPELL_SCHOOL,
            GameTag.COST, GameTag.ATK, GameTag.HEALTH, GameTag.ARMOR, GameTag.DURABILITY, GameTag.HERO_POWER,
            GameTag.TAUNT, GameTag.WINDFURY, GameTag.DIVINE_SHIELD, GameTag.CHARGE, GameTag.STEALTH,
            GameTag.POISONOUS, GameTag.LIFESTEAL, GameTag.RUSH, GameTag.OVERLOAD, GameTag.SPELLPOWER,
            GameTag.CANT_ATTACK, GameTag.CANT_BE_TARGETED_BY_SPELLS, GameTag.CANT_BE_TARGETED_BY_HERO_POWERS,
            GameTag.TAG_SCRIPT_DATA_NUM_1, GameTag.TAG_SCRIPT_DATA_NUM_2, GameTag.BATTLECRY, GameTag.COMBO,
            GameTag.CHOOSE_ONE, GameTag.TAG_ONE_TURN_EFFECT, GameTag.AURA, GameTag.DEATHRATTLE, GameTag.SECRET, GameTag.FREEZE,
            GameTag.ImmuneToSpellpower, GameTag.SILENCE, GameTag.HIDE_STATS,
            GameTag.ENRAGED, GameTag.TOPDECK, GameTag.SPARE_PART, GameTag.FORGETFUL, GameTag.MEGA_WINDFURY, CombatRules.Cleave
        };
        private static readonly Dictionary<string, GameTag> PrintedKeywords = new Dictionary<string, GameTag>(StringComparer.OrdinalIgnoreCase)
        {
            ["Taunt"] = GameTag.TAUNT, ["Windfury"] = GameTag.WINDFURY, ["Divine Shield"] = GameTag.DIVINE_SHIELD,
            ["Charge"] = GameTag.CHARGE, ["Stealth"] = GameTag.STEALTH, ["Poisonous"] = GameTag.POISONOUS,
            ["Lifesteal"] = GameTag.LIFESTEAL, ["Rush"] = GameTag.RUSH
        };
        private readonly Dictionary<string, Card> _byId;
        private readonly Dictionary<int, Card> _byAssetId;
        private readonly Dictionary<string, string> _clientIds;
        private readonly Dictionary<string, Card> _byClientId;
        private readonly HashSet<Card> _replacementHeroes = new HashSet<Card>();
        private readonly string _coinId;
        private readonly Lazy<ContinuationRegistry> _continuations;

        public string Id { get; }
        public bool UsesClientIdentity { get; }
        public IReadOnlyList<Card> All { get; }
        internal OfflinePoolManifest Pools { get; }
        internal CampaignMatchRules MatchRules { get; }
        internal string ProfileCatalogHash { get; }
        internal ContinuationRegistry Continuations => _continuations.Value;

        private CampaignCardCatalog(CardFacts.Document facts, string hash, string profileCatalogDigest)
        {
            Id = facts.Meta;
            UsesClientIdentity = facts.UsesClientIdentity;
            _coinId = facts.CoinId;
            _byId = new Dictionary<string, Card>(StringComparer.Ordinal);
            _byClientId = new Dictionary<string, Card>(StringComparer.Ordinal);
            _byAssetId = new Dictionary<int, Card>();
            _clientIds = new Dictionary<string, string>(StringComparer.Ordinal);
            var cards = new List<Card>(facts.Cards.Length);
            foreach (var row in facts.Cards)
            {
                if (string.IsNullOrWhiteSpace(row.Id) || row.Id.StartsWith("$", StringComparison.Ordinal) || row.AssetId <= 0 ||
                    _byId.ContainsKey(row.Id) || _byAssetId.ContainsKey(row.AssetId))
                    throw new InvalidDataException("Invalid or conflicting campaign card identity: " + row.Id);

                var card = CardLoader.Build(row, overlay: true, campaign: this);
                if (card.Type != CardType.HERO && card.Type != CardType.HERO_POWER && card.Type != CardType.MINION &&
                    card.Type != CardType.SPELL && card.Type != CardType.WEAPON && card.Type != CardType.ENCHANTMENT)
                    throw new InvalidDataException("Unsupported campaign card type: " + row.Id);
                _byId.Add(card.Id, card);
                _byAssetId.Add(card.AssetId, card);
                if (row.ClientId != null) _clientIds.Add(card.Id, row.ClientId);
                if (UsesClientIdentity) _byClientId.Add(row.ClientId ?? card.Id, card);
                cards.Add(card);
            }
            if (cards.Count == 0) throw new InvalidDataException("Campaign card catalog is empty: " + Id);
            if (Coin?.Type != CardType.SPELL)
                throw new InvalidDataException("Campaign card catalog has no starting coin spell: " + Id);
            bool usesLegacyGvg = facts.Cards.Any(row => row.EffectId == CampaignGvgEffects.Recipe);
            MatchRules = new CampaignMatchRules(facts.MatchRules, usesLegacyGvg);
            var gvgDefinitions = usesLegacyGvg ? CampaignGvgEffects.Definitions(FromId) : null;
            var brmDefinitions = facts.Cards.Any(row => row.EffectId == CampaignBrmEffects.Recipe) ? CampaignBrmEffects.Definitions(FromId) : null;
            // Bind enchantments first and choice cards after their options' effects.
            foreach (var row in facts.Cards.OrderBy(row => _byId[row.Id].Type == CardType.ENCHANTMENT ? 0 :
                _byId[row.Id].ChooseOne ? 2 : 1))
            {
                var card = _byId[row.Id];
                if (row.EffectId == CampaignGvgEffects.Recipe)
                    CampaignGvgEffects.Apply(card, gvgDefinitions, FromId);
                if (row.EffectId == CampaignBrmEffects.Recipe)
                {
                    CampaignBrmEffects.Apply(card, brmDefinitions, FromId);
                    if (card.Id == "BRM_027") _replacementHeroes.Add(FromId("BRM_027h"));
                }
                if (card.Entourage.Any(id => FromId(id) == null))
                    throw new InvalidDataException("Campaign card has an unknown entourage card: " + card.Id);
                if (card.Type == CardType.HERO && FromAssetId(card[GameTag.HERO_POWER])?.Type != CardType.HERO_POWER)
                    throw new InvalidDataException("Campaign hero has an unknown hero power: " + card.Id);
                BindEffect(card, row.EffectId);
                CampaignHandGlow.Bind(card, row.EffectId);
            }
            if (!cards.Any(IsStartingHero))
                throw new InvalidDataException("Campaign card catalog has no starting hero: " + Id);

            All = cards.AsReadOnly();
            _continuations = new Lazy<ContinuationRegistry>(() => new ContinuationRegistry(All));
            Pools = new OfflinePoolManifest(this, hash);
            ProfileCatalogHash = hash == profileCatalogDigest ? Pools.Hash : Pools.HashWithCatalogDigest(profileCatalogDigest);
        }

        private void BindEffect(Card card, string effectId)
        {
            foreach (var tag in card.Tags)
                if (tag.Value != 0 && !SupportedTags.Contains(tag.Key))
                    throw new InvalidDataException("Unsupported campaign rule tag " + tag.Key + " (" + card.Id + ")");

            if (effectId == CampaignBrmEffects.Recipe || effectId == CampaignGvgEffects.Recipe || CampaignGvgEffects.BindHeroPower(card, effectId)) return;

            if (CampaignRandomEffects.Bind(card, effectId, FromId) || CampaignClassicStatsEffects.Bind(card, effectId, FromId) ||
                CampaignClassicTriggerEffects.Bind(card, effectId, FromId) || CampaignClassicSpellEffects.Bind(card, effectId, FromId) ||
                CampaignNaxxEffects.Bind(card, effectId, FromId) || CampaignBossPowers.Bind(card, effectId, FromId) ||
                CampaignBlackrockEncounter.Bind(card, effectId, FromId) || CampaignBossDeckEffects.Bind(card, effectId, FromId)) return;

            int amount = card[GameTag.TAG_SCRIPT_DATA_NUM_1];
            int secondaryAmount = card[GameTag.TAG_SCRIPT_DATA_NUM_2];
            var race = (Race)secondaryAmount;
            bool grantsTaunt = card[GameTag.TAUNT] == 1;
            bool grantsCharge = card[GameTag.CHARGE] == 1;
            if (effectId == "stat-enchantment" && card.Type == CardType.ENCHANTMENT &&
                amount >= 0 && secondaryAmount >= 0 && (amount > 0 || secondaryAmount > 0 || grantsTaunt || grantsCharge))
            {
                var modifiers = new List<IEffect>(3);
                if (amount > 0) modifiers.Add(Effects.Attack_N(amount));
                if (secondaryAmount > 0) modifiers.Add(Effects.Health_N(secondaryAmount));
                if (grantsTaunt) modifiers.Add(Effects.TauntEff);
                if (grantsCharge) modifiers.Add(Effects.Charge);
                card.Power = new Power
                {
                    Enchant = new Enchant(modifiers.ToArray())
                    {
                        IsOneTurnEffect = card[GameTag.TAG_ONE_TURN_EFFECT] == 1
                    }
                };
                card.Implemented = true;
                return;
            }
            if (effectId == "end-turn-heal-friendly-minions" && card.Type == CardType.MINION && amount > 0)
            {
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.TURN_END) { SingleTask = new HealTask(amount, EntityType.MINIONS) }
                };
                card.Implemented = true;
                return;
            }
            if (effectId == "set-stats-from-script" && card.Type == CardType.ENCHANTMENT)
            {
                card.Power = new Power { Enchant = Enchants.Enchants.SetAttackHealthScriptTag };
                card.Implemented = true;
                return;
            }
            if (effectId == "set-max-health" && card.Type == CardType.ENCHANTMENT && amount > 0)
            {
                card.Power = new Power { Enchant = new Enchant(Effects.SetMaxHealth(amount)) };
                card.Implemented = true;
                return;
            }
            if (effectId == "set-attack" && card.Type == CardType.ENCHANTMENT && amount > 0)
            {
                card.Power = new Power { Enchant = new Enchant(Effects.SetAttack(amount)) };
                card.Implemented = true;
                return;
            }
            if (effectId == "immune-this-turn" && card.Type == CardType.ENCHANTMENT && card[GameTag.TAG_ONE_TURN_EFFECT] == 1)
            {
                var effects = new List<IEffect> { Effects.Immune };
                if (amount > 0) effects.Add(Effects.Attack_N(amount));
                card.Power = new Power { Enchant = new Enchant(effects.ToArray()) { IsOneTurnEffect = true } };
                card.Implemented = true;
                return;
            }
            if (effectId == "weapon-enchantment" && card.Type == CardType.ENCHANTMENT && amount > 0 && secondaryAmount > 0)
            {
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(amount),
                    new Effect(GameTag.DURABILITY, EffectOperator.ADD, secondaryAmount)) };
                card.Implemented = true;
                return;
            }
            if (effectId == "grant-charge" && card.Type == CardType.ENCHANTMENT)
            {
                card.Power = new Power { Enchant = new Enchant(Effects.Charge) };
                card.Implemented = true;
                return;
            }
            if (effectId == "next-spell-discount" && card.Type == CardType.ENCHANTMENT &&
                card[GameTag.TAG_ONE_TURN_EFFECT] == 1 && amount > 0)
            {
                card.Power = new Power
                {
                    Aura = new Aura(AuraType.HAND, Effects.ReduceCost(amount))
                    {
                        Condition = SelfCondition.IsSpell,
                        RemoveTrigger = (TriggerType.CAST_SPELL, null)
                    }
                };
                card.Implemented = true;
                return;
            }
            if (effectId == "grant-charge-on-friendly-summon" && card.Type == CardType.MINION && amount >= 0 &&
                card.Tags.ContainsKey(GameTag.TAG_SCRIPT_DATA_NUM_1) && card.Entourage.Length == 1 &&
                FromId(card.Entourage[0]).Power?.Enchant is Enchant enchant &&
                enchant.Effects.Any(effect => effect.Tag == GameTag.CHARGE))
            {
                card.Power = new Power
                {
                    Trigger = new Trigger(TriggerType.AFTER_SUMMON)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        Condition = new SelfCondition(source => source is Minion minion && minion.AttackDamage <= amount),
                        SingleTask = new AddEnchantmentTask(FromId(card.Entourage[0]), EntityType.TARGET)
                    }
                };
                card.Implemented = true;
                return;
            }

            bool battlecry = card[GameTag.BATTLECRY] != 0;
            bool combo = card[GameTag.COMBO] != 0;
            if (card.IsSecret)
            {
                card.Power = new Power { Trigger = CampaignSecrets.Bind(card, effectId, FromId) };
                card.Implemented = true;
                return;
            }
            if (card[GameTag.AURA] != 0)
            {
                card.Power = new Power { Aura = BindAura(card, effectId, amount, race) };
                card.Implemented = true;
                return;
            }
            if (CampaignDeathrattles.Bind(card, effectId, FromId)) return;
            if (CampaignTriggers.Bind(card, effectId, FromId)) return;
            bool battlecryType = card.Type == CardType.MINION || card.Type == CardType.WEAPON;
            if (battlecry && !battlecryType)
                throw new InvalidDataException("Invalid campaign battlecry card: " + card.Id);
            if (card.ChooseOne)
            {
                if ((effectId != "choose-one-transform" && effectId != "choose-one") ||
                    (card.Type != CardType.MINION && card.Type != CardType.SPELL) || battlecry || combo ||
                    card.Entourage.Length != 2 || card.Entourage[0] == card.Entourage[1] ||
                    card.Entourage.Any(id => FromId(id) is not { Type: CardType.SPELL, Collectible: false, Power.PowerTask: not null }) ||
                    (effectId == "choose-one-transform" && (card.Type != CardType.MINION ||
                        card.Entourage.Any(id => FromId(id).Power.PowerTask is not TransformTask { TransformsSource: true }))))
                    throw new InvalidDataException("Invalid campaign choice options: " + card.Id);
                card.Implemented = true;
                return;
            }
            if (effectId == null && (battlecry || combo || card.Type == CardType.SPELL || card.Type == CardType.HERO_POWER ||
                amount != 0 || !HasOnlyKeywordText(card)))
                throw new InvalidDataException("Campaign card requires an effect recipe: " + card.Id);
            if (combo)
            {
                ISimpleTask normalTask = null;
                ISimpleTask comboTask;
                switch (effectId)
                {
                    case "combo-summon" when card.Type == CardType.MINION && !battlecry && card.Entourage.Length == 1 &&
                        FromId(card.Entourage[0]).Type == CardType.MINION:
                        comboTask = new SummonTask(SummonSide.RIGHT, card: FromId(card.Entourage[0]));
                        break;
                    case "combo-damage-target" when card.Type == CardType.MINION && !battlecry && amount > 0 &&
                        card.PlayRequirements.ContainsKey(PlayReq.REQ_TARGET_FOR_COMBO):
                        comboTask = new DamageTask(amount, EntityType.TARGET);
                        break;
                    case "combo-weapon-damage-target" when card.Type == CardType.WEAPON && battlecry &&
                        card.RequiresTargetIfAvailable && amount > 0 && secondaryAmount > 0:
                        normalTask = new DamageTask(amount, EntityType.TARGET);
                        comboTask = new DamageTask(secondaryAmount, EntityType.TARGET);
                        break;
                    case "combo-return-target" when card.Type == CardType.MINION && !battlecry &&
                        card.PlayRequirements.ContainsKey(PlayReq.REQ_TARGET_FOR_COMBO):
                        comboTask = new ReturnHandTask(EntityType.TARGET);
                        break;
                    case "combo-spell-damage-target" when card.Type == CardType.SPELL && card.RequiresTarget &&
                        amount > 0 && secondaryAmount > 0:
                        normalTask = new DamageTask(amount, EntityType.TARGET, spellDmg: true);
                        comboTask = new DamageTask(secondaryAmount, EntityType.TARGET, spellDmg: true);
                        break;
                    case "combo-target-enchantment" when card.Type == CardType.SPELL && card.RequiresTarget && card.Entourage.Length == 2 &&
                        card.Entourage.All(id => FromId(id).Power?.Enchant != null):
                        normalTask = new AddEnchantmentTask(FromId(card.Entourage[0]), EntityType.TARGET);
                        comboTask = new AddEnchantmentTask(FromId(card.Entourage[1]), EntityType.TARGET);
                        break;
                    default:
                        throw new InvalidDataException("Unknown or incomplete campaign Combo effect: " + effectId + " (" + card.Id + ")");
                }
                card.Power = new Power { PowerTask = normalTask, ComboTask = comboTask };
                card.Implemented = true;
                return;
            }
            if (effectId != null && card.Type != CardType.SPELL && card.Type != CardType.HERO_POWER &&
                !battlecry)
                throw new InvalidDataException("Effect recipe cannot activate for campaign card: " + card.Id);
            ISimpleTask task;
            switch (effectId)
            {
                case null:
                    task = null;
                    break;
                case "summon" when card.Entourage.Length == 1 && FromId(card.Entourage[0]).Type == CardType.MINION:
                    task = new SummonTask(card: FromId(card.Entourage[0]), amount: Math.Max(1, amount));
                    break;
                case "summon-right" when card.Type == CardType.MINION && card.Entourage.Length == 1 &&
                    FromId(card.Entourage[0]).Type == CardType.MINION:
                    task = new SummonTask(SummonSide.RIGHT, card: FromId(card.Entourage[0]));
                    break;
                case "summon-opponent" when card.Entourage.Length == 1 && FromId(card.Entourage[0]).Type == CardType.MINION && amount > 0:
                    task = new SummonOpTask(FromId(card.Entourage[0]), amount);
                    break;
                case "summon-alternating-until-full" when card.Type == CardType.MINION && card.Entourage.Length == 1 &&
                    FromId(card.Entourage[0]).Type == CardType.MINION:
                    var token = FromId(card.Entourage[0]);
                    task = ComplexTask.Repeat(ComplexTask.Create(new SummonTask(SummonSide.RIGHT, card: token),
                        new SummonTask(SummonSide.LEFT, card: token)), (Game.MAX_MINIONS_ON_BOARD - 1) / 2);
                    break;
                case "summon-random-entourage" when card.Entourage.Length > 0 &&
                    card.Entourage.All(id => FromId(id).Type == CardType.MINION):
                    task = new CustomTask((game, controller, source, target, stack) =>
                    {
                        if (controller.BoardZone.IsFull) return;
                        var chosen = FromId(card.Entourage[game.Random.Next(card.Entourage.Length)]);
                        new SummonTask(card: chosen).Process(game, controller, source, target, stack);
                        game.OnRandomHappened(true);
                    });
                    break;
                case "summon-missing-entourage" when !card.RequiresTarget &&
                    card.PlayRequirements.ContainsKey(PlayReq.REQ_ENTIRE_ENTOURAGE_NOT_IN_PLAY) &&
                    card.PlayRequirements.ContainsKey(PlayReq.REQ_NUM_MINION_SLOTS) && card.Entourage.Length > 0 &&
                    card.Entourage.Distinct(StringComparer.Ordinal).Count() == card.Entourage.Length &&
                    card.Entourage.All(id => FromId(id).Type == CardType.MINION):
                    task = new CustomTask((game, controller, source, target, stack) =>
                    {
                        if (controller.BoardZone.IsFull) return;
                        var candidates = TargetingPredicates.MissingEntourage(controller, source.Card).ToArray();
                        if (candidates.Length == 0) return;
                        var summoned = FromId(candidates[game.Random.Next(candidates.Length)]);
                        new SummonTask(card: summoned).Process(game, controller, source, target, stack);
                        game.OnRandomHappened(true);
                    });
                    break;
                case "summon-per-enemy-minion" when card.Type == CardType.SPELL && card.Entourage.Length == 1 &&
                    FromId(card.Entourage[0]).Type == CardType.MINION:
                    task = ComplexTask.Create(
                        new CountTask(EntityType.OP_MINIONS),
                        new EnqueueNumberTask(new SummonTask(SummonSide.SPELL, card: FromId(card.Entourage[0]))));
                    break;
                case "damage-target" when amount > 0 && (card.RequiresTarget || card.RequiresTargetIfAvailable):
                    task = new DamageTask(amount, EntityType.TARGET);
                    break;
                case "battlecry-damage-own-hero" when battlecry && amount > 0 && !card.RequiresTarget:
                    task = new DamageTask(amount, EntityType.HERO);
                    break;
                case "battlecry-damage-source" when battlecry && card.Type == CardType.MINION && amount > 0 && !card.RequiresTarget:
                    task = new DamageTask(amount, EntityType.SOURCE);
                    break;
                case "battlecry-damage-other-characters" when battlecry && amount > 0 && !card.RequiresTarget:
                    task = new DamageTask(amount, EntityType.ALL_NOSOURCE);
                    break;
                case "spell-damage-target" when card.Type == CardType.SPELL && amount > 0 && card.RequiresTarget:
                    task = new DamageTask(amount, EntityType.TARGET, spellDmg: true);
                    break;
                case "spell-damage-enemy-minions" when card.Type == CardType.SPELL && amount > 0 && !card.RequiresTarget:
                    task = new DamageTask(amount, EntityType.OP_MINIONS, spellDmg: true);
                    break;
                case "spell-damage-random-enemy-minions" when card.Type == CardType.SPELL && amount > 0 && secondaryAmount > 0 && !card.RequiresTarget:
                    task = ComplexTask.DamageRandomTargets(secondaryAmount, EntityType.OP_MINIONS, amount, spellDmg: true);
                    break;
                case "spell-damage-range-enemy-minions" when card.Type == CardType.SPELL && amount > 0 && secondaryAmount > amount && !card.RequiresTarget:
                    task = new DamageTask(amount, secondaryAmount - amount, EntityType.OP_MINIONS, spellDmg: true);
                    break;
                case "spell-damage-enemy-target-and-others" when card.Type == CardType.SPELL && amount > 0 && secondaryAmount > 0 &&
                    card.RequiresTarget && card.PlayRequirements.ContainsKey(PlayReq.REQ_ENEMY_TARGET):
                    task = ComplexTask.Create(new DamageTask(amount, EntityType.TARGET, spellDmg: true),
                        new DamageTask(secondaryAmount, EntityType.ENEMIES_NOTARGET, spellDmg: true));
                    break;
                case "spell-damage-target-and-adjacent" when card.Type == CardType.SPELL && amount > 0 && secondaryAmount > 0 &&
                    card.RequiresTarget && card.PlayRequirements.ContainsKey(PlayReq.REQ_MINION_TARGET):
                    task = ComplexTask.Create(new IncludeAdjacentTask(EntityType.TARGET), new DamageTask(amount, EntityType.TARGET, spellDmg: true),
                        new DamageTask(secondaryAmount, EntityType.STACK, spellDmg: true));
                    break;
                case "spell-damage-target-and-discard" when card.Type == CardType.SPELL && amount > 0 && secondaryAmount > 0 && card.RequiresTarget:
                    task = ComplexTask.Create(new DamageTask(amount, EntityType.TARGET, spellDmg: true), ComplexTask.DiscardRandomCard(secondaryAmount));
                    break;
                case "spell-damage-with-friendly-beast" or "spell-damage-with-low-health" when card.Type == CardType.SPELL &&
                    amount > 0 && secondaryAmount > amount && card.RequiresTarget:
                    bool checksBeast = effectId == "spell-damage-with-friendly-beast";
                    var condition = checksBeast ? LegacyPoweredUpRules.Beast : LegacyPoweredUpRules.LowHealth;
                    card.PoweredUpWhen(checksBeast ? LegacyPoweredUpRules.ControlsBeast : LegacyPoweredUpRules.MortalStrike);
                    task = ComplexTask.Create(new ConditionTask(checksBeast ? EntityType.SOURCE : EntityType.HERO, condition),
                        ComplexTask.True(new DamageTask(secondaryAmount, EntityType.TARGET, spellDmg: true)),
                        ComplexTask.False(new DamageTask(amount, EntityType.TARGET, spellDmg: true)));
                    break;
                case "damage-target-by-hero-attack" or "damage-target-by-hero-armor" when card.Type == CardType.SPELL &&
                    card.RequiresTarget && card.PlayRequirements.ContainsKey(PlayReq.REQ_MINION_TARGET):
                    task = ComplexTask.Create(new GetGameTagTask(effectId == "damage-target-by-hero-attack" ? GameTag.ATK : GameTag.ARMOR, EntityType.HERO),
                        new DamageNumberTask(EntityType.TARGET, spellDmg: effectId == "damage-target-by-hero-armor"));
                    break;
                case "damage-target-and-enchant" when (card.RequiresTarget || card.RequiresTargetIfAvailable) && amount > 0 &&
                    card.PlayRequirements.ContainsKey(PlayReq.REQ_MINION_TARGET) && card.Entourage.Length == 1 &&
                    FromId(card.Entourage[0]).Power?.Enchant != null:
                    task = ComplexTask.Create(new DamageTask(amount, EntityType.TARGET, spellDmg: card.Type == CardType.SPELL),
                        new AddEnchantmentTask(FromId(card.Entourage[0]), EntityType.TARGET));
                    break;
                case "spell-damage-enemy-minions-and-draw" when card.Type == CardType.SPELL && !card.RequiresTarget && amount > 0 && secondaryAmount > 0:
                    task = ComplexTask.Create(new DamageTask(amount, EntityType.OP_MINIONS, spellDmg: true), new DrawTask(secondaryAmount));
                    break;
                case "spell-damage-and-freeze" when card.Type == CardType.SPELL && card[GameTag.FREEZE] == 1 && amount > 0:
                    var victims = card.RequiresTarget ? EntityType.TARGET : EntityType.OP_MINIONS;
                    task = ComplexTask.Create(new DamageTask(amount, victims, spellDmg: true), ComplexTask.Freeze(victims));
                    break;
                case "freeze-or-damage-target" when card.Type == CardType.SPELL && card[GameTag.FREEZE] == 1 &&
                    card.RequiresTarget && amount > 0:
                    task = ComplexTask.Create(new ConditionTask(EntityType.TARGET, SelfCondition.IsFrozen),
                        ComplexTask.True(new DamageTask(amount, EntityType.TARGET, spellDmg: true)),
                        ComplexTask.False(ComplexTask.Freeze(EntityType.TARGET)));
                    break;
                case "freeze-enemy-minions" when card.Type == CardType.SPELL && card[GameTag.FREEZE] == 1 && !card.RequiresTarget:
                    task = ComplexTask.Freeze(EntityType.OP_MINIONS);
                    break;
                case "freeze-target" when card[GameTag.FREEZE] == 1 && (card.RequiresTarget || card.RequiresTargetIfAvailable):
                    task = ComplexTask.Freeze(EntityType.TARGET);
                    break;
                case "freeze-damage-adjacent-minions" when card.Type == CardType.SPELL && card[GameTag.FREEZE] == 1 &&
                    card.RequiresTarget && card.PlayRequirements.ContainsKey(PlayReq.REQ_MINION_TARGET) && amount > 0:
                    task = ComplexTask.Create(new IncludeAdjacentTask(EntityType.TARGET, true), ComplexTask.Freeze(EntityType.STACK),
                        new DamageTask(amount, EntityType.STACK, spellDmg: true));
                    break;
                case "spell-damage-enemies-heal-friends" when card.Type == CardType.SPELL && !card.RequiresTarget &&
                    amount > 0 && secondaryAmount > 0:
                    task = ComplexTask.Create(new DamageTask(amount, EntityType.ENEMIES, spellDmg: true),
                        new HealTask(secondaryAmount, EntityType.FRIENDS));
                    break;
                case "spell-damage-all" when card.Type == CardType.SPELL && !card.RequiresTarget && amount > 0:
                    task = new DamageTask(amount, EntityType.ALL, spellDmg: true);
                    break;
                case "spell-damage-all-minions" when card.Type == CardType.SPELL && !card.RequiresTarget && amount > 0:
                    task = new DamageTask(amount, EntityType.ALLMINIONS, spellDmg: true);
                    break;
                case "spell-damage-enemies" when card.Type == CardType.SPELL && !card.RequiresTarget && amount > 0:
                    task = new DamageTask(amount, EntityType.ENEMIES, spellDmg: true);
                    break;
                case "spell-damage-target-and-draw" when card.Type == CardType.SPELL && card.RequiresTarget &&
                    amount > 0 && secondaryAmount > 0:
                    task = ComplexTask.Create(new DamageTask(amount, EntityType.TARGET, spellDmg: true), new DrawTask(secondaryAmount));
                    break;
                case "spell-damage-target-draw-if-dead" or "spell-damage-target-draw-if-alive" when card.Type == CardType.SPELL &&
                    card.RequiresTarget && card.PlayRequirements.ContainsKey(PlayReq.REQ_MINION_TARGET) && amount > 0 && secondaryAmount > 0:
                    task = ComplexTask.Create(new DamageTask(amount, EntityType.TARGET, spellDmg: true),
                        new ConditionTask(EntityType.TARGET, effectId == "spell-damage-target-draw-if-dead" ? SelfCondition.IsDead : SelfCondition.IsNotDead),
                        ComplexTask.True(new DrawTask(secondaryAmount)));
                    break;
                case "split-spell-damage" when card.Type == CardType.SPELL && !card.RequiresTarget && amount > 0:
                    var enemyHit = ComplexTask.DamageRandomTargets(1, EntityType.ENEMIES, 1);
                    task = new CustomTask((game, controller, source, _, _) => SplitHits.Inline(game, controller, source,
                        Actions.SpellDamageRules.Amount((IPlayable)source, amount), enemyHit, deathProcessing: false));
                    break;
                case "split-battlecry-damage" when battlecry && card.Type == CardType.MINION && !card.RequiresTarget && amount > 0:
                    task = SplitHits.Inline(amount, ComplexTask.DamageRandomTargets(1, EntityType.ALL_NOSOURCE, 1), deathProcessing: false);
                    break;
                case "spell-damage-target-heal-hero" when card.Type == CardType.SPELL && card.RequiresTarget &&
                    amount > 0 && secondaryAmount > 0:
                    task = ComplexTask.Create(new DamageTask(amount, EntityType.TARGET, spellDmg: true),
                        new HealTask(secondaryAmount, EntityType.HERO));
                    break;
                case "damage-enemy-hero" when amount > 0 && !card.RequiresTarget:
                    task = new DamageTask(amount, EntityType.OP_HERO, spellDmg: card.Type == CardType.SPELL);
                    break;
                case "gain-armor" when amount > 0 && !card.RequiresTarget:
                    task = new ArmorTask(amount);
                    break;
                case "gain-full-mana" when card.Type == CardType.SPELL && amount > 0 && !card.RequiresTarget:
                    task = new ManaCrystalFullTask(amount);
                    break;
                case "gain-empty-mana-or-create-card" when card.Type == CardType.SPELL && amount > 0 && !card.RequiresTarget &&
                    card.Entourage.Length == 1 && FromId(card.Entourage[0]).Type == CardType.SPELL:
                    task = ComplexTask.Create(
                        new ConditionTask(EntityType.SOURCE, new SelfCondition(source =>
                            source.Controller.BaseMana == source.Controller[GameTag.MAXRESOURCES])),
                        ComplexTask.True(new AddCardTo(FromId(card.Entourage[0]), EntityType.HAND)),
                        ComplexTask.False(new ManaCrystalEmptyTask(amount)));
                    break;
                case "destroy-own-mana" when battlecry && amount > 0 && !card.RequiresTarget:
                    task = new ManaCrystalEmptyTask(-amount);
                    break;
                case "give-opponent-empty-mana" when battlecry && amount > 0 && !card.RequiresTarget:
                    task = new ManaCrystalEmptyTask(amount, true);
                    break;
                case "give-opponent-card" when battlecry && amount > 0 && !card.RequiresTarget && card.Entourage.Length == 1:
                    task = new AddCardTo(FromId(card.Entourage[0]), EntityType.OP_HAND, amount);
                    break;
                case "armor-and-hero-enchantment" or "hero-enchantment-and-armor" when !card.RequiresTarget && amount > 0 &&
                    (card.Type == CardType.SPELL || card.Type == CardType.HERO_POWER) && card.Entourage.Length == 1 &&
                    FromId(card.Entourage[0]).Power?.Enchant != null:
                    var armor = new ArmorTask(amount);
                    var attack = new AddEnchantmentTask(FromId(card.Entourage[0]), EntityType.HERO);
                    task = effectId == "armor-and-hero-enchantment" ? ComplexTask.Create(armor, attack) : ComplexTask.Create(attack, armor);
                    break;
                case "equip-weapon" when !card.RequiresTarget && card.Entourage.Length == 1 &&
                    FromId(card.Entourage[0]).Type == CardType.WEAPON:
                    task = new WeaponTask(FromId(card.Entourage[0]));
                    break;
                case "draw" when amount > 0 && !card.RequiresTarget:
                    task = new DrawTask(amount);
                    break;
                case "draw-both" when amount > 0 && !card.RequiresTarget:
                    task = ComplexTask.Create(new DrawTask(amount), ComplexTask.Repeat(new DrawOpTask(), amount));
                    break;
                case "armor-and-draw" when amount > 0 && secondaryAmount > 0 && !card.RequiresTarget:
                    task = ComplexTask.Create(new ArmorTask(amount), new DrawTask(secondaryAmount));
                    break;
                case "draw-for-damaged-friends" when card.Type == CardType.SPELL && !card.RequiresTarget:
                    task = ComplexTask.Create(new IncludeTask(EntityType.FRIENDS), new FilterStackTask(SelfCondition.IsDamaged),
                        new CountTask(EntityType.STACK), new DrawNumberTask());
                    break;
                case "apply-target-enchantment" or "apply-target-enchantment-and-draw" when (card.RequiresTarget || card.RequiresTargetIfAvailable) &&
                    card.Entourage.Length == 1 && FromId(card.Entourage[0]).Power?.Enchant != null &&
                    (effectId == "apply-target-enchantment" || amount > 0):
                    var apply = new AddEnchantmentTask(FromId(card.Entourage[0]), EntityType.TARGET);
                    task = effectId == "apply-target-enchantment" ? apply : ComplexTask.Create(apply, new DrawTask(amount));
                    break;
                case "apply-hero-enchantment" or "apply-friends-enchantment" or "apply-friendly-minions-enchantment" or
                     "apply-other-friendly-minions-enchantment" or "apply-source-enchantment"
                    when !card.RequiresTarget && card.Entourage.Length == 1 && FromId(card.Entourage[0]).Power?.Enchant != null:
                    var recipients = effectId switch
                    {
                        "apply-hero-enchantment" => EntityType.HERO,
                        "apply-friends-enchantment" => EntityType.FRIENDS,
                        "apply-other-friendly-minions-enchantment" => EntityType.MINIONS_NOSOURCE,
                        "apply-source-enchantment" => EntityType.SOURCE,
                        _ => EntityType.MINIONS
                    };
                    task = new AddEnchantmentTask(FromId(card.Entourage[0]), recipients);
                    break;
                case "apply-controller-enchantment" when card.Type == CardType.SPELL && !card.RequiresTarget &&
                    card.Entourage.Length == 1 && FromId(card.Entourage[0]).Type == CardType.ENCHANTMENT &&
                    FromId(card.Entourage[0]).Power?.Aura != null:
                    task = new AddEnchantmentTask(FromId(card.Entourage[0]), EntityType.CONTROLLER);
                    break;
                case "apply-weapon-enchantment" when !card.RequiresTarget && card.Entourage.Length == 1 &&
                    FromId(card.Entourage[0]).Power?.Enchant != null:
                    task = new AddEnchantmentTask(FromId(card.Entourage[0]), EntityType.WEAPON);
                    break;
                case "improve-or-equip-weapon" when card.Type == CardType.SPELL && !card.RequiresTarget &&
                    card.Entourage.Length == 2 && FromId(card.Entourage[0]).Power?.Enchant != null &&
                    FromId(card.Entourage[1]).Type == CardType.WEAPON:
                    card.PoweredUpWhen(LegacyPoweredUpRules.WeaponEquipped);
                    task = ComplexTask.Create(new ConditionTask(EntityType.SOURCE, SelfCondition.IsWeaponEquiped),
                        ComplexTask.True(new AddEnchantmentTask(FromId(card.Entourage[0]), EntityType.WEAPON)),
                        ComplexTask.False(new WeaponTask(FromId(card.Entourage[1]))));
                    break;
                case "apply-all-minions-enchantment" when card.Type == CardType.SPELL && !card.RequiresTarget &&
                    card.Entourage.Length == 1 && FromId(card.Entourage[0]).Power?.Enchant != null:
                    task = new AddEnchantmentTask(FromId(card.Entourage[0]), EntityType.ALLMINIONS);
                    break;
                case "apply-adjacent-enchantment" when battlecry && card.Type == CardType.MINION && !card.RequiresTarget &&
                    card.Entourage.Length == 1 && FromId(card.Entourage[0]).Power?.Enchant != null:
                    task = ComplexTask.Create(new IncludeAdjacentTask(EntityType.SOURCE),
                        new AddEnchantmentTask(FromId(card.Entourage[0]), EntityType.STACK));
                    break;
                case "grant-adjacent-taunt" when battlecry && card.Type == CardType.MINION && !card.RequiresTarget:
                    task = ComplexTask.Create(new IncludeAdjacentTask(EntityType.SOURCE), ComplexTask.Taunt(EntityType.STACK));
                    break;
                case "apply-friendly-race-enchantment" or "apply-other-race-enchantment" when !card.RequiresTarget &&
                    race != Race.INVALID && race != Race.ALL && Enum.IsDefined(typeof(Race), race) &&
                    card.Entourage.Length == 1 && FromId(card.Entourage[0]).Power?.Enchant != null:
                    var candidates = effectId == "apply-friendly-race-enchantment" ? EntityType.MINIONS : EntityType.ALL_NOSOURCE;
                    task = ComplexTask.Create(new IncludeTask(candidates), new FilterStackTask(SelfCondition.IsRace(race)),
                        new AddEnchantmentTask(FromId(card.Entourage[0]), EntityType.STACK));
                    break;
                case "destroy-target-heal-hero" when card.Type == CardType.SPELL && amount > 0 && card.RequiresTarget:
                    task = ComplexTask.Create(new DestroyTask(EntityType.TARGET), new HealTask(amount, EntityType.HERO));
                    break;
                case "destroy-target-minion" when (card.RequiresTarget || card.RequiresTargetIfAvailable) &&
                    card.PlayRequirements.ContainsKey(PlayReq.REQ_MINION_TARGET):
                    task = new DestroyTask(EntityType.TARGET);
                    break;
                case "destroy-all-minions" when !card.RequiresTarget:
                    task = new DestroyTask(EntityType.ALLMINIONS);
                    break;
                case "destroy-random-enemy-minion" when !card.RequiresTarget:
                    task = ComplexTask.DestroyRandomTargets(1, EntityType.OP_MINIONS);
                    break;
                case "destroy-random-enemy-minion-max-attack" when !card.RequiresTarget && amount >= 0:
                    task = ComplexTask.Create(new IncludeTask(EntityType.OP_MINIONS),
                        new FilterStackTask(SelfCondition.IsTagValue(GameTag.ATK, amount, RelaSign.LEQ)),
                        new RandomTask(1, EntityType.STACK), new DestroyTask(EntityType.STACK));
                    break;
                case "silence-enemy-minions-and-draw" when card.Type == CardType.SPELL && !card.RequiresTarget && amount > 0:
                    task = ComplexTask.Create(new SilenceTask(EntityType.OP_MINIONS), new DrawTask(amount));
                    break;
                case "destroy-enemy-weapon" when !card.RequiresTarget:
                    task = new DestroyTask(EntityType.OP_WEAPON);
                    break;
                case "damage-enemy-weapon" when battlecry && amount > 0 && !card.RequiresTarget:
                    task = new DamageWeaponTask(amount: amount);
                    break;
                case "discard-random" when battlecry && amount > 0 && !card.RequiresTarget:
                    task = ComplexTask.DiscardRandomCard(amount);
                    break;
                case "destroy-other-minions-and-discard-hand" when battlecry && card.Type == CardType.MINION && !card.RequiresTarget:
                    task = ComplexTask.Create(new DestroyTask(EntityType.ALLMINIONS_NOSOURCE), new DiscardTask(EntityType.HAND));
                    break;
                case "destroy-all-minions-except-one" when card.Type == CardType.SPELL && !card.RequiresTarget:
                    task = ComplexTask.Create(Id == "blackrock-mountain" ? CampaignBlackrockEncounter.BrawlWinner() : new RandomTask(1, EntityType.ALLMINIONS),
                        new IncludeTask(EntityType.ALLMINIONS, new[] { EntityType.STACK }), new DestroyTask(EntityType.STACK));
                    break;
                case "reveal-minions-destroy-enemy-secrets-and-draw" when card.Type == CardType.SPELL && !card.RequiresTarget && amount > 0:
                    task = ComplexTask.Create(new RevealStealthTask(EntityType.ALLMINIONS), new MoveToGraveYard(EntityType.OP_SECRETS),
                        new DrawTask(amount));
                    break;
                case "destroy-minion-draw-opponent" when card.Type == CardType.SPELL && card.RequiresTarget &&
                    card.PlayRequirements.ContainsKey(PlayReq.REQ_MINION_TARGET) && amount > 0:
                    task = ComplexTask.Create(new DestroyTask(EntityType.TARGET), ComplexTask.Repeat(new DrawOpTask(), amount));
                    break;
                case "damage-hero-draw" when card.Type == CardType.HERO_POWER && amount > 0 && !card.RequiresTarget:
                    task = ComplexTask.Create(new DamageTask(amount, EntityType.HERO), new DrawTask());
                    break;
                case "draw-from-deck-by-race" when amount > 0 && race != Race.INVALID && race != Race.ALL &&
                    Enum.IsDefined(typeof(Race), race):
                    task = ComplexTask.DrawFromDeck(amount, SelfCondition.IsRace(race));
                    break;
                case "draw-from-deck-by-race-or-create" when card.Type == CardType.SPELL && !card.RequiresTarget &&
                    amount > 0 && race != Race.INVALID && race != Race.ALL && Enum.IsDefined(typeof(Race), race) &&
                    card.Entourage.Length == 1 && FromId(card.Entourage[0]).Type == CardType.MINION:
                    var replacement = FromId(card.Entourage[0]);
                    var matchesRace = SelfCondition.IsRace(race);
                    var pickCards = new RandomTask(amount, EntityType.STACK);
                    var drawPicked = new DrawStackTask();
                    task = new CustomTask((game, controller, source, target, stack) =>
                    {
                        stack ??= new TaskStack();
                        if (controller.DeckZone.Any(entry => entry is Unknown))
                            game.OnRandomHappened(true);
                        stack.Playables = controller.DeckZone.Where(matchesRace.Eval).ToList();
                        int missing = Math.Max(0, amount - stack.Playables.Count);
                        if (pickCards.Process(game, controller, source, target, stack) == TaskState.COMPLETE)
                            drawPicked.Process(game, controller, source, target, stack);
                        int fitting = Math.Min(missing, controller.HandZone.FreeSpace);
                        if (fitting > 0)
                            new AddCardTo(replacement, EntityType.HAND, fitting).Process(game, controller, source, target, stack);
                    });
                    break;
                case "replace-hero-with-weapon" when card.Type == CardType.MINION && !card.RequiresTarget &&
                    card.Entourage.Length == 2 && FromId(card.Entourage[0]).Type == CardType.HERO &&
                    FromId(card.Entourage[1]).Type == CardType.WEAPON:
                    var hero = FromId(card.Entourage[0]);
                    var heroPower = FromAssetId(hero[GameTag.HERO_POWER]);
                    if (heroPower?.Type != CardType.HERO_POWER)
                        throw new InvalidDataException("Campaign replacement hero has an unknown hero power: " + hero.Id);
                    _replacementHeroes.Add(hero);
                    task = new ReplaceHeroTask(hero, FromId(card.Entourage[1]), heroPower);
                    break;
                case "heal-target" when amount > 0 && (card.RequiresTarget || card.RequiresTargetIfAvailable):
                    task = new HealTask(amount, EntityType.TARGET);
                    break;
                case "heal-target-and-draw" when card.Type == CardType.SPELL && card.RequiresTarget && amount > 0 && secondaryAmount > 0:
                    task = ComplexTask.Create(new HealTask(amount, EntityType.TARGET), new DrawTask(secondaryAmount));
                    break;
                case "heal-full-and-enchant-minion" when card.Type == CardType.SPELL && card.RequiresTarget &&
                    card.PlayRequirements.ContainsKey(PlayReq.REQ_MINION_TARGET) && card.Entourage.Length == 1 &&
                    FromId(card.Entourage[0]).Power?.Enchant != null:
                    task = ComplexTask.Create(new HealFullTask(EntityType.TARGET),
                        new AddEnchantmentTask(FromId(card.Entourage[0]), EntityType.TARGET));
                    break;
                case "heal-hero" when !card.RequiresTarget && amount > 0:
                    task = new HealTask(amount, EntityType.HERO);
                    break;
                case "heal-friendly-characters" when !card.RequiresTarget && amount > 0:
                    task = new HealTask(amount, EntityType.FRIENDS);
                    break;
                case "heal-all-minions" when !card.RequiresTarget && amount > 0:
                    task = new HealTask(amount, EntityType.ALLMINIONS);
                    break;
                case "silence-target" when (card.RequiresTarget || card.RequiresTargetIfAvailable) &&
                    card.PlayRequirements.ContainsKey(PlayReq.REQ_MINION_TARGET):
                    task = new SilenceTask(EntityType.TARGET);
                    break;
                case "silence-and-spell-damage-target" when card.Type == CardType.SPELL && amount > 0 &&
                    card.RequiresTarget && card.PlayRequirements.ContainsKey(PlayReq.REQ_MINION_TARGET):
                    task = ComplexTask.Create(new SilenceTask(EntityType.TARGET), new DamageTask(amount, EntityType.TARGET, spellDmg: true));
                    break;
                case "grant-divine-shield-target" when (card.RequiresTarget || card.RequiresTargetIfAvailable) &&
                    card.PlayRequirements.ContainsKey(PlayReq.REQ_MINION_TARGET):
                    task = ComplexTask.DivineShield(EntityType.TARGET);
                    break;
                case "grant-windfury-target" when (card.RequiresTarget || card.RequiresTargetIfAvailable) &&
                    card.PlayRequirements.ContainsKey(PlayReq.REQ_MINION_TARGET):
                    task = ComplexTask.WindFury(EntityType.TARGET);
                    break;
                case "return-target-to-hand" when (card.RequiresTarget || card.RequiresTargetIfAvailable) &&
                    card.PlayRequirements.ContainsKey(PlayReq.REQ_MINION_TARGET):
                    task = new ReturnHandTask(EntityType.TARGET);
                    break;
                case "return-target-with-discount" when card.Type == CardType.SPELL && amount > 0 &&
                    card.RequiresTarget && card.PlayRequirements.ContainsKey(PlayReq.REQ_MINION_TARGET):
                    task = ComplexTask.Create(new ReturnHandTask(EntityType.TARGET), new AddAuraEffect(Effects.ReduceCost(amount), EntityType.TARGET));
                    break;
                case "return-all-minions" when card.Type == CardType.SPELL && !card.RequiresTarget:
                    task = new ReturnHandTask(EntityType.ALLMINIONS);
                    break;
                case "control-enemy-minion" when (card.RequiresTarget || card.RequiresTargetIfAvailable) &&
                    card.TargetingType == TargetingType.EnemyMinions:
                    if (card.PlayRequirements.TryGetValue(PlayReq.REQ_MINION_CAP_IF_TARGET_AVAILABLE, out int slots))
                        card.PlayAvailabilityPredicate += (controller, definition) =>
                            controller.BoardZone.FreeSpace >= slots || definition.GetValidPlayTargets(controller).Count == 0;
                    task = new ControlTask(EntityType.TARGET);
                    break;
                case "swap-target-attack-health" when (card.RequiresTarget || card.RequiresTargetIfAvailable) &&
                    card.PlayRequirements.ContainsKey(PlayReq.REQ_MINION_TARGET) && card.Entourage.Length == 1 &&
                    ReferenceEquals(FromId(card.Entourage[0]).Power?.Enchant, Enchants.Enchants.SetAttackHealthScriptTag):
                    task = new SwapAttackHealthTask(EntityType.TARGET, FromId(card.Entourage[0]));
                    break;
                case "transform-choice-source" when card.Type == CardType.SPELL && !card.Collectible && !card.RequiresTarget &&
                    card.Entourage.Length == 1 && FromId(card.Entourage[0]).Type == CardType.MINION:
                    task = new TransformTask(FromId(card.Entourage[0]), EntityType.SOURCE);
                    break;
                case "transform-target" when card.RequiresTarget && card.PlayRequirements.ContainsKey(PlayReq.REQ_MINION_TARGET) && card.Entourage.Length == 1 &&
                    FromId(card.Entourage[0]).Type == CardType.MINION:
                    task = new TransformTask(FromId(card.Entourage[0]), EntityType.TARGET);
                    break;
                case "copy-target-to-hand" when card.RequiresTarget && card.PlayRequirements.ContainsKey(PlayReq.REQ_MINION_TARGET):
                    task = new CopyTask(EntityType.TARGET, Zone.HAND);
                    break;
                case "copy-random-opponent-hand-card" when card.Type == CardType.SPELL && !card.RequiresTarget:
                    task = ComplexTask.RandomCardCopyToHandFrom(EntityType.OP_HAND);
                    break;
                case "copy-random-opponent-deck-cards" when card.Type == CardType.SPELL && !card.RequiresTarget && amount > 0:
                    task = ComplexTask.Create(new RandomTask(amount, EntityType.OP_DECK), new CopyTask(EntityType.STACK, Zone.HAND));
                    break;
                case "summon-copy-from-opponent-deck" when card.Type == CardType.SPELL && !card.RequiresTarget &&
                    card.PlayRequirements.ContainsKey(PlayReq.REQ_NUM_MINION_SLOTS) && card.Entourage.Length == 1 &&
                    FromId(card.Entourage[0]).Type == CardType.MINION:
                    task = ComplexTask.Create(new ConditionTask(EntityType.SOURCE,
                            new SelfCondition(source => source.Controller.Opponent.DeckZone.Any(SelfCondition.IsMinion.Eval))),
                        ComplexTask.True(ComplexTask.Create(new IncludeTask(EntityType.OP_DECK), new FilterStackTask(SelfCondition.IsMinion),
                            new RandomTask(1, EntityType.STACK), new CopyTask(EntityType.STACK, Zone.PLAY))),
                        ComplexTask.False(new SummonTask(card: FromId(card.Entourage[0]))));
                    break;
                case "temporary-mana" when amount > 0:
                    task = new TempManaTask(amount);
                    break;
                default:
                    throw new InvalidDataException("Unknown or incomplete campaign effect: " + effectId + " (" + card.Id + ")");
            }
            if (task != null) card.Power = new Power { PowerTask = task };
            card.Implemented = true;
        }

        private static bool HasOnlyKeywordText(Card card)
        {
            int spellDamage = card[GameTag.SPELLPOWER];
            var text = card.Text?.Replace("<b>", "").Replace("</b>", "");
            return string.IsNullOrWhiteSpace(text) || text.Split(new[] { '.', ',', '\r', '\n' })
                .Select(keyword => keyword.Trim()).Where(keyword => keyword.Length != 0)
                .All(keyword => (PrintedKeywords.TryGetValue(keyword, out var tag) && card[tag] > 0) ||
                    (spellDamage > 0 && string.Equals(keyword, "Spell Damage +" + spellDamage.ToString(CultureInfo.InvariantCulture),
                        StringComparison.OrdinalIgnoreCase)));
        }

        public Card FromId(string id) => id != null && _byId.TryGetValue(id, out var card) ? card : null;
        public Card FromClientId(string id) => id != null && _byClientId.TryGetValue(id, out var card) ? card : null;
        public Card FromAssetId(int id) => _byAssetId.TryGetValue(id, out var card) ? card : null;
        public string ClientIdFor(string id) => id != null && _clientIds.TryGetValue(id, out var native) ? native : null;
        internal Card Coin => FromId(_coinId);
        internal bool IsStartingHero(Card card) => card?.Type == CardType.HERO && !_replacementHeroes.Contains(card);
        internal Card DefaultHero(CardClass heroClass) => All.FirstOrDefault(card => card.Class == heroClass && IsStartingHero(card));

        public static bool IsInstalled(string catalogId) => catalogId != null && IdPattern.IsMatch(catalogId) &&
            typeof(CampaignCardCatalog).Assembly.GetManifestResourceInfo(ResourceName(catalogId)) != null;

        public static CampaignCardCatalog Load(string catalogId) => Load(catalogId, null);

        public static CampaignCardCatalog Load(string catalogId, Func<string, CardType, int> resolveClientId)
        {
            ValidateId(catalogId);
            var catalogs = resolveClientId == null ? WithoutClient : ByClient.GetOrCreateValue(resolveClientId);
            // A resolver may allocate IDs on demand. Serialize all loads against its table,
            // and publish a catalog only after every identity and effect has been validated.
            lock (catalogs)
            {
                if (catalogs.TryGetValue(catalogId, out var cached)) return cached;
                using var stream = typeof(CampaignCardCatalog).Assembly.GetManifestResourceStream(ResourceName(catalogId));
                if (stream == null) throw new InvalidDataException("Missing campaign card catalog: " + catalogId);
                var catalog = Read(catalogId, stream, resolveClientId);
                catalogs.Add(catalogId, catalog);
                return catalog;
            }
        }

        public static CampaignCardCatalog Read(string catalogId, Stream stream) => Read(catalogId, stream, null);

        public static CampaignCardCatalog Read(string catalogId, Stream stream, Func<string, CardType, int> resolveClientId)
        {
            ValidateId(catalogId);
            if (stream == null) throw new ArgumentNullException(nameof(stream));
            using (var buffer = new MemoryStream())
            using (var sha = SHA256.Create())
            {
                stream.CopyTo(buffer);
                var facts = CardFacts.Read(buffer.ToArray(), catalogId, campaign: true);
                if (facts.UsesClientIdentity)
                {
                    if (resolveClientId == null)
                        throw new InvalidDataException("Campaign catalog requires a client identity resolver: " + catalogId);
                    BindClientIdentities(facts.Cards, resolveClientId);
                    byte[] historicalStats = CampaignCardStats.ApplyEmbedded(facts);
                    if (historicalStats.Length == 0 && facts.Cards.Any(row => row.EffectId == CampaignGvgEffects.Recipe))
                        throw new InvalidDataException("Missing historical stats for campaign catalog: " + catalogId);
                    buffer.Write(historicalStats, 0, historicalStats.Length);
                    // Pin every resolved identity, including uncollectible dependencies, in saved matches.
                    AppendClientIds(buffer, facts.Cards);
                }
                else if (facts.Cards.Any(row => row.HeroPowerId != null || row.ClientId != null || row.ClientType != null))
                    throw new InvalidDataException("Client aliases and string hero power IDs require client identity: " + catalogId);

                string profileDigest = Hash(buffer, sha);
                using var encounters = typeof(CampaignCardCatalog).Assembly.GetManifestResourceStream(
                    CardFacts.ResourcePrefix + catalogId + ".encounters.json");
                if (encounters == null)
                    return new CampaignCardCatalog(facts, profileDigest, profileDigest);

                // Profiles pin collectible definitions. The match catalog also pins encounter-only entities.
                using var encounterBytes = new MemoryStream();
                encounters.CopyTo(encounterBytes);
                var additions = CardFacts.Read(encounterBytes.ToArray(), catalogId, campaign: true);
                if (!facts.UsesClientIdentity || !additions.UsesClientIdentity || additions.CoinId != null || additions.MatchRules != null ||
                    additions.Cards.Any(row => row.Tags.Any(tag => tag.GameTag == GameTag.COLLECTIBLE && (int)tag.TagValue != 0)))
                    throw new InvalidDataException("Invalid encounter-only card catalog: " + catalogId);
                BindClientIdentities(additions.Cards, resolveClientId, facts.Cards);
                facts.Cards = facts.Cards.Concat(additions.Cards).ToArray();
                encounterBytes.Position = 0;
                encounterBytes.CopyTo(buffer);
                AppendClientIds(buffer, additions.Cards);
                return new CampaignCardCatalog(facts, Hash(buffer, sha), profileDigest);
            }
        }

        private static string Hash(MemoryStream buffer, HashAlgorithm sha)
        {
            buffer.Position = 0;
            return BitConverter.ToString(sha.ComputeHash(buffer)).Replace("-", "").ToLowerInvariant();
        }

        private static void AppendClientIds(Stream stream, IEnumerable<CardFacts.Entity> rows)
        {
            using var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
            foreach (var row in rows) writer.Write(row.AssetId);
        }

        private IAura BindAura(Card card, string effectId, int amount, Race race)
        {
            var enchantment = card.Entourage.Length == 1 ? FromId(card.Entourage[0]) : null;
            bool hasEnchant = enchantment?.Power?.Enchant is { IsOneTurnEffect: false };
            bool hasRace = race != Race.INVALID && race != Race.ALL && Enum.IsDefined(typeof(Race), race);
            if (card.Type == CardType.MINION && !card.ChooseOne && card[GameTag.BATTLECRY] == 0 && !card.Deathrattle)
            {
                switch (effectId)
                {
                    case "other-friendly-minions-aura" when hasEnchant:
                        return new Aura(AuraType.BOARD_EXCEPT_SOURCE, enchantment);
                    case "friendly-race-aura" when hasEnchant && hasRace:
                        return new Aura(AuraType.BOARD, enchantment) { Condition = SelfCondition.IsRace(race) };
                    case "other-friendly-race-aura" when hasEnchant && hasRace:
                        return new Aura(AuraType.BOARD_EXCEPT_SOURCE, enchantment) { Condition = SelfCondition.IsRace(race) };
                    case "other-race-aura" when hasEnchant && hasRace:
                        var matchesRace = SelfCondition.IsRace(race);
                        return new MultiAura(new Aura(AuraType.BOARD_EXCEPT_SOURCE, enchantment) { Condition = matchesRace },
                            new Aura(AuraType.OP_BOARD, enchantment) { Condition = matchesRace });
                    case "adjacent-minions-aura" when hasEnchant:
                        return new AdjacentAura(enchantment);
                    case "friendly-spell-discount-aura" when amount > 0:
                        return new Aura(AuraType.HAND, Effects.ReduceCost(amount)) { Condition = SelfCondition.IsSpell };
                    case "friendly-minion-surcharge-aura" when amount > 0:
                        return new Aura(AuraType.HAND, Effects.AddCost(amount)) { Condition = SelfCondition.IsMinion };
                    case "minion-surcharge-aura" when amount > 0:
                        return new Aura(AuraType.HANDS, Effects.AddCost(amount)) { Condition = SelfCondition.IsMinion };
                    case "charge-with-weapon-aura":
                        return new AdaptiveEffect(SelfCondition.IsWeaponEquiped, GameTag.CHARGE);
                    case "healing-is-damage-aura":
                        return new Aura(AuraType.CONTROLLER, new Effect(GameTag.HEALING_DOES_DAMAGE, EffectOperator.SET, 1));
                }
            }
            throw new InvalidDataException("Unknown or incomplete campaign aura: " + effectId + " (" + card.Id + ")");
        }

        private static void BindClientIdentities(CardFacts.Entity[] rows, Func<string, CardType, int> resolveClientId, CardFacts.Entity[] baseCards = null)
        {
            var byId = baseCards?.ToDictionary(row => row.Id, row => row.AssetId, StringComparer.Ordinal)
                ?? new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var row in rows)
            {
                if (string.IsNullOrWhiteSpace(row.Id) || row.Id.StartsWith("$", StringComparison.Ordinal) ||
                    row.AssetId != 0 || string.IsNullOrWhiteSpace(row.EffectId) || row.Tags.Any(tag =>
                        tag.GameTag == GameTag.CARDNAME || tag.GameTag == GameTag.CARDTEXT || tag.GameTag == GameTag.HERO_POWER))
                    throw new InvalidDataException("Invalid client-backed campaign definition: " + row.Id);

                var type = (CardType)(int)row.Tags.FirstOrDefault(tag => tag.GameTag == GameTag.CARDTYPE).TagValue;
                if ((type == CardType.HERO) != (row.HeroPowerId != null))
                    throw new InvalidDataException("Invalid client-backed campaign hero power reference: " + row.Id);
                string nativeId = row.ClientId ?? row.Id;
                if (string.IsNullOrWhiteSpace(nativeId) || nativeId.StartsWith("$", StringComparison.Ordinal))
                    throw new InvalidDataException("Invalid client card ID for " + row.Id);
                // The two BRM Druid forms became minion cards in the native choice UI.
                // Keep their historical spell type in the engine and check the actual presentation type.
                if (row.ClientType.HasValue && (row.ClientType != CardType.MINION || type != CardType.SPELL ||
                    row.EffectId != "transform-choice-source" || row.Tags.Any(tag => tag.GameTag == GameTag.COLLECTIBLE && (int)tag.TagValue != 0)))
                    throw new InvalidDataException("Invalid native type for campaign choice: " + row.Id);
                row.AssetId = resolveClientId(nativeId, row.ClientType ?? type);
                if (row.AssetId <= 0)
                    throw new InvalidDataException("Campaign card is missing from the client: " + nativeId);
                if (!byId.TryAdd(row.Id, row.AssetId))
                    throw new InvalidDataException("Repeated client-backed campaign card: " + row.Id);
                if (row.EffectId == "none") row.EffectId = null;
            }
            foreach (var row in rows)
            {
                if (row.HeroPowerId == null) continue;
                if (!byId.TryGetValue(row.HeroPowerId, out int powerAssetId))
                    throw new InvalidDataException("Campaign hero has an unknown hero power: " + row.Id);
                row.Tags = row.Tags.Append(new Tag(GameTag.HERO_POWER, powerAssetId)).ToArray();
            }
        }

        private static string ResourceName(string id) => CardFacts.ResourcePrefix + id + ".json";

        private static void ValidateId(string id)
        {
            if (id == null || !IdPattern.IsMatch(id)) throw new ArgumentException("Invalid card catalog ID.", nameof(id));
        }
    }
}
