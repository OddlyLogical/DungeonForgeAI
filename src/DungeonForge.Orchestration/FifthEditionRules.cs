using System.Text.Json;
using System.Text.Json.Nodes;
using DungeonForge.Core;

namespace DungeonForge.Orchestration;

internal sealed record CreatureProfile(string Id, string Name, string Type, string Cr, int Xp, int Ac, int Hp,
    string HitDice, int Initiative, int SpeedFeet, int[] AbilityScores, int[] Saves, string Senses,
    string Languages, string[] Defenses, string[] Actions, string? Movement = null, string? Skills = null);

internal static class FifthEditionRules
{
    internal static readonly string[] Proficiencies = ["none", "Acrobatics", "Animal Handling", "Arcana", "Athletics",
        "Deception", "History", "Insight", "Intimidation", "Investigation", "Medicine", "Nature", "Perception",
        "Performance", "Persuasion", "Religion", "Sleight of Hand", "Stealth", "Survival", "Thieves' Tools"];

    internal static readonly CreatureProfile[] Profiles =
    [
        new("bandit", "Bandit", "Small or Medium humanoid", "1/8", 25, 12, 11, "2d8+2", 1, 30,
            [11, 12, 12, 10, 10, 10], [0, 1, 1, 0, 0, 0], "Passive Perception 10", "Common, Thieves’ Cant", [],
            ["Scimitar +3, melee 5 ft., 1d6+1 slashing.", "Light crossbow +3, range 80/320 ft., 1d8+1 piercing."]),
        new("skeleton", "Skeleton", "Medium undead", "1/4", 50, 14, 13, "2d8+4", 3, 30,
            [10, 16, 15, 6, 8, 5], [0, 3, 2, -2, -1, -3], "Darkvision 60 ft., Passive Perception 9",
            "Understands Common and one other language. Cannot speak.",
            ["Vulnerable to bludgeoning", "Immune to poison damage, Exhaustion and Poisoned"],
            ["Shortsword +5, melee 5 ft., 1d6+3 piercing.", "Shortbow +5, range 80/320 ft., 1d6+3 piercing."]),
        new("animated-armor", "Animated Armor", "Medium construct", "1", 200, 18, 33, "6d8+6", 2, 25,
            [14, 11, 13, 1, 3, 1], [2, 0, 1, -5, -4, -5], "Blindsight 60 ft., Passive Perception 6", "None",
            ["Immune to poison and psychic damage", "Immune to Charmed, Deafened, Exhaustion, Frightened, Paralyzed, Petrified and Poisoned"],
            ["Multiattack: two slams.", "Slam +4, melee 5 ft., 1d6+2 bludgeoning."]),
        new("specter", "Specter", "Medium undead", "1", 200, 12, 22, "5d8", 2, 30,
            [1, 14, 11, 10, 10, 11], [-5, 2, 0, 0, 0, 0], "Darkvision 60 ft., Passive Perception 10",
            "Understands Common and one other language. Cannot speak.",
            ["Resists acid, bludgeoning, cold, fire, lightning, piercing, slashing and thunder",
             "Immune to necrotic and poison damage, Charmed, Exhaustion, Grappled, Paralyzed, Petrified, Poisoned, Prone, Restrained and Unconscious",
             "Moves through creatures and objects as difficult terrain. Takes 1d10 force if ending its turn inside an object.",
             "Disadvantage on checks and attacks in sunlight"],
            ["Life Drain +4, melee 5 ft., 2d6 necrotic. Reduce the hit point maximum of a creature by the damage it takes."],
            Movement: "Fly 50 ft. (hover)"),
        new("cultist-fanatic", "Cultist Fanatic", "Small or Medium humanoid", "2", 450, 13, 44, "8d8+8", 2, 30,
            [11, 14, 12, 10, 14, 13], [0, 2, 1, 0, 4, 1], "Passive Perception 12", "Common",
            [],
            ["Pact blade +4, melee 5 ft., 1d8+2 slashing plus 2d6 necrotic.",
             "Wisdom spellcasting, DC 12, +4 spell attack. Light and Thaumaturgy at will, Command twice daily, Hold Person once daily.",
             "Bonus action twice daily: cast Spiritual Weapon."], Skills: "Deception +3, Persuasion +3, Religion +2")
    ];

    private static readonly (int Low, int Moderate, int High)[] PerCharacter =
    [
        (50,75,100), (100,150,200), (150,225,400), (250,375,500), (500,750,1100),
        (600,1000,1400), (750,1300,1700), (1000,1700,2100), (1300,2000,2600), (1600,2300,3100),
        (1900,2900,4100), (2200,3700,4700), (2600,4200,5400), (2900,4900,6200), (3300,5400,7800),
        (3800,6100,9800), (4500,7200,11700), (5000,8700,14200), (5500,10700,17200), (6400,13200,22000)
    ];

    internal static object Reference => new
    {
        edition = "2024 fifth edition (SRD 5.2.1)", source = "System Reference Document 5.2.1",
        author = "Wizards of the Coast LLC", sourceUrl = "https://www.dndbeyond.com/srd",
        license = "Creative Commons Attribution 4.0 International", licenseUrl = "https://creativecommons.org/licenses/by/4.0/legalcode",
        adaptation = "Creature profiles are condensed and can be given adventure-specific names. Ability and save order: STR, DEX, CON, INT, WIS, CHA."
    };

    internal static (int Low, int Moderate, int High) Budget(Adventure adventure)
    {
        var (low, moderate, high) = PerCharacter[adventure.PartyLevel - 1];
        return (low * adventure.PartySize, moderate * adventure.PartySize, high * adventure.PartySize);
    }

    internal static JsonElement AddMechanics(JsonElement generated, JsonElement chapter, Adventure adventure)
    {
        var sourceEncounters = chapter.GetProperty("encounters");
        var output = JsonNode.Parse(generated.GetRawText())!.AsObject();
        var entries = output["encounters"]!.AsArray();
        if (entries.Count != sourceEncounters.GetArrayLength())
            throw new JsonException("Provide one mechanics entry per chapter encounter, in chapter order.");

        var budget = Budget(adventure);
        for (int index = 0; index < entries.Count; index++)
        {
            var entry = entries[index]!;
            if (entry["number"]!.GetValue<int>() != index + 1)
                throw new JsonException($"Expected encounter number {index + 1} in chapter order.");
            entry["location"] = sourceEncounters[index].GetProperty("location").GetString();
            int xp = 0;
            foreach (var creature in entry["creatures"]!.AsArray())
            {
                var profile = Profiles.SingleOrDefault(candidate => candidate.Id == creature!["profile"]!.GetValue<string>())
                    ?? throw new JsonException("Choose a creature profile from the fixed catalog.");
                int count = creature!["count"]!.GetValue<int>();
                if (count is < 1 or > 12) throw new JsonException("Creature count must be 1–12.");
                xp += count * profile.Xp;
                creature["statBlock"] = JsonSerializer.SerializeToNode(profile, new JsonSerializerOptions(JsonSerializerDefaults.Web));
            }
            if (xp > budget.High)
                throw new JsonException($"Encounter {index + 1} totals {xp} XP. Reduce it to the party's high budget of {budget.High} XP or less.");
            entry["combatXp"] = xp;
            entry["combatBudgetBand"] = xp == 0 ? "None" : xp <= budget.Low ? "Low" : xp <= budget.Moderate ? "Moderate" : "High";
            foreach (var roll in entry["rolls"]!.AsArray())
            {
                ValidateDc(roll!["dc"]!.GetValue<int>());
                if (roll["kind"]?.GetValue<string>() == "save" && roll["proficiency"]?.GetValue<string>() != "none")
                    throw new JsonException("A saving throw does not use a skill or tool. Set proficiency to none.");
            }
            foreach (var hazard in entry["hazards"]!.AsArray())
            {
                ValidateDc(hazard!["saveDc"]!.GetValue<int>());
                int dice = hazard["diceCount"]!.GetValue<int>();
                int sides = hazard["diceSides"]!.GetValue<int>();
                if (dice is < 1 or > 10 || sides is not (4 or 6 or 8 or 10 or 12))
                    throw new JsonException("Hazard damage needs 1–10 dice with 4, 6, 8, 10 or 12 sides.");
                hazard["damageDice"] = $"{dice}d{sides}";
            }
        }
        return JsonSerializer.SerializeToElement(KeepPlayMoving(output, chapter));
    }

    internal static JsonObject KeepPlayMoving(JsonObject mechanics, JsonElement chapter)
    {
        foreach (var entry in mechanics["encounters"]!.AsArray())
        {
            string? route = entry!["failForward"]?.GetValue<string>();
            if (route is null || Loops(route))
            {
                string authoredFallback = chapter.TryGetProperty("fallback", out var fallback)
                    ? fallback.GetString()! : "Move to a safe position and give the party the next essential lead.";
                entry["failForward"] = Loops(authoredFallback)
                    ? "The party loses time regrouping. Reveal the next essential lead from the chapter clues and carry an existing threat into the next scene."
                    : $"The party loses time regrouping. Then use the chapter fallback: {authoredFallback}";
            }
        }
        return mechanics;
    }

    private static bool Loops(string route) => new[] { "try again", "unable to proceed", "no way out", "repeat the check" }
        .Any(phrase => route.Contains(phrase, StringComparison.OrdinalIgnoreCase));

    private static void ValidateDc(int dc)
    {
        if (dc is < 5 or > 30) throw new JsonException("Difficulty Class must be from 5 through 30.");
    }
}
