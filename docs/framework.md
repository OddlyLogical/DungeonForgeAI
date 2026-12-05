# The DungeonForge framework

DungeonForge is a human–AI framework for creating, playtesting, and publishing D&D adventures. The GM sets the creative direction and approves what goes to the table. Each AI advisor has a defined brief, a deliverable, and a review standard. One model can fill several roles in separate passes.

## Roles and handoffs

| Role | What it gets | What it delivers | Who reviews it |
| --- | --- | --- | --- |
| Adventure director (you) | A seed, a party, and a session goal | The premise, tone, constraints, and creative decisions | You approve the direction before and after playtesting |
| Story designer | The approved premise and constraints | A story arc, NPC motives, and choices with consequences | Story critic and adventure director |
| Encounter and rules advisor | The story arc, party level and size, and target play time | Encounters, clue paths, stat references, and proportionate rewards | Player critic and adventure director |
| Story critic and editor | The draft and its original brief | Specific findings and targeted revisions for coherence, pacing, and agency | Adventure director and player critic |
| Player critic | The current adventure and information revealed through play | Simulated routes, player decisions, and points where play stalls or depends on GM improvisation | Story editor and adventure director |
| Art director and illustrator | Approved story, cast descriptions, visual references, and spoiler boundaries | A visual direction, a cover that captures the adventure, consistent NPC and creature portraits, scene illustrations, and captions | Adventure director approves the art direction and character likenesses. Publishing advisor checks legibility and spoiler-safe placement. |
| Publishing advisor | Approved GM and player copy, art, and sound | Export checks for readable pages, correct links, playable cues, and an intact package | Adventure director |

Treat each advisor as a specialist. Give it concrete checks against its brief. Simulated players make decisions from what the GM reveals, including when a check fails or a clue is missed. Record simulated findings separately from feedback at a live table.

## Example from The Veil of Forgotten Names

In the opening scene, the players can follow tracks to the Cursed Guardian or investigate carvings on the courtyard route. An early replay showed a contradiction the GM would have to resolve at the table. The Guardian asked “Who sent you?” even though its stat sheet said it could not speak. The revision makes the question audible in the heroes’ minds and gives the GM distinct instructions for a bargain, a fight, or a bypass.

The next replay checked what happened to the gate clue on each path. A bargain earns the seal, a fight leaves it in the Guardian’s pouch, and the bypass gives the party a scratched route while alerting Aldric. The publishing pass put the Guardian’s portrait and key stats in the encounter, linked its full sheet, checked the PDF and offline runner, and rebuilt the adventure ZIP.

## Finish and publish

Run the critic on the current result, fix significant findings, regenerate affected files, and replay the changed decisions. Repeat until a fresh pass finds no significant issues or the automated review budget is reached. Verify the final files and report any unresolved findings. See the [required finishing pass](../AGENTS.md#required-finishing-pass).

The desktop app already runs several of these passes through a staged generation pipeline. The reference adventure demonstrates additional publishing steps performed in a separate workspace. See the [architecture](architecture.md) for the implemented pipeline and the [roadmap](roadmap.md#public-release-goal) for the work toward built-in runner and ZIP export.
