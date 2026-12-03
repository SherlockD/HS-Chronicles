using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

namespace SabberStoneCore.Campaigns
{
    public enum CampaignMissionGroup { Rank, Play, Class, Arena }

    internal enum ClassicMissionId
    {
        BronzeFive, SilverTen, GoldTen, PlatinumTen, DiamondTen, DiamondFive, Legend,
        FirstMatch, FirstWin, Upgrade, Opening, HeroPower, SettledDeck, Trade, Deathrattles,
        SpellRemoval, RetakeBoard, HeavyMinion, PlatinumWins, Comeback, DecisiveTurn,
        Druid, Hunter, Mage, Paladin, Priest, Rogue, Shaman, Warlock, Warrior,
        ArenaRun, ArenaWin, ArenaSixTotal, ArenaClasses, ArenaThree, ArenaSeven, ArenaTen, ArenaTwelve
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
            Play(ClassicMissionId.FirstWin, "Первая победа", "First Victory", "Выиграйте рейтинговый бой.", "Win a ranked match.", 1, 2),
            Play(ClassicMissionId.Upgrade, "Первое усиление", "First Upgrade", "Разыграйте в рейтинге карту, которую открыли в комплекте или создали за пыль.", "Play a card from your ranked deck that you opened in a pack or crafted.", 1, 2),
            Play(ClassicMissionId.Opening, "Хорошее начало", "Good Opening", "Разыграйте 3 карты за 1–2 маны на своих первых двух ходах суммарно за любые бои.", "Play three cards for 1–2 Mana during your first two turns, across any matches.", 3, 2),
            Play(ClassicMissionId.HeroPower, "Герой в деле", "Hero at Work", "Используйте силу героя в 3 разных боях.", "Use your Hero Power in three different matches.", 3, 2),
            Play(ClassicMissionId.SettledDeck, "Колода прижилась", "A Deck of Your Own", "Выиграйте 3 рейтинговых боя или завершите 5 зачётных рейтинговых боёв.", "Win three ranked matches or finish five qualifying ranked matches.", 5, 3),
            Play(ClassicMissionId.Trade, "Выгодный размен", "Good Trade", "Трижды уничтожьте вражеское существо атакой своего, которое выжило.", "Destroy three enemy minions by attacking with a minion that survives.", 3, 3),
            Play(ClassicMissionId.Deathrattles, "Последнее слово", "Last Word", "Активируйте 4 своих предсмертных хрипа.", "Trigger four friendly Deathrattles.", 4, 3),
            Play(ClassicMissionId.SpellRemoval, "Точечное снятие", "Spell Removal", "Уничтожьте 3 вражеских существ заклинаниями.", "Destroy three enemy minions with spells.", 3, 3),
            Play(ClassicMissionId.RetakeBoard, "Перехват инициативы", "Turn the Tables", "Начните ход с меньшим числом существ, чем у соперника, и закончите ход с большим.", "Start your turn with fewer minions than your opponent and end it with more.", 1, 3),
            Play(ClassicMissionId.HeavyMinion, "Тяжёлая артиллерия", "Heavy Artillery", "Атакуйте существом, на розыгрыш которого потратили 6 маны или больше.", "Attack with a minion you paid at least 6 Mana to play.", 1, 3),
            Play(ClassicMissionId.PlatinumWins, "Закрепиться", "Hold Your Ground", "Выиграйте 3 рейтинговых боя, начатых на Платине 10 или выше.", "Win three ranked matches started at Platinum 10 or higher.", 3, 5),
            Play(ClassicMissionId.Comeback, "На волоске", "Close Call", "Выиграйте бой, в котором здоровье вашего героя опускалось до 10 или ниже.", "Win a match after your hero drops to 10 Health or less.", 1, 5),
            Play(ClassicMissionId.DecisiveTurn, "Решающий ход", "Decisive Turn", "Уничтожьте 3 вражеских существ или нанесите вражескому герою 10 урона за один свой ход.", "Destroy three enemy minions or deal 10 damage to the enemy hero in one of your turns.", 1, 5),

            Class(ClassicMissionId.Druid, CardClass.DRUID, "Друид", "Druid", "Дважды добейте вражеское существо атакой героя после использования силы героя на том же ходу.", "Destroy two enemy minions by attacking with your hero after using Shapeshift that turn.", 2),
            Class(ClassicMissionId.Hunter, CardClass.HUNTER, "Охотник", "Hunter", "Нанесите 8 урона силой героя.", "Deal 8 damage with your Hero Power.", 8),
            Class(ClassicMissionId.Mage, CardClass.MAGE, "Маг", "Mage", "Добейте 3 вражеских существ силой героя.", "Destroy three enemy minions with your Hero Power.", 3),
            Class(ClassicMissionId.Paladin, CardClass.PALADIN, "Паладин", "Paladin", "Призовите 4 рекрутов силой героя.", "Summon four Silver Hand Recruits with your Hero Power.", 4),
            Class(ClassicMissionId.Priest, CardClass.PRIEST, "Жрец", "Priest", "Восстановите суммарно 8 здоровья своим существам.", "Restore 8 Health to friendly minions.", 8),
            Class(ClassicMissionId.Rogue, CardClass.ROGUE, "Разбойник", "Rogue", "Добейте 3 вражеских существ кинжалом от силы героя.", "Destroy three enemy minions with your Hero Power's dagger.", 3),
            Class(ClassicMissionId.Shaman, CardClass.SHAMAN, "Шаман", "Shaman", "Призовите 4 тотема силой героя.", "Summon four Totems with your Hero Power.", 4),
            Class(ClassicMissionId.Warlock, CardClass.WARLOCK, "Чернокнижник", "Warlock", "Доберите 4 карты силой героя.", "Draw four cards with your Hero Power.", 4),
            Class(ClassicMissionId.Warrior, CardClass.WARRIOR, "Воин", "Warrior", "Получите 8 брони силой героя.", "Gain 8 Armor with your Hero Power.", 8),

            Arena(ClassicMissionId.ArenaWin, "Есть победа!", "On the Board", "Выиграйте бой на Арене.", "Win an Arena match.", 1, 2),
            Arena(ClassicMissionId.ArenaRun, "Первый заход", "First Run", "Завершите заход с 3 поражениями или 12 победами.", "Finish a run at three losses or twelve wins.", 1, 3),
            Arena(ClassicMissionId.ArenaSixTotal, "Освоился", "Getting the Hang of It", "Наберите 6 побед за любые заходы.", "Win six matches across any Arena runs.", 6, 3),
            Arena(ClassicMissionId.ArenaClasses, "Две разные колоды", "Two Different Drafts", "Выиграйте по бою двумя разными классами на Арене.", "Win a match with each of two different classes in Arena.", 2, 3),
            Arena(ClassicMissionId.ArenaThree, "Крепкий заход", "Solid Run", "Наберите 3 победы за один заход.", "Reach three wins in a single run.", 3, 4),
            Arena(ClassicMissionId.ArenaSeven, "Семёрка", "Lucky Seven", "Наберите 7 побед за один заход.", "Reach seven wins in a single run.", 7, 6),
            Arena(ClassicMissionId.ArenaTen, "Двузначный счёт", "Double Digits", "Наберите 10 побед за один заход.", "Reach ten wins in a single run.", 10, 8),
            Arena(ClassicMissionId.ArenaTwelve, "Двенадцать!", "Twelve!", "Наберите 12 побед за один заход.", "Reach twelve wins in a single run.", 12, 12)
        };

        private static readonly IReadOnlyDictionary<ClassicMissionId, CampaignMission> ById =
            Missions.ToDictionary(mission => mission.Id);

        private readonly Dictionary<ClassicMissionId, int> _counts;
        private readonly HashSet<string> _acquired;
        private readonly HashSet<CardClass> _arenaClasses;
        private readonly HashSet<ClassicMissionId> _activeForMatch;
        private int _rankedWins;
        private CardClass? _lastRankedClass;

        internal ClassicMissions()
        {
            _counts = new Dictionary<ClassicMissionId, int>();
            _acquired = new HashSet<string>(StringComparer.Ordinal);
            _arenaClasses = new HashSet<CardClass>();
        }

        private ClassicMissions(ClassicMissions original, HashSet<ClassicMissionId> activeForMatch)
        {
            _counts = new Dictionary<ClassicMissionId, int>(original._counts);
            _acquired = new HashSet<string>(original._acquired, StringComparer.Ordinal);
            _arenaClasses = new HashSet<CardClass>(original._arenaClasses);
            _activeForMatch = activeForMatch;
            _rankedWins = original._rankedWins;
            _lastRankedClass = original._lastRankedClass;
        }

        internal static bool SupportedEra(string era) =>
            era is CampaignEraCatalog.FirstEraId or "curse-of-naxxramas" or "goblins-vs-gnomes";
        internal static bool Available(CampaignRules rules) => rules.EraId == rules.Cards.Id && SupportedEra(rules.EraId);
        internal static bool HasArena(string era) => era == CampaignEraCatalog.FirstEraId;
        private static bool InEra(CampaignMission mission, string era) =>
            mission.Group != CampaignMissionGroup.Arena || HasArena(era);
        internal static int ScrollLimit(string era) => Missions.Where(mission => InEra(mission, era)).Sum(mission => mission.Scrolls);
        internal bool Acquired(string cardId) => _acquired.Contains(cardId);
        internal void RecordAcquisition(IEnumerable<string> cards)
        {
            if (!IsComplete(ClassicMissionId.Upgrade)) _acquired.UnionWith(cards);
        }

        private int Value(ClassicMissionId id) => _counts.TryGetValue(id, out int count) ? count : 0;
        private bool IsComplete(ClassicMissionId id) => Value(id) == ById[id].Target;
        internal CampaignMissionProgress[] View(string era) => Missions.Where(m => InEra(m, era))
            .Select(m => new CampaignMissionProgress(m, Value(m.Id))).ToArray();

        private static int UnlockAt(CampaignMission mission) => CampaignRoadmap.ScrollScale * (mission.Id switch
        {
            ClassicMissionId.FirstMatch or ClassicMissionId.FirstWin or ClassicMissionId.Opening => 0,
            ClassicMissionId.Upgrade or ClassicMissionId.HeroPower => 2,
            ClassicMissionId.SettledDeck or ClassicMissionId.Trade or ClassicMissionId.Deathrattles => 4,
            ClassicMissionId.SpellRemoval or ClassicMissionId.HeavyMinion => 8,
            ClassicMissionId.RetakeBoard or ClassicMissionId.DecisiveTurn => 15,
            ClassicMissionId.Comeback or ClassicMissionId.PlatinumWins => 25,
            _ => mission.Group switch
            {
                CampaignMissionGroup.Rank => 2,
                CampaignMissionGroup.Class => 15,
                CampaignMissionGroup.Arena => 4,
                _ => throw new InvalidOperationException("Missing campaign mission unlock.")
            }
        });

        private IEnumerable<CampaignMission> Active(string era, int scrolls, CardClass hero)
        {
            int playSlots = scrolls == 0 ? 3 : 2;
            return Missions.Where(mission => InEra(mission, era) && !IsComplete(mission.Id) && UnlockAt(mission) <= scrolls &&
                    (mission.Group != CampaignMissionGroup.Class || mission.HeroClass == hero))
                .OrderBy(UnlockAt).GroupBy(mission => mission.Group)
                .SelectMany(group => group.Take(group.Key == CampaignMissionGroup.Play ? playSlots : 1));
        }

        internal CampaignMissionProgress[] ActiveView(string era, int scrolls, CardClass defaultHero, CardClass? arenaHero)
        {
            var hero = _lastRankedClass ?? defaultHero;
            var missions = Active(era, scrolls, hero);
            if (arenaHero is CardClass draft && draft != hero)
                missions = missions.Concat(Active(era, scrolls, draft).Where(mission => mission.Group == CampaignMissionGroup.Class));
            return missions.Select(m => new CampaignMissionProgress(m, Value(m.Id))).ToArray();
        }

        internal int? NextUnlock(string era, int scrolls) => Missions
            .Where(mission => InEra(mission, era) && !IsComplete(mission.Id) && UnlockAt(mission) > scrolls)
            .Select(mission => (int?)UnlockAt(mission)).Min();

        internal ClassicMissions WithMatch(string era, int scrolls, Game game, bool qualified, LadderOutcome outcome, LadderPosition before,
            LadderPosition after, int? arenaWins, bool arenaEnded, out CampaignMissionProgress[] changes)
        {
            // A milestone reached in this match only opens quests for a later match.
            var hero = ClassicMissionMatch.HeroClass(game);
            var active = Active(era, scrolls, hero).Select(mission => mission.Id).ToHashSet();
            var next = new ClassicMissions(this, active);
            if (before != null && HasClassMission(hero)) next._lastRankedClass = hero;
            bool won = outcome == LadderOutcome.Win;
            if (before != null && qualified)
            {
                foreach (var mission in Missions.Where(m => m.Group == CampaignMissionGroup.Rank))
                    next.Raise(mission.Id, after.BestStarIndex);
                next.Add(ClassicMissionId.FirstMatch, 1);
                next.Add(ClassicMissionId.SettledDeck, 1);
                if (won)
                {
                    next.Add(ClassicMissionId.FirstWin, 1);
                    if (active.Contains(ClassicMissionId.SettledDeck))
                    {
                        next._rankedWins = Math.Min(next._rankedWins + 1, 3);
                        if (next._rankedWins == 3) next.Raise(ClassicMissionId.SettledDeck, 5);
                    }
                    if (before.StarIndex >= ById[ClassicMissionId.PlatinumTen].Target)
                        next.Add(ClassicMissionId.PlatinumWins, 1);
                }
            }
            if (qualified)
                ClassicMissionMatch.Record(game, next, before != null, won);

            if (arenaWins is int wins)
            {
                if (arenaEnded) next.Add(ClassicMissionId.ArenaRun, 1);
                if (won)
                {
                    next.Add(ClassicMissionId.ArenaWin, 1);
                    next.Add(ClassicMissionId.ArenaSixTotal, 1);
                    if (active.Contains(ClassicMissionId.ArenaClasses) && next._arenaClasses.Add(hero))
                        next.Raise(ClassicMissionId.ArenaClasses, next._arenaClasses.Count);
                    next.Raise(ClassicMissionId.ArenaThree, wins);
                    next.Raise(ClassicMissionId.ArenaSeven, wins);
                    next.Raise(ClassicMissionId.ArenaTen, wins);
                    next.Raise(ClassicMissionId.ArenaTwelve, wins);
                }
            }
            if (next.IsComplete(ClassicMissionId.Upgrade)) next._acquired.Clear();
            changes = next.View(era).Where(progress => progress.Value != Value(progress.Mission.Id)).ToArray();
            return next;
        }

        internal void Add(ClassicMissionId id, int amount) => Raise(id, Value(id) + Math.Min(amount, ById[id].Target));

        private void Raise(ClassicMissionId id, int value)
        {
            if (_activeForMatch.Contains(id) && value > Value(id)) _counts[id] = Math.Min(value, ById[id].Target);
        }

        internal XElement Write() => new XElement("Missions", new XAttribute("rankedWins", _rankedWins),
            _lastRankedClass is CardClass hero ? new XAttribute("lastRankedClass", hero) : null,
            _counts.OrderBy(pair => pair.Key).Select(pair => new XElement("Progress",
                new XAttribute("id", ById[pair.Key].Key), new XAttribute("value", pair.Value))),
            _acquired.OrderBy(id => id, StringComparer.Ordinal).Select(id => new XElement("Acquired", new XAttribute("id", id))),
            _arenaClasses.OrderBy(heroClass => heroClass).Select(heroClass => new XElement("ArenaClass", new XAttribute("id", heroClass))));

        internal static ClassicMissions Read(XElement root, CampaignRules rules, string era)
        {
            var state = new ClassicMissions { _rankedWins = CampaignRules.Number(root, "rankedWins", 0, 3) };
            if ((string)root.Attribute("lastRankedClass") is string rankedClass)
            {
                if (!TryReadClass(rankedClass, out var hero)) throw InvalidProgress();
                state._lastRankedClass = hero;
            }
            foreach (var row in root.Elements())
            {
                if (row.HasElements) throw InvalidProgress();
                string id = CampaignRules.Required(row, "id");
                bool accepted = row.Name.LocalName switch
                {
                    "Progress" => Enum.TryParse<ClassicMissionId>(id, out var key) && ById.TryGetValue(key, out var mission) &&
                        id == mission.Key && InEra(mission, era) &&
                        state._counts.TryAdd(key, CampaignRules.Number(row, "value", 1, mission.Target)),
                    "Acquired" => rules.CanOwn(id) && state._acquired.Add(id),
                    "ArenaClass" => HasArena(era) && TryReadClass(id, out var heroClass) && state._arenaClasses.Add(heroClass),
                    _ => false
                };
                if (!accepted) throw InvalidProgress();
            }
            if (state._arenaClasses.Count != state.Value(ClassicMissionId.ArenaClasses) ||
                state._rankedWins == 3 && !state.IsComplete(ClassicMissionId.SettledDeck) ||
                state._acquired.Count != 0 && state.IsComplete(ClassicMissionId.Upgrade))
                throw InvalidProgress();
            return state;
        }

        private static bool TryReadClass(string id, out CardClass hero) =>
            Enum.TryParse(id, out hero) && id == hero.ToString() && HasClassMission(hero);

        private static bool HasClassMission(CardClass hero) =>
            Missions.Any(mission => mission.Group == CampaignMissionGroup.Class && mission.HeroClass == hero);

        private static System.IO.InvalidDataException InvalidProgress() =>
            new System.IO.InvalidDataException("Invalid Classic mission progress.");

        private static CampaignMission Rank(ClassicMissionId id, string ru, string en, int target, int scrolls) =>
            new CampaignMission(id, CampaignMissionGroup.Rank, ru, en, $"Достигните ранга {ru}.", $"Reach {en}.", target, scrolls, CardClass.INVALID);

        private static CampaignMission Play(ClassicMissionId id, string ru, string en, string goalRu, string goalEn,
            int target, int scrolls) =>
            new CampaignMission(id, CampaignMissionGroup.Play, ru, en, goalRu, goalEn, target, scrolls, CardClass.INVALID);

        private static CampaignMission Class(ClassicMissionId id, CardClass hero, string ru, string en, string goalRu, string goalEn, int target) =>
            new CampaignMission(id, CampaignMissionGroup.Class, ru, en, goalRu, goalEn, target, 3, hero);

        private static CampaignMission Arena(ClassicMissionId id, string ru, string en, string goalRu, string goalEn, int target, int scrolls) =>
            new CampaignMission(id, CampaignMissionGroup.Arena, ru, en, goalRu, goalEn, target, scrolls, CardClass.INVALID);
    }
}
