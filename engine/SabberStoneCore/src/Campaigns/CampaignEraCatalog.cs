using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

namespace SabberStoneCore.Campaigns
{
    public sealed class CampaignEra
    {
        public string Id { get; }
        public string Title { get; }
        public string EnglishTitle { get; }
        public DateTime ReleaseMonth { get; }
        public CampaignEraContent Content { get; }
        public IReadOnlyList<CampaignAdventure> Adventures { get; }
        public IReadOnlyList<CampaignEraUpdate> Updates { get; }
        internal IEnumerable<CampaignEraContent> Revisions => Content == null
            ? Enumerable.Empty<CampaignEraContent>() : Updates.Select(update => update.Content).Prepend(Content);

        internal CampaignEra(XElement row)
        {
            Id = CampaignEraCatalog.Identifier(row, "id");
            Title = CampaignEraCatalog.Required(row, "title");
            EnglishTitle = (string)row.Attribute("titleEn") ?? Title;
            ReleaseMonth = CampaignEraCatalog.Month(row);

            var content = row.Elements("Content").ToArray();
            if (content.Length > 1 || row.Elements().Any(child =>
                child.Name != "Content" && child.Name != "Update" && child.Name != "Adventure"))
                throw new InvalidDataException("Invalid content declaration for era " + Id);
            if (content.Length == 1) Content = new CampaignEraContent(content[0]);

            var adventures = row.Elements("Adventure").Select(adventure => new CampaignAdventure(Id, adventure)).ToArray();
            Adventures = Array.AsReadOnly(adventures);
            var updates = row.Elements("Update").Select(update => new CampaignEraUpdate(update)).ToArray();
            var ids = new HashSet<string>(StringComparer.Ordinal);
            DateTime previousMonth = ReleaseMonth;
            foreach (var update in updates)
            {
                if (!ids.Add(update.Id) || update.ReleaseMonth < previousMonth)
                    throw new InvalidDataException("Invalid update order or duplicate update ID in " + Id);
                previousMonth = update.ReleaseMonth;
            }
            if (Content == null && updates.Length > 0)
                throw new InvalidDataException("Campaign era updates require base content in " + Id);
            Updates = Array.AsReadOnly(updates);
            if (Revisions.Select(revision => revision.RulesId).Distinct(StringComparer.Ordinal).Count() != Revisions.Count())
                throw new InvalidDataException("Repeated rules revision in " + Id);
        }
    }

    public enum CampaignEncounterMode { Normal, Heroic, ClassChallenge }

    public sealed class CampaignAdventure
    {
        public string Id { get; }
        public string EraId { get; }
        public string Title { get; }
        public string EnglishTitle { get; }
        public string ClientAdventure { get; }
        public string ClientSaveKey { get; }
        public int HeroicCardBack { get; }
        internal bool GoldenRewards { get; }
        public IReadOnlyList<CampaignEncounter> Encounters { get; }

        internal CampaignAdventure(string eraId, XElement row)
        {
            Id = CampaignEraCatalog.Identifier(row, "id");
            EraId = eraId;
            Title = CampaignEraCatalog.Required(row, "title");
            string englishTitle = (string)row.Attribute("titleEn");
            EnglishTitle = string.IsNullOrWhiteSpace(englishTitle) ? Title : englishTitle;
            ClientAdventure = (string)row.Attribute("clientAdventure");
            ClientSaveKey = (string)row.Attribute("clientSaveKey");
            HeroicCardBack = row.Attribute("heroicCardBack") == null ? 0 : CampaignRules.Number(row, "heroicCardBack", 1);
            GoldenRewards = (bool?)row.Attribute("goldenRewards") ?? false;
            if (ClientSaveKey != null && ClientAdventure == null)
                throw new InvalidDataException("A client save key requires a native adventure in " + Id);
            var children = row.Elements().ToArray();
            if (children.Any(child => child.Name != "Encounter" && child.Name != "Wing"))
                throw new InvalidDataException("Invalid adventure declaration for " + Id);
            var encounters = children.SelectMany(child => child.Name == "Wing"
                ? ReadWing(child)
                : new[] { new CampaignEncounter(Id, Title, child) }).ToArray();
            if (encounters.Select(encounter => encounter.ScenarioId).Distinct().Count() != encounters.Length)
                throw new InvalidDataException("Duplicate encounter in " + Id);
            Encounters = Array.AsReadOnly(encounters);
            int previousNormal = 0, previousPaidWing = 0;
            foreach (var group in encounters.GroupBy(encounter => encounter.WingFirstScenario))
            {
                var normal = group.Where(encounter => encounter.Mode == CampaignEncounterMode.Normal).ToArray();
                if (normal.Length == 0) throw new InvalidDataException("A wing requires a Normal encounter in " + Id);
                bool paid = normal[0].WingGold > 0;
                if (paid) previousNormal = 0;
                foreach (var encounter in normal)
                {
                    encounter.RequiredScenario = previousNormal;
                    previousNormal = encounter.ScenarioId;
                }
                foreach (var encounter in group)
                {
                    if (encounter.Mode != CampaignEncounterMode.Normal) encounter.RequiredScenario = previousNormal;
                    encounter.PreviousPaidWing = previousPaidWing;
                }
                if (paid) previousPaidWing = group.Key;
            }
            if (HeroicCardBack > 0 && !encounters.Any(encounter => encounter.Mode == CampaignEncounterMode.Heroic))
                throw new InvalidDataException("A heroic reward requires heroic encounters in " + Id);
        }

        private IEnumerable<CampaignEncounter> ReadWing(XElement wing)
        {
            string title = CampaignEraCatalog.Required(wing, "title");
            var encounters = wing.Elements("Encounter").ToArray();
            if (encounters.Length == 0 || wing.Elements().Any(child => child.Name != "Encounter" && child.Name != "Reward"))
                throw new InvalidDataException("Invalid adventure wing " + title);
            var rewards = wing.Elements("Reward").Select(row => new CampaignCardReward(row)).ToArray();
            int dust = wing.Attribute("dust") == null ? 0 : CampaignRules.Number(wing, "dust", 1);
            int gold = wing.Attribute("gold") == null ? 0 : CampaignRules.Number(wing, "gold", 1);
            string englishTitle = (string)wing.Attribute("titleEn");
            var normal = encounters.Where(row => ((string)row.Attribute("mode") ?? "normal") == "normal").ToArray();
            if (normal.Length == 0) throw new InvalidDataException("Missing Normal encounters in " + title);
            int first = CampaignRules.Number(normal[0], "scenario", 1);
            for (int i = 0; i < encounters.Length; i++)
            {
                bool final = encounters[i] == normal[normal.Length - 1];
                yield return new CampaignEncounter(Id, title, encounters[i], final ? rewards : null, final ? dust : 0, first, gold, englishTitle);
            }
        }
    }

    public readonly struct CampaignCardReward
    {
        public string CardId { get; }
        public int Copies { get; }
        internal bool Retroactive { get; }

        internal CampaignCardReward(XElement row)
        {
            CardId = CampaignEraCatalog.Required(row, "id");
            Copies = CampaignRules.Number(row, "count", 1, 2);
            Retroactive = (bool?)row.Attribute("retroactive") ?? false;
            if (row.HasElements) throw new InvalidDataException("Invalid card reward " + CardId);
        }
    }

    public sealed class CampaignEncounter
    {
        public string AdventureId { get; }
        public int ScenarioId { get; }
        public int DefinitionVersion { get; }
        public int BoardId { get; }
        public string WingTitle { get; }
        public string EnglishWingTitle { get; }
        public int WingFirstScenario { get; }
        public int WingGold { get; }
        internal int PreviousPaidWing { get; set; }
        internal int RequiredScenario { get; set; }
        public CampaignEncounterMode Mode { get; }
        public string PlayerHeroId { get; }
        public IReadOnlyDictionary<string, int> PlayerDeck { get; }
        public string Title { get; }
        public string HeroId { get; }
        public string EnglishTitle { get; }
        public string HeroPowerId { get; }
        public int? BossHealth { get; }
        public int BossArmor { get; }
        public string BossWeaponId { get; }
        public int? BossDeckSize { get; }
        public bool SkipBossDraw { get; }
        public bool PowerFirst { get; }
        public IReadOnlyList<string> PlayerBoard { get; }
        public IReadOnlyList<string> BossBoard { get; }
        public IReadOnlyList<CampaignCardReward> Rewards { get; }
        public int DustReward { get; }
        internal bool ClosesWing { get; }
        public IReadOnlyDictionary<string, int> Deck { get; }
        public IReadOnlyList<string> Dependencies { get; }

        internal CampaignEncounter(string adventureId, string wingTitle, XElement row,
            IReadOnlyList<CampaignCardReward> wingRewards = null, int dustReward = 0, int firstScenario = 0,
            int wingGold = 0, string englishWingTitle = null)
        {
            AdventureId = adventureId;
            WingTitle = wingTitle;
            EnglishWingTitle = englishWingTitle ?? wingTitle;
            ClosesWing = wingRewards != null;
            DustReward = dustReward;
            Title = (string)row.Attribute("title");
            EnglishTitle = (string)row.Attribute("titleEn") ?? Title;
            ScenarioId = Positive(row, "scenario");
            WingFirstScenario = firstScenario == 0 ? ScenarioId : firstScenario;
            WingGold = wingGold;
            Mode = ((string)row.Attribute("mode") ?? "normal") switch
            {
                "normal" => CampaignEncounterMode.Normal,
                "heroic" => CampaignEncounterMode.Heroic,
                "class" => CampaignEncounterMode.ClassChallenge,
                _ => throw new InvalidDataException("Unknown adventure mode for scenario " + ScenarioId)
            };
            PlayerHeroId = (string)row.Attribute("playerHero");
            DefinitionVersion = Positive(row, "version");
            BoardId = Positive(row, "board");
            HeroId = CampaignEraCatalog.Required(row, "hero");
            HeroPowerId = CampaignEraCatalog.Required(row, "power");
            BossHealth = row.Attribute("health") == null ? (int?)null : Positive(row, "health");
            BossArmor = row.Attribute("armor") == null ? 0 : Positive(row, "armor");
            BossWeaponId = (string)row.Attribute("weapon");
            BossDeckSize = row.Attribute("deckSize") == null ? (int?)null : CampaignRules.Number(row, "deckSize", 0, 60);
            SkipBossDraw = (bool?)row.Attribute("skipBossDraw") ?? false;
            PowerFirst = (bool?)row.Attribute("powerFirst") ?? false;
            var deck = new Dictionary<string, int>(StringComparer.Ordinal);
            var playerDeck = new Dictionary<string, int>(StringComparer.Ordinal);
            var dependencies = new List<string>();
            var playerBoard = new List<string>();
            var bossBoard = new List<string>();
            var rewards = new List<CampaignCardReward>();
            foreach (var child in row.Elements())
            {
                string id = CampaignEraCatalog.Required(child, "id");
                if (child.HasElements) throw new InvalidDataException("Invalid encounter entry " + id);
                if (child.Name == "Card" && deck.TryAdd(id, Positive(child, "count"))) continue;
                if (child.Name == "PlayerCard" && playerDeck.TryAdd(id, Positive(child, "count"))) continue;
                if (child.Name == "Requires" && !dependencies.Contains(id)) { dependencies.Add(id); continue; }
                if (child.Name == "PlayerMinion") { playerBoard.Add(id); continue; }
                if (child.Name == "BossMinion") { bossBoard.Add(id); continue; }
                if (child.Name == "Reward") { rewards.Add(new CampaignCardReward(child)); continue; }
                throw new InvalidDataException("Unknown or repeated encounter entry " + id);
            }
            if (wingRewards != null) rewards.AddRange(wingRewards);
            if (rewards.Select(reward => reward.CardId).Distinct(StringComparer.Ordinal).Count() != rewards.Count)
                throw new InvalidDataException("Repeated card reward for scenario " + ScenarioId);
            Rewards = rewards.AsReadOnly();
            Deck = new System.Collections.ObjectModel.ReadOnlyDictionary<string, int>(deck);
            if (Mode == CampaignEncounterMode.ClassChallenge ? string.IsNullOrEmpty(PlayerHeroId) || playerDeck.Count == 0
                : PlayerHeroId != null || playerDeck.Count != 0)
                throw new InvalidDataException("Inconsistent class challenge deck for scenario " + ScenarioId);
            PlayerDeck = new System.Collections.ObjectModel.ReadOnlyDictionary<string, int>(playerDeck);
            Dependencies = dependencies.AsReadOnly();
            PlayerBoard = playerBoard.AsReadOnly();
            BossBoard = bossBoard.AsReadOnly();
        }

        public PlayerTask ChooseAction(Controller boss, IReadOnlyList<PlayerTask> options)
        {
            // A draw power can become useful later in this turn, after playing a card from a full hand.
            if (boss.Hero.HeroPower.Card.Id is "NAX8_02" or "NAX9_06" &&
                (boss.DeckZone.Count == 0 || boss.HandZone.IsFull))
                options = options.Where(task => task.PlayerTaskType != PlayerTaskType.HERO_POWER).ToArray();
            var action = ChoosePriorityPower(options) ?? CampaignPilot.Choose(CampaignDeckPlan.Tempo, boss, options, 0);
            if (action?.PlayerTaskType == PlayerTaskType.END_TURN && !boss.BoardZone.IsFull &&
                boss.Hero.HeroPower.Card.Id is "BRMA09_5" or "BRMA09_5H" or "BRMA14_10")
            {
                // Dismount and the final Normal Activate! can spend the boss's leftover mana.
                return options.FirstOrDefault(task => task.PlayerTaskType == PlayerTaskType.HERO_POWER) ?? action;
            }
            return action;
        }

        public PlayerTask ChoosePriorityPower(IEnumerable<PlayerTask> options) => options
            .Where(task => task.PlayerTaskType == PlayerTaskType.HERO_POWER &&
                (PowerFirst || IsPriorityPower(task.Controller.Hero.HeroPower.Card)) &&
                (task.Controller.Hero.HeroPower.Card.Id != "NAX8_02" || task.Controller.HandZone.Count < 5) &&
                (task.ActionTarget == null || task.ActionTarget.Controller == task.Controller.Opponent))
            .OrderByDescending(task => task.Controller.Hero.HeroPower.Card.Id == "BRMA03_2" && task.ActionTarget == task.Controller.Opponent.Hero)
            .ThenByDescending(task => task.ActionTarget is Character target ? target.AttackDamage : 0)
            .FirstOrDefault();

        private static bool IsPriorityPower(SabberStoneCore.Model.Card power) =>
            power[GameTag.AI_MUST_PLAY] != 0 || power.Id is "BRMA03_2" or "BRMA05_2" or "BRMA05_2H" or "BRMA16_2" or "BRMA16_2H";

        private static int Positive(XElement row, string name)
        {
            if (int.TryParse((string)row.Attribute(name), NumberStyles.None, CultureInfo.InvariantCulture, out int value) && value > 0)
                return value;
            throw new InvalidDataException("Invalid encounter " + name);
        }
    }

    public sealed class CampaignEraUpdate
    {
        public string Id { get; }
        public DateTime ReleaseMonth { get; }
        public CampaignEraContent Content { get; }

        internal CampaignEraUpdate(XElement row)
        {
            Id = CampaignEraCatalog.Identifier(row, "id");
            ReleaseMonth = CampaignEraCatalog.Month(row);
            var children = row.Elements().ToArray();
            if (children.Length != 1 || children[0].Name != "Content")
                throw new InvalidDataException("Invalid content declaration for campaign update " + Id);

            Content = new CampaignEraContent(children[0]);
        }
    }

    public sealed class CampaignEraContent
    {
        public string RulesId { get; }
        public string CardPoolId { get; }
        public string CollectionId { get; }
        public string EconomyId { get; }
        public string HeroesId { get; }
        public string OpponentsId { get; }
        public IReadOnlyList<string> AdventureIds { get; }
        public string LadderId { get; }
        internal int? MetaDeckGroup { get; }
        public bool HasMissions { get; }
        internal bool HasAdventureMissions { get; }
        internal bool HasGvgMissions { get; }
        internal bool HasEraMissions => HasAdventureMissions || HasGvgMissions;
        public bool HasArena { get; }
        internal IReadOnlyList<string> MetaDeckIds { get; }
        internal IReadOnlyList<PackBinding> Packs { get; }
        internal (string Ru, string En) Introduction { get; }
        internal IReadOnlyDictionary<string, (string Ru, string En)> CardChanges { get; }

        internal sealed class PackBinding
        {
            public string OfferId { get; }
            public string ClientBooster { get; }
            public bool Reward { get; }

            internal PackBinding(XElement row)
            {
                OfferId = row.Attribute("offer") == null ? null : CampaignEraCatalog.Identifier(row, "offer");
                ClientBooster = CampaignEraCatalog.Required(row, "clientBooster");
                Reward = (bool?)row.Attribute("reward") ?? false;
            }
        }

        internal CampaignEraContent(XElement row)
        {
            RulesId = CampaignEraCatalog.Identifier(row, "rules");
            CardPoolId = CampaignEraCatalog.Identifier(row, "cards");
            CollectionId = CampaignEraCatalog.Identifier(row, "collection");
            EconomyId = CampaignEraCatalog.Identifier(row, "economy");
            HeroesId = CampaignEraCatalog.Identifier(row, "heroes");
            OpponentsId = CampaignEraCatalog.Identifier(row, "opponents");
            LadderId = row.Attribute("ladder") == null ? null : CampaignEraCatalog.Identifier(row, "ladder");
            if (row.Attribute("metaDeckGroup") != null)
            {
                if (LadderId == null) throw new InvalidDataException("A shop deck group requires a ladder in " + RulesId);
                MetaDeckGroup = CampaignRules.Number(row, "metaDeckGroup", 0);
            }
            HasMissions = (bool?)row.Attribute("classicMissions") ?? false;
            HasAdventureMissions = (bool?)row.Attribute("adventureMissions") ?? false;
            HasGvgMissions = (bool?)row.Attribute("gvgMissions") ?? false;
            HasArena = (bool?)row.Attribute("arena") ?? false;

            var items = row.Elements().ToArray();
            if (items.Any(item => item.HasElements || item.Name != "Adventure" && item.Name != "MetaDeck" &&
                item.Name != "Pack" && item.Name != "Introduction" && item.Name != "CardChange"))
                throw new InvalidDataException("Invalid campaign content declaration.");
            var intro = row.Elements("Introduction").SingleOrDefault();
            if (intro != null) Introduction = ReadText(intro);
            CardChanges = row.Elements("CardChange").ToDictionary(item => CampaignEraCatalog.Required(item, "id"), ReadText);
            AdventureIds = ReadIds(row.Elements("Adventure"));
            if (HasAdventureMissions && (!HasMissions || AdventureIds.Count == 0))
                throw new InvalidDataException("Adventure missions require enabled missions and an adventure in " + RulesId);
            if (HasGvgMissions && (!HasMissions || HasAdventureMissions))
                throw new InvalidDataException("GvG missions require enabled missions and a separate roadmap from adventure missions in " + RulesId);
            MetaDeckIds = ReadIds(row.Elements("MetaDeck"));
            var packs = row.Elements("Pack").Select(item => new PackBinding(item)).ToArray();
            if (packs.Select(pack => pack.OfferId).Distinct(StringComparer.Ordinal).Count() != packs.Length ||
                (packs.Length > 0 || HasMissions || HasArena) && packs.Count(pack => pack.Reward) != 1)
                throw new InvalidDataException("Declare unique pack offers and one reward pack in " + RulesId);
            Packs = Array.AsReadOnly(packs);
        }

        private static IReadOnlyList<string> ReadIds(IEnumerable<XElement> items)
        {
            var ids = items.Select(item => CampaignEraCatalog.Identifier(item, "id")).ToArray();
            if (ids.Distinct(StringComparer.Ordinal).Count() != ids.Length)
                throw new InvalidDataException("Duplicate campaign content ID.");
            return Array.AsReadOnly(ids);
        }

        private static (string Ru, string En) ReadText(XElement row) =>
            (CampaignEraCatalog.Required(row, "ru"), CampaignEraCatalog.Required(row, "en"));
    }

    public sealed class CampaignEraCatalog
    {
        public const string FirstEraId = "classic-2014";
        private const string ResourceName = "SabberStoneCore.Resources.CampaignEras.xml";
        private static readonly Regex IdPattern = new Regex(@"\A[a-z0-9]+(?:-[a-z0-9]+)*\z");
        private static readonly Lazy<CampaignEraCatalog> Embedded = new Lazy<CampaignEraCatalog>(() =>
        {
            var assembly = typeof(CampaignEraCatalog).Assembly;
            using (var stream = assembly.GetManifestResourceStream(ResourceName))
                return Read(stream ?? throw new InvalidDataException("Missing campaign era catalog."),
                    id => assembly.GetManifestResourceStream("SabberStoneCore.Resources.CampaignContent." + id + ".xml"));
        });

        public static CampaignEraCatalog Installed => Embedded.Value;
        public IReadOnlyList<CampaignEra> Eras { get; }
        private readonly Dictionary<string, int> positions = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<string, CampaignAdventure> adventures = new Dictionary<string, CampaignAdventure>(StringComparer.Ordinal);

        private CampaignEraCatalog(CampaignEra[] eras)
        {
            if (eras.Length == 0 || eras[0].Id != FirstEraId)
                throw new InvalidDataException("Campaign era catalog must start with " + FirstEraId);
            for (int i = 0; i < eras.Length; i++)
            {
                var era = eras[i];
                if (!positions.TryAdd(era.Id, i))
                    throw new InvalidDataException("Duplicate campaign era " + era.Id);
                if (i > 0 && era.ReleaseMonth < eras[i - 1].ReleaseMonth)
                    throw new InvalidDataException("Campaign era is out of chronological order: " + era.Id);
                foreach (var adventure in era.Adventures)
                    if (!adventures.TryAdd(adventure.Id, adventure))
                        throw new InvalidDataException("Duplicate campaign adventure " + adventure.Id);
            }
            foreach (var era in eras)
            {
                ValidateAdventureReferences(era.Id, era.Content);
                foreach (var update in era.Updates)
                    ValidateAdventureReferences(era.Id, update.Content);
            }
            Eras = Array.AsReadOnly(eras);
        }

        private void ValidateAdventureReferences(string eraId, CampaignEraContent content)
        {
            if (content == null) return;
            foreach (string id in content.AdventureIds)
                if (FindAdventure(id)?.EraId != eraId)
                    throw new InvalidDataException("Adventure " + id + " is not declared for era " + eraId);
        }

        public CampaignEra Find(string id) =>
            id != null && positions.TryGetValue(id, out int index) ? Eras[index] : null;

        public CampaignAdventure FindAdventure(string id) =>
            id != null && adventures.TryGetValue(id, out var adventure) ? adventure : null;

        public CampaignEra Next(string id) =>
            id != null && positions.TryGetValue(id, out int index) && index + 1 < Eras.Count ? Eras[index + 1] : null;

        public static CampaignEraCatalog Read(Stream stream) => Read(stream, null);

        internal static CampaignEraCatalog Read(Stream stream, Func<string, Stream> openContent)
        {
            using (var reader = XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit }))
            {
                var root = XDocument.Load(reader).Root;
                if (root == null || root.Name != "CampaignEras" || (string)root.Attribute("schemaVersion") != "1"
                    || root.Elements().Any(row => row.Name != "Era"))
                    throw new InvalidDataException("Invalid campaign era catalog schema.");

                if (openContent != null)
                {
                    foreach (var row in root.Elements("Era"))
                    {
                        string id = Identifier(row, "id");
                        using var resource = openContent(id);
                        if (resource == null) continue;
                        using var contentReader = XmlReader.Create(resource, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit });
                        var package = XElement.Load(contentReader);
                        if (row.Element("Content") != null)
                            throw new InvalidDataException("Invalid packaged content for " + id);
                        if (package.Name == "Content")
                            row.Add(package);
                        else if (package.Name == "EraContent" && package.Elements("Content").Count() == 1 &&
                            package.Elements().All(item => item.Name == "Content" || item.Name == "Update"))
                            row.Add(package.Elements());
                        else throw new InvalidDataException("Invalid packaged content for " + id);
                    }
                }

                return new CampaignEraCatalog(root.Elements().Select(row => new CampaignEra(row)).ToArray());
            }
        }

        internal static string Identifier(XElement row, string name)
        {
            var id = Required(row, name);
            if (!IdPattern.IsMatch(id)) throw new InvalidDataException("Invalid campaign identifier: " + id);
            return id;
        }

        internal static DateTime Month(XElement row)
        {
            var value = Required(row, "month");
            if (!DateTime.TryParseExact(value, "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime month))
                throw new InvalidDataException("Invalid campaign release month: " + value);
            return month;
        }

        internal static string Required(XElement row, string name)
        {
            var value = (string)row.Attribute(name);
            if (string.IsNullOrWhiteSpace(value)) throw new InvalidDataException("Missing campaign " + name);
            return value;
        }
    }
}
