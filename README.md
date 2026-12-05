# DungeonForge AI

**A collaborative D&D adventure studio.** Build and playtest D&D adventures with AI.

You bring the creative seeds and choose the direction. DungeonForge AI helps develop concepts, draft a storyline and playable chapters, and refine them through critique, continuity checks, and simulated playtests. The Windows desktop app saves completed stages locally so you can resume after an interruption.

The [framework guide](docs/framework.md) explains what each AI advisor does, what you approve, and how an adventure moves from draft through playtest to publication.

## Create your first adventure

1. On Windows, follow [Run the desktop studio](#run-the-desktop-studio) to build the app and connect a model.
2. Load the [sample monastery seeds](samples/monastery-seeds.txt), or enter your own. Set the party size, starting level, and challenge range, then generate.
3. Review the saved chapters in the adventure library. Select the adventure and choose **GM PDF** or **Player PDF**. See [Export to PDF](#export-to-pdf) for illustration and audio options.

The current Windows setup builds from source. The [public release roadmap](docs/roadmap.md#public-release-goal) tracks the download-and-run experience and built-in adventure ZIP export.

This is a developer preview. The project license and bundled asset redistribution review are pending. See the export sections for the sample artwork, map, audio, and rules attribution.

## Run the desktop studio

From PowerShell in the repository root:

```powershell
dotnet restore --locked-mode
dotnet build --no-restore
dotnet run --no-build --project src/DungeonForge.Desktop
```

Start your local inference service. For Ollama, leave the default endpoint, discover locally installed models, and choose a model. For a local OpenAI-compatible server, enter its API root (usually ending in `/v1`). This adapter expects the models and chat-completions endpoints and JSON-schema response support. Some compatible servers implement only a subset of those APIs. See the [Ollama chat API](https://docs.ollama.com/api/chat) and [OpenAI Chat Completions API](https://developers.openai.com/api/reference/resources/chat).

Enter one seed per line. Prefix a required inclusion with `+` and an exclusion with `-`. Natural exclusions such as “No dragons” are also supported. Leave the field empty for an unconstrained adventure. Try [the monastery seed set](samples/monastery-seeds.txt). Choose the lower and upper module challenge on a 0–10 scale, then select a candidate count and generate. Challenge controls the complexity of clues, obstacles, and player choices. Set both sliders to the same number for a fixed challenge. Both values are saved with the adventure. Advanced settings expose the Ollama context window and optional model-specific reasoning effort. The studio shows completed stage counts and saves previews as they become available. Use **Pause** to interrupt work. Use **Resume** on a saved adventure to continue from the last completed checkpoint with its original model settings.

The desktop normally stores adventures under `%LOCALAPPDATA%\DungeonForgeAI`. Set the process variable `DUNGEONFORGE_DB` to use another database, such as a file on D:. The same database can be inspected or resumed with the CLI.

## Command line

```powershell
dotnet run --project src/DungeonForge.Cli -- artifacts/adventures.db models ollama http://127.0.0.1:11434
dotnet run --project src/DungeonForge.Cli -- artifacts/adventures.db start ollama http://127.0.0.1:11434 qwen3:8b 3 samples/monastery-seeds.txt
dotnet run --project src/DungeonForge.Cli -- artifacts/adventures.db list
dotnet run --project src/DungeonForge.Cli -- artifacts/adventures.db resume ADVENTURE_GUID
```

Append two integers after the seed filename to set the lower and upper challenge. The default range is 3–7.

The audit compares the outcomes of chapter choices against the endings. A blocking finding triggers one targeted repair and a fresh audit. The original draft and both audit results stay in the database. If the recheck still finds a conflict, the studio preserves both drafts and stops before chapter generation.

The studio uses 2024 fifth-edition mechanics with a configurable party level (1–20) and size (1–8). Older saves default to four level-3 characters. On the CLI, the same default applies unless you append party level and party size after the two challenge bounds. Every encounter gets a mechanics entry, with checks, saves, hazards, fixed SRD stat blocks where applicable, and a way to continue at a cost after a setback. Combat XP is checked against the party budget independently of puzzle challenge. The current catalog contains five creature profiles. The budget band is guidance and does not account for hazards or how the party approaches the encounter.

The CLI writes progress to stderr and the accepted outline with playableChapters as JSON to stdout. The WPF preview includes read-aloud text, encounter stakes, placed clues, deduction steps, GM solutions, choices, and fallbacks for every chapter. Each chapter provides conditional effects for choices in the preceding chapter, using saved choice IDs. The JSON keeps playableChapter as an alias for its first playable chapter for older consumers. Older saved outlines can resume at the new audit. A fixed challenge of 0 provides a direct disclosure for the GM to read aloud. A fixed challenge of 10 uses four placed clues in a chain of three linked inferences.

## Test

```powershell
dotnet test --filter 'Category!=Live'
$env:DUNGEONFORGE_TEST_MODEL = 'qwen3:8b'
dotnet test --filter 'Category=Live'
```

The optional live test uses an installed local model and may take several minutes. Set `DUNGEONFORGE_TEST_PROVIDER=compatible` and `DUNGEONFORGE_TEST_ENDPOINT` to test an already running compatible service. For an Ollama compatible endpoint using Qwen3, set DUNGEONFORGE_TEST_REASONING to none to match the native adapter default. Output varies by model. See [architecture](docs/architecture.md), [provider SDK](docs/provider-sdk.md), [roadmap](docs/roadmap.md), and [development checklist](docs/checklist.md).

Rules reference: [System Reference Document 5.2.1](https://www.dndbeyond.com/srd) by Wizards of the Coast LLC, under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/legalcode). The app uses condensed creature profiles and exports attribution with the adventure.

## Export to PDF

In the adventure library, select an adventure, then choose **GM PDF** or **Player PDF**. The GM document requires completed chapters and mechanics. Use **Publication extras** to import a cover, GM notes, and approved player copy, for example samples/monastery-publication.json. Player export reads only the public title and the player brief. Without a brief, it creates a title and notes page.

The CLI equivalents are:

    dotnet run --project src/DungeonForge.Cli -- artifacts/adventures.db export ADVENTURE_GUID gm module.pdf samples/monastery-publication.json
    dotnet run --project src/DungeonForge.Cli -- artifacts/adventures.db export ADVENTURE_GUID player handout.pdf samples/monastery-publication.json

PDFsharp and MigraDoc 6.2.4 are used under their [MIT license](https://github.com/empira/PDFsharp/blob/v6.2.4/LICENSE). The GM PDF includes linked contents, boxed read-aloud, stat blocks, and SRD credits. Save options accept a local PNG or JPEG for the cover.

The sample cover is saved at samples/monastery-cover.png. It was generated with Codex ImageGen using this prompt:

> Original fantasy tabletop adventure cover illustration in landscape 3:2 composition. An abandoned hilltop monastery with a massive chipped stone arch and a broken bell tower at dusk, a steep pine forest and bands of fog. Worn stone steps and a single muted amber lantern draw the eye up to the arch. Hand-painted fantasy book illustration, textured brushwork, slate blue and moss-green shadows with small warm copper highlights, restrained gothic atmosphere, strong contrast that prints well. Edge-to-edge scene, no lettering, no logos, no borders, no dragons or people.

Publication extras can assign images to one-based chapter and encounter numbers with the encounterIllustrations array. Encounter art appears in the GM module beside the first creature stat block when present. The player PDF still receives only its approved brief.

The guardian illustration is saved at samples/monastery-guardian.png. It was generated with Codex ImageGen using this prompt:

> Original fantasy adventure encounter illustration, portrait 2:3, designed as a spoiler-free player reveal. On a narrow lower path beside an abandoned stone monastery at dusk, a single translucent human-shaped guardian blocks the way. Its pale, indistinct presence hangs above the wet stone, with no readable insignia, weapon, or revealed weakness. Fresh bootprints in the foreground mud stop abruptly a few paces before it. Fog behind the figure, moss-covered wall along the side, muted copper light from a distant arch, slate-blue and moss-green shadows. Hand-painted fantasy book art with textured brushwork, a clearly readable silhouette and a grounded, eerie mood. Edge-to-edge composition, no words, no numbers, no borders, no logos, no interface elements, no blood.

The sample monastery publication also supplies two separate entrance map assets. Use gameMasterMap for the keyed GM image and player.map for the separately prepared player image. The exporter never derives a player map from an annotated GM image. The sample maps can be rebuilt with samples/build_monastery_maps.py and Pillow.

The monastery sample supplies GM-only encounterRevisions from the Guardian playtest. These add read-aloud and run notes, replace the combat-only resolution, and update the relevant choice, deduction and Chapter 2 carryover. They apply at publication time and leave the saved generation checkpoints intact.

The New Adventure form lists Starting level and Party size under the title. The adventure library shows the saved values. The illustrated sample includes two additional Codex ImageGen assets, which are kept separate from the player handout and can be revealed when appropriate.

samples/monastery-hall-of-echoes.png

> Original landscape 3:2 fantasy adventure illustration and player reveal. A vast abandoned monastery hall with damp flagstones, ribbed stone vaults and thin haze, in the same painted gothic-fantasy world as a misty monastery at dusk. One hooded adventurer holds a warm lantern low by their side. On the old wall, their clearly attached shadow raises its arm in a pose the adventurer is no longer making, subtly lagging behind. The other shadows are ordinary. Painterly textures, slate-blue shadows, muted moss tones, warm copper lantern light. Eerie, clear at small print sizes. Edge to edge, no words, emblems, borders, labels, or gore.

samples/monastery-reliquary.png

> Original portrait 2:3 fantasy adventure illustration and player reveal. Close-up of a single ancient rectangular iron reliquary on a worn dark stone altar in an abandoned monastery. Three distinct simple embossed symbols are visible on its near-facing front, left to right: a broken chain, an old key, and a small crown; all three are separate engravings of similar size and clarity. Dark pitted metal and green patina, candlelight glancing off the edges, cold mist and defocused masonry behind. Entrancing, restrained painterly gothic-fantasy book style, same slate blue and warm copper palette as the monastery cover. Box stays closed, no magical action or explanation shown, no letters, digits, logos, borders, guide markings, or gore.

The sample publication also uses audioCues entries keyed by chapter and encounter. Each gives the GM a trigger and a filename in the Audio folder. The exporter prints these cues in the GM PDF and leaves playback to the GM. For offline use, package the PDF alongside an Audio folder containing the clips. Rebuild the original WAVs with samples/build_monastery_sounds.py and NumPy.

Set embeddedAudioFolder in publication extras to bundle the WAV or MP3 files referenced by audioCues inside the GM PDF. The sample uses samples/audio. Relative directories resolve from the publication JSON. Open the Attachments panel in a compatible PDF reader and open or save the clip named in the encounter cue. Without embeddedAudioFolder, the same cues point to the separate Audio folder. Player exports exclude GM audio.

## Generate an illustrated package

Run local Ollama or the configured compatible text provider. For an illustrated
package, also run ComfyUI at http://127.0.0.1:8188 and set the checkpoint filename in the PowerShell session
before launching DungeonForge:

    $env:DUNGEONFORGE_COMFY_CHECKPOINT = "your-installed-checkpoint.safetensors"

The artwork workflow uses the standard ComfyUI Stable Diffusion checkpoint,
CLIP, KSampler, VAE and Save Image nodes. Use a checkpoint already installed in
ComfyUI that supports these nodes.

In the desktop app, enter the creative seeds, model, party, challenge range and
target duration. Enable **Include ComfyUI artwork** for an illustrated package.
Click **Generate Package**. Select the adventure and use
**Open Package PDF** or **Open Audio** afterward. **Resume Package** reuses the
completed text stages and saved media files after a pause or error. Packages
are stored in the Packages folder beside the desktop adventure database.

From the CLI, after writing your seed prompt to a text file:

    dotnet run --project src/DungeonForge.Cli -- artifacts/adventures.db start-package artifacts/packages 60 ollama http://127.0.0.1:11434 qwen3:8b 1 seeds.txt 3 7 2 3

To continue a saved adventure and build or rebuild its package:

    dotnet run --project src/DungeonForge.Cli -- artifacts/adventures.db package ADVENTURE_ID artifacts/packages

Append **--no-art** to either CLI package command to publish without ComfyUI.

The package contains the GM PDF, the structured module and art briefs, the
images, and the Audio folder. The PDF also carries the PCM WAV files as
attachments. A target of 90 minutes or less generates one chapter with two
or three encounters. The encounter timings in the package are GM estimates.

### Playtest, adjust, and check the package

Package generation simulates two routes per chapter after the mechanics pass.
One explores optional quests and player choices. The other favors a direct
route and tests a missed clue or failed check. The model estimates the time,
identifies friction, proposes up to two encounter-specific GM notes, and
replays the affected decision. The PDF includes the notes and the package's
playtest.json preserves the highlights, estimates, findings, and retest results.
This stage resumes from its saved checkpoint.

For packages made manually in chat, run the same two routes before finalizing.
Use the intended party size, level, and duration. Give players only what their
characters can observe. Fix the specific rule, clue, or pacing problem that
surfaced and replay that moment. Report the highlights, changes, and anything
that still needs a live check. Treat simulation timing as an estimate.

Before delivering a new or revised PDF, render and inspect its pages. Check that
every audio cue refers to the correct file, that every embedded WAV matches its
standalone copy, and that any click-to-play cue has an embedded sound action.
If the intended reader is available, open the final PDF and try the cues there.
Distinguish that playback test from structural PDF validation.

### Chapter story bible

New chapter checkpoints carry structured facts about characters, locations,
factions, artifacts, and the world. The story bible rebuilds from these
accepted SQLite checkpoints on resume and appears as storyBible in the
exported module JSON. Entity and fact IDs are stable for the same names and
properties, with case and whitespace normalized. Conflicting values for an
existing fact trigger the chapter's normal bounded retry and leave earlier
checkpoints intact.

Older chapters still load. They contribute structured facts only if their
checkpoints already contain them. Select **Story Bible** beside the export controls to view accepted facts, their source chapters, and unresolved chapter errors.\
Validation checks structured claims and explicit read-aloud statements about named entities crossing gates at established times.
Other prose-only contradictions and aliases remain limitations.


### Procedural site maps

Packages include a first-chapter schematic in the GM PDF, a separate player
handout, and PNG and SVG maps under Maps. The automatic schematic connects
the first twelve published encounter locations in order and uses neutral
landmark labels on the player copy.

To export a custom layout with public and secret routes:

    dotnet run --project src/DungeonForge.Cli -- - map samples/orchard-site-map.json artifacts/orchard-map

The example includes a public route to the orchard gate and a hidden shortcut.
The renderer validates required landmarks against the public route network.
Hidden landmarks, secret routes, and GM annotations are omitted from player
images and the player PDF. The custom JSON schema currently supports up to
twelve landmarks and renders a schematic rather than a scaled battle map.

### Cast and creature portraits

Illustrated packages save portrait briefs for the cast and distinct named
creatures in art-briefs.json. Each subject reuses a stable image filename and
seed on retry. The GM PDF pairs creature portraits with encounter stat blocks
and puts NPC portraits in the cast section. Stat blocks show all six ability
scores with calculated modifiers whether or not artwork is enabled. The
player handout uses only player-facing publication data.

Check NPC introductions before export. A player should know who a consequential NPC is before a time-sensitive choice depends on them. The GM cast section includes visual descriptions, relevant background, and a portrait per NPC in illustrated packages.

New chapters generate one to four planned treasures or rewards. The GM PDF lists the location, how to obtain each reward, and its practical use. Existing checkpoints keep their original content.

## GM walkthrough

Every GM PDF ends with a linked walkthrough built from the published
chapters. It includes the opening read-aloud, timing guidance, encounter
resolutions and fallbacks, clues and deductions, endings, and saved playtest
tips when available. The appendix uses the same publication revisions as
the main chapters. The player handout has no GM walkthrough.

## Illustration gallery

Illustrated GM exports link from the contents to the Illustration Gallery.
Use **Full-page view** in an illustration's caption to enlarge it. Each
gallery page has a small caption and links back to the source locations.
Repeated image files and byte-identical copies share a gallery page.
The gallery also enlarges the GM map when one is present.

### Player Critic and Editor review

After drafting a module, simulate a route that investigates clues and one
that misses clues or fails checks. Give the simulated players only what
the GM has revealed. Correct consequential issues and replay the affected
decisions. Continue while those replays expose worthwhile changes. The
local package stage asks the model to refine its GM notes in a bounded
review and report larger unresolved changes in playtest.json.
