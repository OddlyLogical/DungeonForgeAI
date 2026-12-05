# DUNGEONFORGE AI
## Complete Development Specification

### 1. Project objective

Build DungeonForge AI, a Windows desktop application that autonomously generates complete, original, playable, illustrated Dungeons & Dragons-compatible adventure modules.

The application should operate as an automated adventure publishing studio using specialized AI agents that collaborate, critique, revise and validate their work.

Primary objectives:

- Generate compelling overarching storylines.
- Generate interconnected chapters, quests and encounters.
- Generate believable characters with motivations and relationships.
- Generate procedural dungeon, regional and world maps.
- Generate original artwork.
- Support user-provided creative seeds.
- Support interchangeable local and remote AI providers.
- Provide real-time generation progress.
- Produce professional printable adventure modules.

Prioritize quality, originality, narrative coherence and playability over generation speed.

Generation may take several minutes or several hours. Overnight generation is acceptable.

Local operation must not require paid APIs, subscriptions or cloud services after dependencies and models have been installed.

### 2. Development environment

Use:

- C#
- .NET 10 or an installed supported SDK
- WPF
- MVVM architecture
- SQLite
- JSON
- SkiaSharp
- Dependency injection
- Asynchronous programming
- Cancellation tokens
- Structured logging
- Git
- Automated unit and integration tests

Use an appropriately licensed PDF generation library.

Keep business logic independent of the user interface, persistence implementation and AI vendors.

Before implementation:

- Inspect the existing repository.
- Inspect installed SDKs.
- Detect available hardware.
- Detect installed AI services.
- Identify existing dependencies.
- Preserve existing work.

Create AGENTS.md, README.md, architecture documentation, implementation roadmap and development checklist.

Do not install large models, incur charges or modify system-wide settings without approval.

### 3. Hardware detection

Do not assume specific hardware specifications.

Automatically detect and display:

- CPU model
- CPU cores and threads
- Installed system RAM
- Available system RAM
- GPU model
- Dedicated GPU memory
- Available GPU memory where supported
- Available disk space
- Ollama availability
- Installed Ollama models
- ComfyUI availability

Support memory-constrained systems where practical, including computers with 8 GB system RAM.

Recommend AI models and context-window configurations based on detected hardware.

Report unavailable hardware metrics as unknown.

Implement a shared resource manager to prevent simultaneous workloads from exhausting system memory.

### 4. Universal AI provider architecture

The application must be completely AI-provider independent.

No agent or orchestration logic should directly depend on Ollama, OpenAI, Anthropic or any other vendor.

Create the following interfaces:

- IAiProvider
- IAiProviderFactory
- IAiProviderRegistry
- IAiModelDiscovery
- IAiCapabilityProvider
- IAiConnectionValidator
- IAiResourceManager
- IAiUsageTracker
- IEmbeddingProvider
- IImageGenerationProvider

Design adapters for:

- Ollama
- OpenAI
- Anthropic Claude
- Google Gemini
- Azure OpenAI
- LM Studio
- llama.cpp
- OpenRouter
- Hugging Face
- OpenAI-compatible endpoints
- Custom HTTP endpoints
- Future AI providers

Implement Ollama and OpenAI-compatible adapters first.

Providers must expose supported APIs or compatible adapters. Do not automate consumer chat websites or assume arbitrary services are compatible.

### 5. Normalized AI communication

Create provider-independent request and response contracts.

Request properties:

- ProviderId
- ModelId
- SystemPrompt
- Messages
- Temperature
- MaxOutputTokens
- ContextBudget
- TopP
- Seed
- StopSequences
- StructuredOutputSchema
- ToolDefinitions
- StreamingEnabled
- Timeout
- CorrelationId

Response properties:

- Content
- StructuredOutput
- ToolCalls
- FinishReason
- InputTokens
- OutputTokens
- Duration
- EstimatedCost
- ProviderMetadata
- ValidationErrors

Support streaming, cancellation, retries, timeouts and structured JSON responses.

Validate all structured AI output.

Use bounded repair attempts for malformed responses.

Explicitly report unsupported model parameters.

### 6. AI provider configuration

Allow users to configure multiple AI providers and multiple instances of the same provider.

Configuration properties:

- Unique identifier
- Display name
- Provider type
- Base URL
- Authentication method
- Credential reference
- Default model
- Available models
- Enabled status
- Timeout
- Retry policy
- Rate limits
- Maximum concurrency
- Local or remote classification
- Custom HTTP headers
- Cost configuration

Store credentials securely using Windows-protected credential storage.

Never store API keys in plaintext configuration files, logs or source control.

Provide connection testing and automatic model discovery where supported.

### 7. AI capability discovery

Maintain capability profiles for each model.

Capabilities include:

- Text generation
- Streaming
- Structured JSON
- JSON schema enforcement
- Tool calling
- Vision
- Image generation
- Embeddings
- Maximum context size
- Sampling controls
- Reasoning controls
- Local execution
- Model unloading
- Usage reporting

Discover capabilities automatically where possible.

Allow manual configuration where discovery is unavailable.

Adapt agent execution strategies to the selected model's capabilities.

### 8. Agent-specific model assignments

Allow every agent to use a different provider and model.

Example:

- Story Architect: Claude
- Creative Director: GPT
- World Builder: Llama
- Character Designer: Qwen
- Story Critic: Gemini
- Continuity Manager: Gemma
- Illustrator: Stable Diffusion

Support global defaults and individual overrides.

Allow configurable temperature, context budget, output length, timeout, revision limits and fallback providers.

Persist assignments with each adventure.

Support reusable profiles:

- Completely Offline
- Maximum Quality
- Hybrid
- Budget
- Experimental

Never automatically switch from local AI to remote or paid AI without explicit authorization.

Offline mode must block remote requests, including fallback requests.

### 9. Provider plugin architecture

Create a versioned provider SDK.

Allow third-party developers to implement provider adapters as independent .NET class libraries.

Plugins should declare:

- Plugin identifier
- Version
- Compatible SDK version
- Supported capabilities
- Configuration schema
- Provider factory

Discover explicitly trusted plugins from a configurable directory.

Require approval before loading third-party assemblies.

Document that in-process plugins execute with application privileges and are not sandboxed.

Provide a sample plugin and development documentation.

Adding a compatible provider should not require rebuilding the core application.

Also implement a configurable generic HTTP provider supporting request templates, authentication, response mappings and supported streaming formats.

### 10. Creative Seed Studio

Implement a comprehensive creative seed system.

Users must be able to provide words, phrases, sentences, concepts or detailed premises that influence adventure generation.

Examples:

- Evil necromancer
- Haunted monastery
- Forgotten civilization
- Betrayal
- Underground kingdom
- Memory-consuming artifact
- Immortal children
- A village where nobody can die
- A benevolent dragon protecting humanity
- The villain must initially appear trustworthy
- No dragons

Creative seeds must influence the entire adventure, not simply appear as keywords in generated text.

Support:

- Single seeds
- Multiple seeds
- Unrelated concepts
- Detailed narrative premises
- Mandatory requirements
- Optional inspiration
- Negative constraints
- Locked seeds
- Random generation without seeds
- Reusable seed collections
- JSON import and export

### 11. Creative seed data model

Create a CreativeSeed entity containing:

- Id
- Text
- Category
- Priority
- InfluenceWeight
- IsMandatory
- IsNegative
- IsLocked
- Source
- CreatedDate
- ModifiedDate
- Interpretation
- RelatedSeedIds
- Status
- IntegrationEvidence

Categories:

- Character
- Villain
- Creature
- Location
- Environment
- Object
- Artifact
- Event
- Theme
- Mood
- Conflict
- PlotTwist
- GameMechanic
- NarrativeConstraint
- GeneralConcept

Influence levels:

1. Inspiration
2. Minor influence
3. Significant influence
4. Major narrative element
5. Central narrative requirement

Mandatory seeds override influence weight.

Negative seeds represent exclusion constraints.

Locked seeds cannot be modified or removed automatically.

### 12. Seed interpretation

Create a Seed Interpreter agent.

Responsibilities:

- Interpret each seed.
- Automatically categorize seeds.
- Identify literal and metaphorical meanings.
- Identify relationships between seeds.
- Identify contradictions.
- Identify potential clichés.
- Suggest unusual interpretations.
- Suggest complementary ideas.
- Distinguish requirements from inspiration.

Return structured JSON validated against a schema.

Do not silently ignore or alter mandatory requirements.

If requirements conflict, attempt a coherent interpretation. If unresolved, explain the conflict and request clarification.

### 13. Concept synthesis

Generate multiple candidate adventures before developing the full module.

Each candidate should contain:

- Working title
- Central premise
- Primary conflict
- Antagonist
- Antagonist motivation
- Player motivation
- Setting
- Themes
- Central mystery
- Potential plot twists
- Possible endings
- Seed integration explanation
- Originality assessment
- Potential weaknesses

Default candidate counts:

- Quick mode: 1
- Detailed mode: 5
- Masterpiece mode: 10

Allow manual concept selection or automatic selection.

Create a Concept Critic agent to evaluate originality, coherence, seed integration, emotional impact, player agency, mystery, scalability and rules compatibility.

Reject concepts that violate mandatory or negative constraints.

Require written evaluation explanations rather than numerical scores alone.

Allow compatible strengths from multiple candidates to be combined.

### 14. Multi-agent system

Implement a reusable multi-agent orchestration framework.

Agents may share a single underlying AI model.

Each agent must have:

- Unique identity
- Role
- Responsibilities
- Editable system prompt
- Input schema
- Output schema
- Access to relevant shared memory
- Quality objectives
- Execution history
- Retry limits
- Revision limits
- Structured communication with other agents

Execute agents sequentially by default on memory-constrained hardware.

Support parallel execution when resources permit.

### 15. Specialized agents

Implement the following agents:

Creative Director:

Establishes creative vision, themes, tone and objectives.

Seed Interpreter:

Interprets and connects user-provided creative seeds.

Concept Synthesis Agent:

Generates competing adventure concepts.

Concept Critic:

Evaluates and ranks candidate concepts.

Story Architect:

Creates the overarching storyline, central conflict, chapter structure, foreshadowing, plot twists and alternate endings.

World Builder:

Creates geography, history, mythology, cultures, religions and factions.

Character Designer:

Creates believable NPCs with personalities, motivations, secrets, relationships, dialogue and character development.

Quest Designer:

Creates interconnected quests, alternate solutions, objectives and consequences.

Encounter Designer:

Creates combat, exploration and social encounters.

Puzzle Designer:

Creates logically solvable puzzles, riddles, traps and environmental challenges.

Cartographer:

Creates structured map requirements.

Art Director:

Creates consistent visual descriptions and image-generation prompts.

Illustrator:

Communicates with the selected image-generation provider.

Story Critic:

Identifies plot holes, weak writing, clichés, pacing problems and inconsistent motivations.

Continuity Manager:

Validates established facts, timelines, relationships and creative seed compliance.

Rules Validator:

Uses deterministic code and licensed rules data to validate game mechanics.

Editor:

Revises content based on criticism and validation results.

Publisher:

Assembles the finished adventure and supporting materials.

### 16. Agent orchestration

Implement a persistent task graph with dependencies.

Task states:

- Pending
- Running
- Completed
- Failed
- Paused
- Skipped
- AwaitingApproval

Structured agent messages should include:

- TaskId
- ArtifactId
- AgentId
- Finding
- Severity
- Evidence
- RequestedAction

Generation pipeline:

1. Interpret creative seeds.
2. Generate competing adventure concepts.
3. Critique and rank concepts.
4. Select the strongest concept.
5. Establish the overarching storyline.
6. Create world history.
7. Develop factions and characters.
8. Establish chapter structure.
9. Generate interconnected quests.
10. Generate encounters and puzzles.
11. Validate narrative continuity.
12. Critique the storyline.
13. Revise weak sections.
14. Generate procedural maps.
15. Generate artwork.
16. Perform final validation.
17. Publish the adventure.

Allow agents to request revisions from other agents.

Prevent infinite loops using configurable iteration limits.

Stop revision cycles when quality ceases improving or configured limits are reached.

Preserve intermediate results.

Never silently overwrite previously approved content.

### 17. Persistent story bible

Create a centralized persistent story bible using SQLite.

Store:

- Established world facts
- World history
- Characters
- Character relationships
- Character motivations
- Factions
- Locations
- Geography
- Timeline
- Secrets
- Quest dependencies
- Unresolved plot threads
- Foreshadowing
- Magical artifacts
- Creative seeds
- Approved seed interpretations
- Narrative constraints
- Approved decisions

Assign stable identifiers to entities.

Maintain version history and provenance.

Agents should retrieve only relevant portions of the story bible rather than sending the entire adventure to the AI.

Implement selective context retrieval and summarization.

Validate proposed changes before committing them.

### 18. Seed Integration Matrix

Track how each creative seed influences:

- Overall storyline
- World history
- Characters
- Factions
- Locations
- Chapters
- Quests
- Encounters
- Maps
- Artwork
- Endings

Require meaningful narrative evidence.

Keyword presence alone does not establish successful integration.

The Story Critic evaluates integration quality.

The Continuity Manager verifies mandatory seeds survive revisions.

Display the integration matrix in the user interface.

### 19. Dynamic seed insertion

Allow users to introduce new creative seeds after generation begins.

Example:

The user adds "secret underground city" after three chapters have been generated.

The system should:

- Analyze affected dependencies.
- Identify affected chapters, quests, characters, maps and artwork.
- Generate a proposed revision plan.
- Request approval before modifying approved content.
- Preserve previous versions.
- Regenerate only affected components where practical.
- Revalidate continuity.

Do not require restarting the entire adventure.

### 20. Adventure configuration

Provide a configuration screen supporting:

- Adventure title
- Automatic title generation
- Creative seeds
- Custom premise
- Fantasy setting
- Party size
- Starting character level
- Ending character level
- Rules edition
- Adventure duration
- Number of chapters
- Difficulty
- Narrative complexity
- Combat emphasis
- Exploration emphasis
- Roleplaying emphasis
- Horror level
- Humor level
- Moral ambiguity
- Originality
- Plot twist frequency
- Number of possible endings
- Map complexity
- Illustration style
- Procedural random seed

Support classic fantasy, dark fantasy, gothic horror, high fantasy, sword and sorcery, mystery and custom settings.

Keep creative seeds separate from numerical procedural seeds.

Include a Surprise Me feature that generates unusual combinations of creative seeds.

Allow users to lock individual seeds and reroll the others.

### 21. Generation modes

Quick Mode:

- One adventure concept
- Limited criticism
- Minimal revisions
- Basic maps
- Optional artwork

Detailed Mode:

- Multiple concepts
- Multiple criticism passes
- Detailed characters and quests
- Complete maps
- Optional artwork

Masterpiece Mode:

- Extensive concept exploration
- Competing storylines
- Multiple revision cycles
- Advanced character development
- Branching narratives
- Foreshadowing
- Complex plot twists
- Comprehensive continuity validation
- Detailed maps
- Original artwork
- Final editorial review

Masterpiece mode may run for several hours.

Do not assume additional AI calls necessarily improve quality.

Track whether revisions improve evaluation results.

### 22. Quality evaluation

Implement structured evaluation rubrics for:

- Originality
- Narrative coherence
- Character depth
- Pacing
- Foreshadowing
- Emotional impact
- Player agency
- Encounter variety
- Quest connectivity
- Seed integration
- Rules compliance
- Map consistency
- Playability

Use separate critic prompts and independent evaluation passes where practical.

Clearly distinguish subjective AI assessments from deterministic validation.

Allow comparison of different revisions.

Preserve previous versions and support rollback.

### 23. Procedural map generation

Implement a deterministic procedural map engine in C# using SkiaSharp.

AI determines map requirements.

C# constructs valid geometry and navigation.

Support:

- World maps
- Regional maps
- Towns
- Villages
- Castles
- Dungeons
- Caverns
- Temples
- Wilderness encounters
- Multi-level structures

Generate:

- Rooms
- Corridors
- Doors
- Secret passages
- Stairs
- Walls
- Terrain
- Rivers
- Water features
- Furniture
- Traps
- Encounter locations
- Treasure locations
- Grid overlays
- Room numbers
- Legends

Validate:

- Room connectivity
- Required room accessibility
- Quest-critical paths
- Entrance and exit locations
- Consistency with narrative descriptions
- Encounter placement
- Multi-level connectivity

Support seeded procedural generation.

Export PNG and SVG.

Generate separate Dungeon Master and player maps.

Player maps must conceal secrets, hidden doors, traps and other DM-only information.

### 24. AI artwork generation

Implement IImageGenerationProvider independently from language-model providers.

Implement optional ComfyUI integration.

Support local Stable Diffusion workflows and compatible remote image-generation APIs.

Generate:

- Adventure cover art
- NPC portraits
- Monster illustrations
- Location illustrations
- Magical items
- Important story scenes
- Chapter illustrations

Maintain reusable visual descriptions for recurring characters.

Support reference images and seeds where available.

Do not promise perfect character consistency across generated images.

Allow configuration of:

- Image model
- Resolution
- Art style
- Inference steps
- Seed
- Workflow

Unload language models before image generation when necessary.

The application must remain fully functional without an image-generation engine.

### 25. Live progress dashboard

The user must be able to observe the generation process in real time.

Display:

- Overall progress percentage
- Current generation phase
- Current active agent
- Current AI provider
- Current AI model
- Individual agent progress
- Completed tasks
- Pending tasks
- Elapsed time
- Estimated remaining time
- Number of AI requests
- Generated token count
- Number of revisions
- Current chapter
- Number of maps generated
- Number of images generated
- CPU utilization
- GPU utilization where available
- RAM utilization
- VRAM utilization where available
- Validation warnings
- Subjective quality scores

Provide a scrolling activity log.

Example events:

- Interpreting creative seeds.
- Generating adventure concept 3 of 10.
- Concept rejected because it violates a mandatory seed.
- Story Architect completed chapter outline.
- Story Critic identified inconsistent villain motivation.
- Editor revised chapter three.
- Continuity validation passed.
- Generating underground temple map.
- Rendering necromancer portrait.

Show structured agent findings and decisions, not hidden model reasoning.

Progress must reflect actual completed work.

Never fabricate percentages, hardware metrics or estimated completion times.

Use indeterminate progress when the remaining workload cannot be estimated.

### 26. Live previews

Display generated artifacts as soon as they become available.

Provide:

- Storyline preview
- Chapter preview
- Character browser
- Quest browser
- Story bible browser
- Map preview
- Artwork gallery
- Agent activity history
- Seed integration matrix
- Revision comparison

Allow users to inspect completed content while generation continues.

Keep the user interface responsive during background processing.

### 27. Pause, resume and crash recovery

Implement durable generation checkpoints.

Allow users to:

- Pause generation
- Resume generation
- Cancel generation
- Close the application
- Restart Windows
- Recover from failed requests
- Recover from application crashes
- Regenerate individual sections
- Manually edit generated content
- Approve individual chapters

Persist task state and outputs transactionally.

Resume from the last successful checkpoint.

Avoid duplicate artifacts and duplicate paid requests where possible.

### 28. D&D rules engine

Use openly licensed System Reference Document content.

Start with one explicitly supported rules edition.

Include required license and attribution notices.

Implement deterministic validation for:

- Dice expressions
- Ability modifiers
- Creature statistics
- Encounter difficulty
- Experience calculations where applicable
- Treasure
- Skill checks
- Challenge ratings
- Party-level compatibility

Do not rely exclusively on AI-generated calculations.

Treat generated mechanics as unverified until validated.

Avoid proprietary adventure text, protected settings and non-licensed game content.

### 29. AI Model Laboratory

Create a dedicated model comparison screen.

Allow users to submit identical prompts to multiple models.

Compare:

- Storytelling quality
- Originality
- Narrative coherence
- Character depth
- Seed integration
- Structured output reliability
- Generation speed
- Memory consumption
- Token usage
- Estimated cost

Support side-by-side comparisons.

Support blind evaluation without revealing model names.

Persist test results.

Allow preferred models to be assigned to specific agents.

### 30. AI resource management

Implement a shared resource manager.

Responsibilities:

- Detect available RAM and VRAM.
- Track active models.
- Queue inference requests.
- Prevent excessive concurrent model loading.
- Unload models where supported.
- Coordinate language and image generation.
- Limit concurrency.
- Prevent workloads from exceeding configured resource limits.

Execute agents sequentially by default.

Allow CPU/GPU hybrid inference where supported by the provider.

Do not require multiple models to be loaded simultaneously.

### 31. AI usage and cost management

Track usage by:

- Adventure
- Provider
- Model
- Agent
- Task
- Revision

Record token usage, duration and estimated cost where available.

Unknown costs must be displayed as unknown rather than zero.

Support configurable spending limits.

Pause paid generation when limits are reached or a safe cost estimate cannot be made.

Never send local project data to remote providers without authorization.

### 32. Adventure publishing

Generate a professional printable adventure module containing:

- Illustrated cover
- Table of contents
- Adventure synopsis
- Dungeon Master background
- Player introduction
- World overview
- Chapter summaries
- Detailed chapters
- Read-aloud text
- Encounters
- NPC descriptions
- Monster statistics
- Maps
- Puzzles
- Puzzle solutions
- Treasure
- Magical items
- Alternate endings
- Appendices
- Licensing and attribution

Support export formats:

- PDF
- Markdown
- HTML
- JSON
- PNG
- SVG
- ZIP adventure package

Separate Dungeon Master-only content from player-facing materials.

Validate export completeness.

Use safe filenames and atomic artifact writes.

### 33. User interface

Create a polished dark fantasy desktop interface.

Visual design:

- Charcoal backgrounds
- Muted gold accents
- Parchment-inspired content previews
- Readable typography
- Professional layout
- Responsive panels

Main navigation:

- Dashboard
- New Adventure
- Adventure Library
- Creative Seed Studio
- Story Bible
- Agent Monitor
- Chapter Editor
- Character Browser
- Quest Browser
- Map Studio
- Artwork Gallery
- Publishing
- AI Provider Manager
- Agent Model Assignment
- AI Model Laboratory
- Hardware Settings

Provide clear status indicators, validation warnings and actionable error messages.

### 34. Reproducibility and provenance

For every generated artifact, record:

- Provider
- Model
- Model version where available
- Agent
- Prompt version
- Generation parameters
- Input context
- Output
- Timestamp
- Revision history
- Dependencies

Do not assume identical prompts and seeds guarantee identical AI-generated results.

Allow regeneration using either the original model configuration or a newly selected model.

### 35. Suggested solution structure

DungeonForgeAI.sln

src/

- DungeonForge.Desktop
- DungeonForge.Core
- DungeonForge.Agents
- DungeonForge.Orchestration
- DungeonForge.AI.Contracts
- DungeonForge.AI.Ollama
- DungeonForge.AI.OpenAICompatible
- DungeonForge.AI.Plugins
- DungeonForge.Persistence
- DungeonForge.Cartography
- DungeonForge.Imaging
- DungeonForge.Rules
- DungeonForge.Publishing

tests/

- DungeonForge.UnitTests
- DungeonForge.IntegrationTests

Additional directories:

- docs
- prompts
- assets
- samples

Store agent prompts in editable, versioned external files.

Use SQLite migrations.

Keep credentials and large generated assets out of Git.

Provide sample configurations without secrets.

### 36. Automated testing

Create deterministic mock AI providers.

Test:

- Provider registration
- Model discovery
- Provider switching
- Agent-specific assignments
- Capability negotiation
- Structured output
- Streaming
- Cancellation
- Invalid JSON
- Retry handling
- Offline enforcement
- Credential protection
- Cost limits
- Plugin compatibility
- Empty seed collections
- Single seeds
- Multiple seeds
- Mandatory seeds
- Negative seeds
- Conflicting seeds
- Locked seeds
- Dynamic seed insertion
- Seed integration tracking
- Dependency analysis
- Checkpoint recovery
- Deterministic map generation
- Map connectivity
- Rules validation
- Secret-free player exports

Make live AI integration tests optional.

### 37. Development milestones

Milestone 1: Hardware and AI feasibility

- Inspect the development environment.
- Create solution structure.
- Implement hardware detection.
- Implement provider SDK.
- Implement provider registry.
- Implement mock provider.
- Implement Ollama adapter.
- Implement OpenAI-compatible adapter.
- Discover installed models.
- Test local inference.

Milestone 2: Agent proof of concept

- Implement creative seed data model.
- Implement Seed Interpreter.
- Implement Concept Synthesis.
- Implement Concept Critic.
- Implement Story Architect.
- Implement Story Critic.
- Implement Editor.
- Implement persistent story bible.
- Implement task orchestration.
- Generate, critique, revise and save a complete overarching storyline.

Milestone 3: Desktop application

- Implement WPF interface.
- Implement Creative Seed Studio.
- Implement AI Provider Manager.
- Implement live progress dashboard.
- Implement live previews.
- Implement pause, resume and recovery.

Milestone 4: Complete narrative engine

- Implement remaining narrative agents.
- Generate interconnected chapters and quests.
- Implement dynamic seed insertion.
- Implement dependency analysis.
- Implement continuity validation.
- Implement rules validation.

Milestone 5: Procedural cartography

- Generate dungeon layouts.
- Validate connectivity.
- Render maps.
- Export player and DM maps.
- Expand to regional and world maps.

Milestone 6: Artwork

- Implement ComfyUI integration.
- Implement artwork workflows.
- Implement character appearance consistency mechanisms.
- Implement resource scheduling.

Milestone 7: Publishing

- Assemble complete adventure modules.
- Generate illustrated PDFs.
- Export player and DM materials.
- Implement adventure packages.
- Complete end-to-end testing.

### 38. End-to-end acceptance test

The user enters the following creative seeds:

- Evil necromancer
- Abandoned monastery
- Memory-consuming artifact
- Betrayal
- No dragons

The application must:

1. Interpret and categorize the seeds.
2. Generate multiple original concepts.
3. Critique and rank the concepts.
4. Select or allow selection of the strongest concept.
5. Generate a coherent overarching storyline.
6. Meaningfully integrate mandatory seeds.
7. Exclude dragons.
8. Develop believable characters.
9. Generate interconnected chapters and quests.
10. Generate encounters and puzzles.
11. Generate valid maps.
12. Generate optional artwork.
13. Critique and revise the adventure.
14. Preserve intermediate results.
15. Display actual live progress.
16. Recover from an interrupted generation.
17. Publish a complete adventure module.
18. Export separate Dungeon Master and player materials.

The same workflow must operate through Ollama and an OpenAI-compatible provider without modifying agent or orchestration code.

A compatible trusted provider plugin must be loadable without rebuilding the core application.

### 39. Instructions to Codex

Treat this document as the master project specification.

Inspect the existing environment before making assumptions.

Implement incrementally.

Begin with Milestones 1 and 2.

Create a functioning vertical slice before implementing the entire application.

The initial vertical slice must:

- Accept creative seeds.
- Connect to an installed AI model.
- Generate competing adventure concepts.
- Evaluate those concepts.
- Generate an overarching storyline.
- Critique the storyline.
- Revise the storyline.
- Persist results.
- Display real generation progress.

Build and test after every significant change.

Use mock providers for deterministic automated tests, but do not substitute mock outputs for functioning production features.

Document important architectural decisions.

Report blockers and known limitations.

Update the development roadmap after each milestone.

Do not claim functionality is complete until its acceptance tests pass.

Keep the AI provider SDK and agent orchestration framework independent of D&D so they can be reused in future applications.

The long-term objective is a complete autonomous AI-powered fantasy adventure publishing studio, capable of producing original, coherent, illustrated and playable adventure modules from a handful of user-provided creative ideas.

Begin implementation.