# DungeonForge AI

The master development specification is in `docs/specification.md`. Start with the acceptance criteria for the current phase in `docs/roadmap.md`.

- Build with the installed .NET 10 SDK. Keep package lock files current when changing dependencies.
- Run `dotnet build` and `dotnet test --filter 'Category!=Live'` after material changes.
- Keep adapter concerns behind the reusable AI contracts. Keep genre and story prompts out of the HTTP adapters.
- Keep secrets, local SQLite files, models, and generated content out of Git.
- Live inference tests use an already installed model and loopback endpoint. Model downloads, paid services, and system-wide changes require explicit approval.
- Preserve completed checkpoints. Log user-visible findings and validation errors without exposing model reasoning.

## Adventure publishing standards

- Introduce each named or consequential NPC in the first scene where the players can meet them. Give the players a name, a visible detail, and enough public background to understand their role before a timer starts or a choice depends on them.
- Include each named or consequential NPC in the GM cast section. Give them a visual description, relevant history, motive, and a short cue for portraying them. Keep secrets in the GM material.
- Include a portrait for every NPC in the GM cast section of a finished illustrated module. Reuse that portrait for repeat appearances. Check the cast list against the scenes before delivery. For an explicitly art-disabled export, retain the full descriptions and portrait briefs.

- Plan treasure before drafting encounters. State where it is, how to earn it, who can use it, and what it does. Include a useful discovery before a later challenge and a proportionate reward for finishing the adventure. Account for rewards when playtesting both routes.

- Scale rewards, combat monsters, and mechanically significant NPCs to the actual party level and size. Check the whole encounter, including numbers, action economy, hazards, allied NPCs, and escape routes. Judge rewards by how they affect later scenes as well as their rarity or coin value. NPCs who fight, interfere, or lend aid should leave the consequential choices and actions to the players.

- When suitable sound effects are available, ship an offline soundboard with the adventure. Label each clip with its scene, page, and trigger. Verify the playable files and include source credits for licensed recordings. Keep cues optional at the table.

- Caption every illustration in a published module. Place the caption directly beneath or beside the image. Use the subject's name for NPC and monster portraits, a location name or short descriptive line for scene art, and a clear title for maps. Keep player-facing captions free of GM-only information.

- Give every named or consequential NPC a GM reference sheet with a captioned portrait, background, and a labeled STR/DEX/CON/INT/WIS/CHA grid with scores and modifiers. Include AC, HP, hit dice, speed, initiative, saves, skills, senses, languages, traits, and actions. Put full monster stats in the same format. At the encounter, point the GM to the sheet and summarize how the character acts in that scene.

- Give every NPC or creature a loot or rewards entry. Distinguish carried gear, recoverable spoils, voluntary gifts, payments, and quest items. Include the source and method of acquisition, offer an appropriate route without combat where it fits, and count each reward once in the party's budget. State when a creature carries nothing of value.

- Establish player and NPC motivations before the first major decision or timed scene. Give the party a concrete reason to act now, a personal or practical stake, and a reason they are the people who can help. Give each consequential NPC a visible goal and a reason for it that can explain their actions. Keep hidden causes in GM material until the adventure reveals them.

- Give each core obstacle a small observable clue and a second hint the GM can reveal if players stall. Put these in the scene as physical details, NPC actions, or short dialogue. Reveal them in stages, and provide a viable next step if the party misses an essential clue.

- Include linked full-page views for published illustrations. Use a small caption and a link back to each source location. Keep GM-only artwork and maps out of player exports.

- Start every GM module and offline GM runner with a short written story overview on page one. Tell the GM what brings the party in, what is really happening, how the story develops, and what consequential choice or stakes the ending presents. Label spoilers and place the overview where it is readable before the reader reaches the contents or first encounter.

- Before delivery, cross-check the character sheets against encounter names, cast entries, clue text, and the GM walkthrough. Include named NPCs introduced only through a clue or flashback. Link encounter summaries directly to the readable full sheets.

- After changing any delivered adventure file (GM PDF, player handout, HTML runner, images, maps, or audio), rebuild the adventure ZIP from the current release files before delivery. Verify archive integrity, compare its entries to the current files, and check that relative links work with the extracted layout.

- In offline GM runners, show a visible Prepare sound indicator on each page with a sound cue. Highlight the matching cue and its play trigger. Leave playback under GM control.

- Mark sound readiness in the GM PDF as well as the HTML runner. Show cue names and the exact trigger in the encounter text where the GM needs them, even if the audio plays in a separate soundboard.

## Required finishing pass

Run this pass after every DungeonForge change and every new or revised GM PDF. Match the depth of the review to the change. For a code change, review the affected behavior through its normal entry point and run the relevant regression checks. For an adventure or export change, review the newly generated deliverables and replay the affected scenes. A fresh module or a story change that affects multiple routes requires at least two simulated routes, including a missed clue or failed attempt. Give simulated players only what the GM has revealed.

1. Run the Player Critic and Editor on the current result. Look for issues that affect player agency, clarity, pacing, balance, consequences, or the GM's ability to run the scene. Check the PDF, runner, and audio together wherever the change crosses those files.
2. Fix significant findings in the source, generator, or code that produced them. Regenerate affected deliverables, rerun the checks, and send the revised result through the critic again. Keep repeating while the critic finds significant, actionable improvements within the approved scope.
3. Finish when a fresh pass finds no significant issues. For automated generation, use a bounded review budget and report unresolved findings if it runs out. Distinguish simulated play and automated checks from live table feedback. After the final revision, rebuild and verify the adventure ZIP against the current release files before delivery.
