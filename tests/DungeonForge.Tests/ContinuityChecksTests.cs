using System.Text.Json;
using DungeonForge.Orchestration;

namespace DungeonForge.Tests;

public sealed class ContinuityChecksTests
{
    [Theory]
    [InlineData("The players destroy the artifact, freeing the necromancer's soul.", false)]
    [InlineData("The players open the artifact, freeing the necromancer's soul.", true)]
    public void CrossChecksMonasteryDestructionAcrossChapterAndEnding(string ending, bool passes)
    {
        var story = JsonSerializer.SerializeToElement(new
        {
            chapters = new[] { new { consequences = "Negotiation risks his return, while destruction ensures his demise." } },
            endings = new[] { ending }
        });
        var audit = JsonSerializer.SerializeToElement(new { constraintsSatisfied = true, findings = Array.Empty<string>() });
        var checkedAudit = ContinuityChecks.AddFindings(audit, story);
        Assert.Equal(passes, AgentGraph.Passes(checkedAudit));
    }
}
