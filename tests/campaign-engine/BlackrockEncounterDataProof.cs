using System.Security.Cryptography;
using System.Text;
using SabberStoneCore.Campaigns;
using SabberStoneCore.Enums;

internal static class BlackrockEncounterDataProof
{
    internal static void Run()
    {
        var adventure = CampaignEraCatalog.Installed.FindAdventure("blackrock-mountain");
        var normal = Encounters(CampaignEncounterMode.Normal);
        var heroic = Encounters(CampaignEncounterMode.Heroic);
        var challenges = Encounters(CampaignEncounterMode.ClassChallenge);
        Verify(normal.Select(e => e.ScenarioId).SequenceEqual(Enumerable.Range(319, 17)), "Normal scenario IDs");
        Verify(heroic.Select(e => e.ScenarioId).SequenceEqual([337, 338, 339, 340, 341, 343, 344, 345,
            361, 346, 347, 348, 349, 350, 351, 352, 362]), "Heroic scenario IDs in wing order");
        Verify(normal.GroupBy(e => e.WingTitle).Select(g => g.Count()).SequenceEqual([3, 3, 3, 4, 4]), "wing sizes");
        Verify(adventure.Encounters.All(e => e.BoardId == 7 && e.WingGold == 700), "board and wing prices");
        Verify(heroic.Select(e => e.BossArmor).SequenceEqual([15, 15, 15, 0, 50, 15, 15, 30, 15, 15,
            15, 0, 0, 15, 15, 15, 30]), "Heroic starting armor before any transformations");
        Verify(normal.Single(e => e.ScenarioId == 335).BossArmor == 10, "final Normal starting armor");
        Verify(heroic.All(e => e.Rewards.Count == 0) && adventure.HeroicCardBack == 21, "Heroic rewards");
        int asset = 0;
        var catalog = CampaignCardCatalog.Load("blackrock-mountain", (_, _) => ++asset);
        string[] automaticPowers = ["BRMA01_2", "BRMA01_2H", "BRMA04_2", "BRMA07_2H",
            "BRMA10_3", "BRMA10_3H", "BRMA11_2", "BRMA11_2H", "BRMA12_2", "BRMA12_2H",
            "BRMA13_2", "BRMA13_2H", "BRMA13_4", "BRMA13_4H", "BRMA14_2", "BRMA14_2H",
            "BRMA14_4", "BRMA14_4H", "BRMA14_6", "BRMA14_6H", "BRMA14_8", "BRMA14_8H", "BRMA17_8", "BRMA17_8H"];
        Verify(catalog.All.Where(c => c.Id.StartsWith("BRMA") && c[GameTag.AI_MUST_PLAY] == 1)
            .Select(c => c.Id).Order(StringComparer.Ordinal).SequenceEqual(automaticPowers),
            "auto-cast tags, including replacement powers");

        string[] bossRewards = ["019", "007", "017", "010", "033", "006", "014", "018", "022", "015",
            "002", "026", "012", "025", "034", "024", "020"];
        for (int i = 0; i < normal.Length; i++)
            Verify(normal[i].Rewards.Any(r => r.CardId == "BRM_" + bossRewards[i] && r.Copies == 2),
                "first victory reward for " + normal[i].ScenarioId);
        Verify(normal.SelectMany(e => e.Rewards).Where(r => r.Copies == 1).Select(r => r.CardId)
            .SequenceEqual(["BRM_028", "BRM_027", "BRM_029", "BRM_031", "BRM_030"]), "five wing legendaries");
        (int Scenario, string Hero, string Reward)[] classes = [
            (355, "HERO_05", "BRM_013"), (360, "HERO_08", "BRM_003"), (354, "HERO_01", "BRM_016"),
            (356, "HERO_02", "BRM_011"), (336, "HERO_09", "BRM_004"), (357, "HERO_06", "BRM_009"),
            (359, "HERO_07", "BRM_005"), (358, "HERO_03", "BRM_008"), (353, "HERO_04", "BRM_001")];
        Verify(challenges.Select(e => (e.ScenarioId, e.PlayerHeroId, e.Rewards.Single().CardId))
            .SequenceEqual(classes), "class challenges and rewards in wing order");
        foreach (var challenge in challenges)
        {
            var boss = normal.Single(e => e.HeroId == challenge.HeroId);
            Verify(challenge.Deck.Count == boss.Deck.Count && challenge.Deck.All(p => boss.Deck.GetValueOrDefault(p.Key) == p.Value)
                && challenge.HeroPowerId == boss.HeroPowerId && challenge.BossBoard.SequenceEqual(boss.BossBoard),
                "class challenge opponent for " + challenge.ScenarioId);
            Verify(challenge.PlayerDeck.Values.Sum() == 30 && challenge.Rewards.Single().Copies == 2,
                "class challenge deck size and reward quantity for " + challenge.ScenarioId);
        }

        // Independently calculated from the published lists identified in facts/README.md.
        VerifyDecks(normal, false, "1FD7FEB42DFBB12BB412611D32CE0D2627B50979905275136BA8EC213154A4AB");
        VerifyDecks(heroic, false, "4CE099058CE538AB0C11360E600A5CDF7D1FCCEBD873074F2CFC79432469C2B4");
        VerifyDecks(challenges, true, "FDAD4252FD2C5077BE1E9AC89AD017C6E956E0F0B4B70EF0010F759C57866B83");

        CampaignEncounter[] Encounters(CampaignEncounterMode mode) => adventure.Encounters.Where(e => e.Mode == mode).ToArray();
    }

    private static void VerifyDecks(IEnumerable<CampaignEncounter> encounters, bool playerDeck, string expected)
    {
        var lists = encounters.OrderBy(e => e.ScenarioId).Select(e => e.ScenarioId + " " + string.Join(",",
            (playerDeck ? e.PlayerDeck : e.Deck).OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => p.Key + "=" + p.Value)));
        Verify(Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("\n", lists)))) == expected,
            "published card IDs and quantities for " + encounters.First().Mode);
    }

    private static void Verify(bool condition, string field)
    {
        if (!condition) throw new InvalidDataException("Blackrock Mountain encounter data mismatch in " + field);
    }
}
