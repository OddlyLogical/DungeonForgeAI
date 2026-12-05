# Development roadmap

## Where to resume

- **Last verified app build (December 4, 2026).** `dotnet build` succeeded with no warnings or errors. All 64 tests passed with `dotnet test --filter 'Category!=Live'`. The desktop header and README identify DungeonForge as a collaborative D&D adventure studio.
- **Reference adventure.** *The Veil of Forgotten Names* is a separately maintained example of the intended GM PDF, offline runner, and adventure ZIP. For a reproducible checkout example, use the bundled monastery seeds and publication assets in `samples/`.
- **Next milestone.** Make the first-adventure workflow reproducible from a clean Windows checkout. Use the bundled monastery sample to exercise setup, generation, review, and export. Use the reference adventure as the example for what a finished package should contain.

## Public release goal

Someone who finds DungeonForge on GitHub should be able to run the Windows app, enter an adventure idea and party details, review the draft, and export a package they can use at the table. The release should work with repository files and documented dependencies.

1. **First run.** Verify the README on a clean Windows install. Ship a Windows download that starts without requiring the .NET SDK. Include a bundled sample so users can try the workflow before configuring an AI provider.
2. **Create and publish.** Guide users through entering a seed, selecting a provider and model, reviewing the adventure, and exporting it. Bring HTML runner and ZIP export into the app. Package the GM PDF, player handout, and runner together, including artwork and audio when supplied.
3. **GitHub release.** Add a project license after the maintainer chooses one, document credits and redistribution permissions for bundled assets, and run non-live checks on Windows in CI. Verify that the release download and its sample work outside the development workspace.

| Milestone | Current scope | Remaining |
| --- | --- | --- |
| 1 · Hardware and AI feasibility | Environment inspection, .NET solution, hardware probe, AI contracts, registry, deterministic mock, Ollama and compatible adapters, model discovery, trusted v1 plugin loader and sample | Complete capability profiles, Windows credential storage, live compatible validation, memory admission and unload |
| 2 · Agent proof of concept | Seed interpretation, competing concepts and critiques, selection, storyline, editorial critique and revision, continuity review, durable artifacts and progress | Entity-level story bible, unresolved-seed editing, manual selection, iterative quality comparisons |
| 3 · Desktop | WPF vertical-slice shell, seed entry, local model discovery, live previews, library, pause and resume | Full studio navigation, saved provider profiles, rich artifact editors, seed matrix, telemetry and model lab |
| 4 · Complete narrative engine | Linked chapters, encounter design, deduction checks, 5e encounter mechanics and two-route AI playtests | Dedicated world, character, quest and puzzle agents, persistent entity story bible, branching quest graph and chapter approvals |
| 5 · Cartography | Deterministic SkiaSharp site schematics, public-route validation, GM and player PNG/SVG/PDF maps | AI-authored map specifications, scaled layouts, terrain, rooms, doors and multilevel geometry |
| 6 · Artwork | Optional local ComfyUI cover and encounter art with cached package assets | Artwork gallery, reference images, configurable workflows and shared model scheduling |
| 7 · Publishing | GM and player PDFs, rules attribution, structured package JSON, embedded and standalone WAVs | Markdown, HTML, and ZIP export, procedural map integration and broader player materials |

