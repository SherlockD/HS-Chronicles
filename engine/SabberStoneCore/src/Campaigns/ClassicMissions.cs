using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

namespace SabberStoneCore.Campaigns
{
    public enum CampaignMissionGroup { Rank, Play, Class, Arena, Adventure, Gvg }

    internal enum ClassicMissionId
    {
        BronzeFive, SilverTen, GoldTen, PlatinumTen, DiamondTen, DiamondFive, Legend,
        FirstMatch, FirstWin, Upgrade, Opening, HeroPower, SettledDeck, Trade, Deathrattles,
        SpellRemoval, RetakeBoard, HeavyMinion, PlatinumWins, Comeback, DecisiveTurn,
        SecondDeck, RankedRegular, RankedVeteran, RankedMaster,
        ArenaRun, ArenaWin, ArenaSixTotal, ArenaCareer, ArenaThree, ArenaSeven, ArenaTen, ArenaTwelve,
        AdventureFirstWin, AdventureWing, AdventureClear,
        GvgMechs, GvgSpareParts, GvgWorkshop
    }

    public sealed class CampaignMission
    {
        internal ClassicMissionId Id { get; }
        public string Key => Id.ToString();
        public CampaignMissionGroup Group { get; }
        public CardClass HeroClass { get; }
        public string TitleRu { get; }
        public string TitleEn { get; }
        public string GoalRu { get; }
        public string GoalEn { get; }
        public int Target { get; }
        public int Scrolls { get; }

        internal CampaignMission(ClassicMissionId id, CampaignMissionGroup group, string titleRu, string titleEn,
            string goalRu, string goalEn, int target, int scrolls, CardClass heroClass)
        {
            Id = id;
            Group = group;
            TitleRu = titleRu;
            TitleEn = titleEn;
            GoalRu = goalRu;
            GoalEn = goalEn;
            Target = target;
            Scrolls = scrolls * CampaignRoadmap.ScrollScale;
            HeroClass = heroClass;
        }
    }

    public readonly struct CampaignMissionProgress
    {
        public CampaignMission Mission { get; }
        public int Value { get; }
        public bool Completed => Value == Mission.Target;

        internal CampaignMissionProgress(CampaignMission mission, int value)
        {
            Mission = mission;
            Value = value;
        }
    }

    internal sealed class ClassicMissions
    {
        private static readonly CampaignMission[] Missions =
        {
            Rank(ClassicMissionId.BronzeFive, "Бронза 5", "Bronze 5", 15, 1),
            Rank(ClassicMissionId.SilverTen, "Серебро 10", "Silver 10", 30, 2),
            Rank(ClassicMissionId.GoldTen, "Золото 10", "Gold 10", 60, 5),
            Rank(ClassicMissionId.PlatinumTen, "Платина 10", "Platinum 10", 90, 8),
            Rank(ClassicMissionId.DiamondTen, "Алмаз 10", "Diamond 10", 120, 10),
            Rank(ClassicMissionId.DiamondFive, "Алмаз 5", "Diamond 5", LadderRules.DiamondFiveIndex, 12),
            Rank(ClassicMissionId.Legend, "Легенда", "Legend", LadderRules.LegendIndex, 15),

            Play(ClassicMissionId.FirstMatch, "За стол!", "Take a Seat", "Завершите зачётный рейтинговый бой.", "Finish a qualifying ranked match.", 1, 2),
            Play(ClassicMissionId.Upgrade, "Первое усиление", "First Upgrade", "Разыграйте в рейтинге карту, которую открыли в комплекте или создали за пыль.", "Play a card from your ranked deck that you opened in a pack or crafted.", 1, 2),
            Play(ClassicMissionId.SettledDeck, "Колода прижилась", "A Deck of Your Own", "Выиграйте 3 рейтинговых боя или завершите 5 зачётных рейтинговых боёв.", "Win three ranked matches or finish five qualifying ranked matches.", 5, 3),
            Play(ClassicMissionId.SecondDeck, "Вторая сборка", "Second Build", "Завершите зачётный рейтинговый бой колодой, в которой заменено не менее 5 карт по сравнению с первой сыгранной колодой.", "Finish a qualifying ranked match with at least five cards replaced from your first ranked deck.", 1, 8),
            Play(ClassicMissionId.FirstWin, "Первая победа", "First Victory", "Выиграйте рейтинговый бой.", "Win a ranked match.", 1, 2),
            Play(ClassicMissionId.Opening, "Хорошее начало", "Good Opening", "Разыграйте 3 карты за 1–2 маны на своих первых двух ходах суммарно за любые бои.", "Play three cards for 1–2 Mana during your first two turns, across any matches.", 3, 2),
            Play(ClassicMissionId.HeroPower, "Герой в деле", "Hero at Work", "Используйте силу героя в 3 разных боях.", "Use your Hero Power in three different matches.", 3, 2),
            Play(ClassicMissionId.Trade, "Выгодный размен", "Good Trade", "Трижды уничтожьте вражеское существо атакой своего, которое выжило.", "Destroy three enemy minions by attacking with a minion that survives.", 3, 3),
            Play(ClassicMissionId.Deathrattles, "Последнее слово", "Last Word", "Активируйте 4 своих предсмертных хрипа.", "Trigger four friendly Deathrattles.", 4, 3),
            Play(ClassicMissionId.SpellRemoval, "Точечное снятие", "Spell Removal", "Уничтожьте 3 вражеских существ заклинаниями.", "Destroy three enemy minions with spells.", 3, 3),
            Play(ClassicMissionId.RetakeBoard, "Перехват инициативы", "Turn the Tables", "Начните ход с меньшим числом существ, чем у соперника, и закончите ход с большим.", "Start your turn with fewer minions than your opponent and end it with more.", 1, 3),
            Play(ClassicMissionId.HeavyMinion, "Тяжёлая артиллерия", "Heavy Artillery", "Атакуйте существом, на розыгрыш которого потратили 6 маны или больше.", "Attack with a minion you paid at least 6 Mana to play.", 1, 3),
            Play(ClassicMissionId.PlatinumWins, "Закрепиться", "Hold Your Ground", "Выиграйте 3 рейтинговых боя, начатых на Платине 10 или выше.", "Win three ranked matches started at Platinum 10 or higher.", 3, 5),
            Play(ClassicMissionId.Comeback, "На волоске", "Close Call", "Выиграйте бой, в котором здоровье вашего героя опускалось до 10 или ниже.", "Win a match after your hero drops to 10 Health or less.", 1, 5),
            Play(ClassicMissionId.DecisiveTurn, "Решающий ход", "Decisive Turn", "Уничтожьте 3 вражеских существ или нанесите вражескому герою 10 урона за один свой ход.", "Destroy three enemy minions or deal 10 damage to the enemy hero in one of your turns.", 1, 5),

            Play(ClassicMissionId.RankedRegular, "Постоянный соперник", "Ranked Regular", "Завершите 10 зачётных рейтинговых боёв.", "Finish ten qualifying ranked matches.", 10, 3),
            Play(ClassicMissionId.RankedVeteran, "Опытный соперник", "Ranked Veteran", "Завершите 20 зачётных рейтинговых боёв.", "Finish twenty qualifying ranked matches.", 20, 6),
            Play(ClassicMissionId.RankedMaster, "Завсегдатай таверны", "Tavern Regular", "Завершите 35 зачётных рейтинговых боёв.", "Finish thirty-five qualifying ranked matches.", 35, 10),

            Arena(ClassicMissionId.ArenaWin, "Есть победа!", "On the Board", "Выиграйте бой на Арене.", "Win an Arena match.", 1, 2),
            Arena(ClassicMissionId.ArenaRun, "Первый заход", "First Run", "Завершите заход с 3 поражениями или 12 победами.", "Finish a run at three losses or twelve wins.", 1, 3),
            Arena(ClassicMissionId.ArenaSixTotal, "Освоился", "Getting the Hang of It", "Наберите 6 побед за любые заходы.", "Win six matches across any Arena runs.", 6, 3),
            Arena(ClassicMissionId.ArenaCareer, "Ветеран Арены", "Arena Veteran", "Наберите 12 побед за любые заходы на Арену.", "Win twelve matches across any Arena runs.", 12, 3),
            Arena(ClassicMissionId.ArenaThree, "Крепкий заход", "Solid Run", "Наберите 3 победы за один заход.", "Reach three wins in a single run.", 3, 4),
            Arena(ClassicMissionId.ArenaSeven, "Семёрка", "Lucky Seven", "Наберите 7 побед за один заход.", "Reach seven wins in a single run.", 7, 6),
            Arena(ClassicMissionId.ArenaTen, "Двузначный счёт", "Double Digits", "Наберите 10 побед за один заход.", "Reach ten wins in a single run.", 10, 8),
            Arena(ClassicMissionId.ArenaTwelve, "Двенадцать!", "Twelve!", "Наберите 12 побед за один заход.", "Reach twelve wins in a single run.", 12, 12),

            Adventure(ClassicMissionId.AdventureFirstWin, "Вход в некрополь", "Into the Necropolis",
                "Победите первого босса приключения.", "Defeat the first boss of the adventure.", 3),
            Adventure(ClassicMissionId.AdventureWing, "Крыло за крылом", "Wing by Wing",
                "Победите всех боссов одного крыла.", "Defeat every boss in one wing.", 5),
            Adventure(ClassicMissionId.AdventureClear, "Некрополь пал", "The Necropolis Falls",
                "Победите всех боссов приключения.", "Defeat every boss of the adventure.", 8),

            Gvg(ClassicMissionId.GvgMechs, "Сборочная линия", "Assembly Line",
                "Разыграйте 6 механизмов в зачётных рейтинговых боях.", "Play six Mechs in qualifying ranked matches.", 6, 3),
            Gvg(ClassicMissionId.GvgSpareParts, "Ящик с запчастями", "Box of Spare Parts",
                "Разыграйте 3 запчасти в зачётных рейтинговых боях.", "Play three Spare Parts in qualifying ranked matches.", 3, 5),
            Gvg(ClassicMissionId.GvgWorkshop, "Работа в мастерской", "In the Workshop",
                "Разыграйте механизм и запчасть за один ход зачётного рейтингового боя.",
                "Play a Mech and a Spare Part in the same turn of a qualifying ranked match.", 1, 8)
        };

        private static readonly IReadOnlyDictionary<ClassicMissionId, CampaignMission> ById =
            Missions.ToDictionary(mission => mission.Id);

        // Save versions 5 and 6 could award three scroll units for each of these retired quests.
        private static readonly Dictionary<string, int> LegacyTargets = new Dictionary<string, int>(StringComparer.Ordinal)
        {
            ["Druid"] = 2, ["Hunter"] = 8, ["Mage"] = 3, ["Paladin"] = 4, ["Priest"] = 8,
            ["Rogue"] = 3, ["Shaman"] = 4, ["Warlock"] = 4, ["Warrior"] = 8, ["ArenaClasses"] = 2
        };

        private readonly Dictionary<ClassicMissionId, int> _counts;
        private readonly HashSet<string> _acquired;
        private IReadOnlyDictionary<string, int> _firstDeck;
        private int _rankedWins;
        private int _retiredRewards;

        internal ClassicMissions()
        {
            _counts = new Dictionary<ClassicMissionId, int>();
            _acquired = new HashSet<string>(StringComparer.Ordinal);
        }

        private ClassicMissions(ClassicMissions original)
        {
            _counts = new Dictionary<ClassicMissionId, int>(original._counts);
            _acquired = new HashSet<string>(original._acquired, StringComparer.Ordinal);
            _firstDeck = original._firstDeck;
            _rankedWins = original._rankedWins;
            _retiredRewards = original._retiredRewards;
        }

        private static bool InEra(CampaignMission mission, CampaignEraContent content) =>
            content?.HasMissions == true && (mission.Group switch
            {
                CampaignMissionGroup.Arena => content.HasArena,
                CampaignMissionGroup.Adventure => content.HasAdventureMissions,
                CampaignMissionGroup.Gvg => content.HasGvgMissions,
                _ => true
            });

        private static bool EraSpecific(CampaignMission mission) =>
            mission.Group is CampaignMissionGroup.Adventure or CampaignMissionGroup.Gvg;

        internal static int ScrollLimit(CampaignEraContent content, bool includeEraSpecific = true) => Missions
            .Where(mission => InEra(mission, content) && (includeEraSpecific || !EraSpecific(mission)))
            .Sum(mission => mission.Scrolls);
        internal bool Acquired(string cardId) => _acquired.Contains(cardId);
        internal void RecordAcquisition(IEnumerable<string> cards)
        {
            if (!IsComplete(ClassicMissionId.Upgrade)) _acquired.UnionWith(cards);
        }

        private int Value(ClassicMissionId id) => _counts.TryGetValue(id, out int count) ? count : 0;
        private bool IsComplete(ClassicMissionId id) => Value(id) == ById[id].Target;
        internal CampaignMissionProgress[] View(CampaignEraContent content) => Missions.Where(m => InEra(m, content))
            .Select(m => new CampaignMissionProgress(m, Value(m.Id))).ToArray();

        internal CampaignMissionProgress[] ActiveView(CampaignEraContent content) =>
            View(content).Where(progress => !progress.Completed).ToArray();

        internal int EarnedScrolls(CampaignEraContent content)
        {
            var completed = Missions.Where(mission => InEra(mission, content) && IsComplete(mission.Id));
            int ordinary = completed.Where(mission => !EraSpecific(mission)).Sum(mission => mission.Scrolls);
            int eraSpecific = completed.Where(EraSpecific).Sum(mission => mission.Scrolls);
            int retired = _retiredRewards * 3 * CampaignRoadmap.ScrollScale;
            return Math.Min(ScrollLimit(content, includeEraSpecific: false), ordinary + retired) + eraSpecific;
        }

        internal ClassicMissions WithMatch(CampaignEraContent content, Game game, bool qualified, LadderOutcome outcome, LadderPosition before,
            LadderPosition after, int? arenaWins, bool arenaEnded,
            (bool WonBoss, bool ClosedWing, bool ClearedAdventure) adventure, out CampaignMissionProgress[] changes)
        {
            var next = new ClassicMissions(this);
            bool won = outcome == LadderOutcome.Win;
            if (before != null && qualified)
            {
                foreach (var mission in Missions.Where(m => m.Group == CampaignMissionGroup.Rank))
                    next.Raise(mission.Id, after.BestStarIndex);
                next.Add(ClassicMissionId.FirstMatch, 1);
                next.Add(ClassicMissionId.SettledDeck, 1);
                next.Add(ClassicMissionId.RankedRegular, 1);
                next.Add(ClassicMissionId.RankedVeteran, 1);
                next.Add(ClassicMissionId.RankedMaster, 1);
                next.RecordRankedDeck(ClassicMissionMatch.StartingDeck(game));
                if (won)
                {
                    next.Add(ClassicMissionId.FirstWin, 1);
                    next._rankedWins = Math.Min(next._rankedWins + 1, 3);
                    if (next._rankedWins == 3) next.Raise(ClassicMissionId.SettledDeck, ById[ClassicMissionId.SettledDeck].Target);
                    if (before.StarIndex >= ById[ClassicMissionId.PlatinumTen].Target)
                        next.Add(ClassicMissionId.PlatinumWins, 1);
                }
            }
            if (qualified)
                ClassicMissionMatch.Record(game, next, content, before != null, won);

            if (arenaWins is int wins)
            {
                if (arenaEnded) next.Add(ClassicMissionId.ArenaRun, 1);
                if (won)
                {
                    next.Add(ClassicMissionId.ArenaWin, 1);
                    next.Add(ClassicMissionId.ArenaSixTotal, 1);
                    next.Add(ClassicMissionId.ArenaCareer, 1);
                    next.Raise(ClassicMissionId.ArenaThree, wins);
                    next.Raise(ClassicMissionId.ArenaSeven, wins);
                    next.Raise(ClassicMissionId.ArenaTen, wins);
                    next.Raise(ClassicMissionId.ArenaTwelve, wins);
                }
            }
            next.RecordAdventureProgress(adventure);
            if (next.IsComplete(ClassicMissionId.Upgrade)) next._acquired.Clear();
            changes = next.View(content).Where(progress => progress.Value != Value(progress.Mission.Id)).ToArray();
            return next;
        }

        internal void RecordAdventureProgress((bool WonBoss, bool ClosedWing, bool ClearedAdventure) progress)
        {
            if (progress.WonBoss) Raise(ClassicMissionId.AdventureFirstWin, 1);
            if (progress.ClosedWing) Raise(ClassicMissionId.AdventureWing, 1);
            if (progress.ClearedAdventure) Raise(ClassicMissionId.AdventureClear, 1);
        }

        private void RecordRankedDeck(IReadOnlyDictionary<string, int> deck)
        {
            if (IsComplete(ClassicMissionId.SecondDeck)) return;
            if (_firstDeck == null)
            {
                _firstDeck = deck;
                return;
            }
            int replaced = _firstDeck.Sum(pair => Math.Max(0, pair.Value - deck.GetValueOrDefault(pair.Key)));
            if (replaced < 5) return;
            Add(ClassicMissionId.SecondDeck, 1);
            _firstDeck = null;
        }

        internal void Add(ClassicMissionId id, int amount) => Raise(id, Value(id) + Math.Min(amount, ById[id].Target));

        private void Raise(ClassicMissionId id, int value)
        {
            if (value > Value(id)) _counts[id] = Math.Min(value, ById[id].Target);
        }

        internal XElement Write() => new XElement("Missions", new XAttribute("rankedWins", _rankedWins),
            _retiredRewards > 0 ? new XAttribute("retiredRewards", _retiredRewards) : null,
            _counts.OrderBy(pair => pair.Key).Select(pair => new XElement("Progress",
                new XAttribute("id", ById[pair.Key].Key), new XAttribute("value", pair.Value))),
            _acquired.OrderBy(id => id, StringComparer.Ordinal).Select(id => new XElement("Acquired", new XAttribute("id", id))),
            _firstDeck?.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => new XElement("FirstDeckCard",
                new XAttribute("id", pair.Key), new XAttribute("count", pair.Value))));

        internal static ClassicMissions Read(XElement root, CampaignRules rules, CampaignEraContent content)
        {
            var state = new ClassicMissions { _rankedWins = CampaignRules.Number(root, "rankedWins", 0, 3) };
            int legacyLimit = content?.HasMissions == true ? LegacyTargets.Count - (content.HasArena ? 0 : 1) : 0;
            if (root.Attribute("retiredRewards") != null)
                state._retiredRewards = CampaignRules.Number(root, "retiredRewards", 0, legacyLimit);

            var deck = new Dictionary<string, int>(StringComparer.Ordinal);
            var retired = new Dictionary<string, int>(StringComparer.Ordinal);
            var arenaClasses = new HashSet<string>(StringComparer.Ordinal);
            foreach (var row in root.Elements())
            {
                if (row.HasElements) throw InvalidProgress();
                string id = CampaignRules.Required(row, "id");
                bool accepted = row.Name.LocalName switch
                {
                    "Progress" when LegacyTargets.TryGetValue(id, out int target) =>
                        legacyLimit != 0 && (id != "ArenaClasses" || content.HasArena) && root.Attribute("retiredRewards") == null &&
                        retired.TryAdd(id, CampaignRules.Number(row, "value", 1, target)),
                    "Progress" => Enum.TryParse<ClassicMissionId>(id, out var key) && ById.TryGetValue(key, out var mission) &&
                        id == mission.Key && InEra(mission, content) &&
                        state._counts.TryAdd(key, CampaignRules.Number(row, "value", 1, mission.Target)),
                    "Acquired" => rules.CanOwn(id) && state._acquired.Add(id),
                    "FirstDeckCard" => content?.HasMissions == true && rules.CanOwn(id) && deck.TryAdd(id,
                        CampaignRules.Number(row, "count", 1, rules.Cards.FromId(id).Rarity == Rarity.LEGENDARY ? 1 : 2)),
                    "ArenaClass" => content?.HasArena == true && Enum.TryParse<CardClass>(id, out var hero) &&
                        id == hero.ToString() && hero is >= CardClass.DRUID and <= CardClass.WARRIOR && arenaClasses.Add(id),
                    _ => false
                };
                if (!accepted) throw InvalidProgress();
            }
            if (arenaClasses.Count != retired.GetValueOrDefault("ArenaClasses") ||
                state._rankedWins == 3 && !state.IsComplete(ClassicMissionId.SettledDeck) ||
                state._acquired.Count != 0 && state.IsComplete(ClassicMissionId.Upgrade) ||
                deck.Count != 0 && (deck.Values.Sum() != rules.DeckSize || !state.IsComplete(ClassicMissionId.FirstMatch) ||
                    state.IsComplete(ClassicMissionId.SecondDeck)))
                throw InvalidProgress();
            if (deck.Count != 0) state._firstDeck = deck;
            state._retiredRewards += retired.Count(pair => pair.Value == LegacyTargets[pair.Key]);
            return state;
        }

        private static System.IO.InvalidDataException InvalidProgress() =>
            new System.IO.InvalidDataException("Invalid Classic mission progress.");

        private static CampaignMission Rank(ClassicMissionId id, string ru, string en, int target, int scrolls) =>
            new CampaignMission(id, CampaignMissionGroup.Rank, ru, en, $"Достигните ранга {ru}.", $"Reach {en}.", target, scrolls, CardClass.INVALID);

        private static CampaignMission Play(ClassicMissionId id, string ru, string en, string goalRu, string goalEn,
            int target, int scrolls) =>
            new CampaignMission(id, CampaignMissionGroup.Play, ru, en, goalRu, goalEn, target, scrolls, CardClass.INVALID);

        private static CampaignMission Adventure(ClassicMissionId id, string ru, string en, string goalRu, string goalEn, int scrolls) =>
            new CampaignMission(id, CampaignMissionGroup.Adventure, ru, en, goalRu, goalEn, 1, scrolls, CardClass.INVALID);

        private static CampaignMission Arena(ClassicMissionId id, string ru, string en, string goalRu, string goalEn, int target, int scrolls) =>
            new CampaignMission(id, CampaignMissionGroup.Arena, ru, en, goalRu, goalEn, target, scrolls, CardClass.INVALID);

        private static CampaignMission Gvg(ClassicMissionId id, string ru, string en, string goalRu, string goalEn, int target, int scrolls) =>
            new CampaignMission(id, CampaignMissionGroup.Gvg, ru, en, goalRu, goalEn, target, scrolls, CardClass.INVALID);
    }
}
