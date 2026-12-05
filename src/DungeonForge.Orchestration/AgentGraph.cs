using System.Text.Json;
using DungeonForge.Core;
using static DungeonForge.Orchestration.ArtifactSchema;

namespace DungeonForge.Orchestration;

internal sealed record AgentTask(string Id, string Role, string PromptFile, string[] Dependencies, JsonElement Schema, int ChapterNumber = 0);

internal static class AgentGraph
{
    private static JsonElement Object(params (string Name, object Schema)[] fields) =>
        ArtifactSchema.Create(fields.ToDictionary(field => field.Name, field => field.Schema));

    private static readonly JsonElement Concept = Object(
        ("title", Text), ("premise", Text), ("conflict", Text), ("antagonist", Text),
        ("antagonistMotivation", Text), ("playerMotivation", Text), ("setting", Text), ("themes", TextList),
        ("mystery", Text), ("twists", TextList), ("endings", TextList), ("seedIntegration", Text),
        ("originality", Text), ("weaknesses", TextList));

    private static readonly JsonElement Story = Object(
        ("title", Text), ("synopsis", Text), ("centralConflict", Text), ("worldFacts", TextList),
        ("characters", TextList), ("chapters", ArrayOf(Object(("name", Text), ("objective", Text),
            ("playerChoice", Text), ("consequences", Text)))), ("foreshadowing", TextList),
        ("endings", TextList), ("seedEvidence", ArrayOf(Object(("seedId", Text), ("evidence", Text)))));

    private static readonly JsonElement Assessment = Object(("score", Integer), ("assessment", Text),
        ("constraintsSatisfied", Flag), ("constraintEvidence", Text));

    private static readonly JsonElement Audit = Object(("constraintsSatisfied", Flag), ("constraintEvidence", Text),
        ("findings", ArrayOf(Object(("firstPath", Text), ("firstClaim", Text), ("secondPath", Text),
            ("secondClaim", Text), ("conflict", Text)))));

    internal static readonly AgentTask Repair = new("continuity-repair", "Continuity Editor", "continuity-repair",
        ["revision", "continuity-audit"], Object(("edits", ArrayOf(Object(("path", Text), ("replacement", Text))))));
    internal static JsonElement StorySchema => Story;
    internal static readonly AgentTask Recheck = new("continuity-recheck", "Continuity Recheck", "continuity-audit",
        ["continuity-repair"], Audit);

    private static JsonElement PlayableChapter(int minimumChallenge, int maximumChallenge, int chapterNumber, bool finale)
    {
        (string Name, object Schema)[] fields = [("chapter", Text), ("readAloud", Text),
        ("objective", Text), ("encounters", ArrayOf(Object(("location", Text), ("obstacle", Text),
            ("stakes", Text), ("failureConsequence", Text)))),
        ("clues", ArrayOf(Object(("id", Text), ("location", Text), ("observation", Text)))),
        ("deductions", ArrayOf(Object(("id", Text), ("requires", TextList), ("inference", Text)), maximumChallenge == 0 ? 0 : null)),
        ("gmAnswer", Text), ("choices", ArrayOf(Object(("approach", Text), ("consequence", Text)))),
        ("fallback", Text), ("transition", Text),
        ("treasure", ArrayOf(Object(("name", Text), ("location", Text), ("howToGet", Text), ("use", Text)))),
        ("canonFacts", ArrayOf(Object(("kind", Choice(["character", "location", "faction", "artifact", "world"])),
            ("entity", Text), ("property", Text), ("value", Text)))),
        ("carryover", ArrayOf(Object(("choiceId", Text), ("effect", Text)), chapterNumber == 1 ? 0 : null))];
        if (finale) fields = fields.Where(field => field.Name != "transition").ToArray();
        if (maximumChallenge == 0) return Object([.. fields, ("directDisclosure", Text)]);
        if (minimumChallenge != 10) return Object(fields);
        var clue = Object(("location", Text), ("observation", Text));
        var chain = Object(("firstClue", clue), ("secondClue", clue), ("thirdClue", clue), ("fourthClue", clue),
            ("firstInference", Text), ("secondInference", Text), ("finalInference", Text));
        return Object([.. fields.Where(field => field.Name is not ("clues" or "deductions")), ("chain", chain)]);
    }

    internal static AgentTask Chapter(int number, string outline, Adventure adventure, bool finale) => new(
        $"playable-chapter-{number}", $"Chapter {number} Designer", "playable-chapter",
        number == 1 ? [outline] : [outline, $"playable-chapter-{number - 1}"],
        PlayableChapter(adventure.MinimumChallenge, adventure.MaximumChallenge, number, finale), number);

    internal static AgentTask Mechanics(int number)
    {
        var ability = Choice(["Strength", "Dexterity", "Constitution", "Intelligence", "Wisdom", "Charisma"]);
        var damage = Choice(["acid", "bludgeoning", "cold", "fire", "force", "lightning", "necrotic",
            "piercing", "poison", "psychic", "radiant", "slashing", "thunder"]);
        var schema = Object(("encounters", ArrayOf(Object(("number", Integer), ("resolution", Text), ("failForward", Text),
            ("creatures", ArrayOf(Object(("name", Text), ("profile", Choice(FifthEditionRules.Profiles.Select(profile => profile.Id).ToArray())),
                ("count", Integer)))),
            ("rolls", ArrayOf(Object(("kind", Choice(["check", "save"])), ("ability", ability), ("proficiency", Choice(FifthEditionRules.Proficiencies)),
                ("dc", Integer), ("trigger", Text), ("success", Text), ("failure", Text)))),
            ("hazards", ArrayOf(Object(("trigger", Text), ("saveAbility", ability), ("saveDc", Integer),
                ("diceCount", Integer), ("diceSides", Integer), ("damageType", damage), ("onSuccess", Text), ("onFailure", Text))))))));
        return new($"chapter-mechanics-{number}", $"Chapter {number} 5e Mechanics", "encounter-rules",
            [$"playable-chapter-{number}"], schema);
    }

    internal static AgentTask Playtest(int number)
    {
        var route = Object(("highlight", Text), ("estimatedMinutes", Integer), ("finding", Text));
        return new($"playtest-{number}", $"Chapter {number} Two-Route Playtest", "playtest",
            [$"playable-chapter-{number}", $"chapter-mechanics-{number}"],
            Object(("optionalRoute", route), ("directRoute", route),
                ("notes", ArrayOf(Object(("encounter", Integer), ("text", Text)))), ("retest", Text)));
    }

    internal static bool Passes(JsonElement audit) =>
        audit.GetProperty("constraintsSatisfied").GetBoolean() && audit.GetProperty("findings").GetArrayLength() == 0;

    internal static List<AgentTask> Create(int concepts)
    {
        var tasks = new List<AgentTask>
        {
            new("seeds", "Seed Interpreter", "seed-interpreter", [], Object(
                ("interpretations", ArrayOf(Object(("seedId", Text), ("category", Choice(Enum.GetNames<SeedCategory>())), ("literal", Text),
                    ("metaphorical", Text), ("relationships", TextList), ("risks", TextList),
                    ("unusualAngle", Text), ("complementaryIdea", Text)))),
                ("unresolvedConflict", Flag), ("conflictExplanation", Text)))
        };
        var reviews = new List<string>();
        for (int i = 1; i <= concepts; i++)
        {
            var concept = $"concept-{i}";
            var review = $"review-{i}";
            tasks.Add(new(concept, "Concept Synthesis", "concept-synthesis", ["seeds"], Concept));
            tasks.Add(new(review, "Concept Critic", "concept-critic", [concept], Assessment));
            reviews.Add(review);
        }
        tasks.Add(new("selection", "Concept Selection", "", [.. reviews], Object(("selected", Text), ("score", Integer), ("rationale", Text))));
        tasks.Add(new("story", "Story Architect", "story-architect", ["seeds", "selection"], Story));
        tasks.Add(new("critique", "Story Critic", "story-critic", ["story"], Object(
            ("findings", TextList), ("strengths", TextList), ("revisionBrief", Text))));
        tasks.Add(new("revision", "Editor", "editor", ["story", "critique"], Story));
        tasks.Add(new("continuity-audit", "Continuity Audit", "continuity-audit", ["revision"], Audit));

        return tasks;
    }
}

