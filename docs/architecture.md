# Architecture

`AI.Contracts` defines provider, model discovery, capability, inference, embedding, and image contracts. `AI.Http` translates those contracts to native Ollama and OpenAI-compatible HTTP APIs. `Core` defines adventure documents and the storage boundary. `Orchestration` manages a sequential task graph and external versioned agent prompts. `Persistence` implements the storage boundary using SQLite. `Desktop` composes these services with dependency injection and binds the WPF view to a view model. The CLI exercises the same production runner.

## Checkpoints

Each completed stage is an immutable row for that adventure and task. Individual calls carry correlation IDs and persist attempt outcomes, reported token counts, and duration. Successful checkpoints retain the exact prompt and request context. An exclusive file lease prevents two app instances from advancing the same adventure simultaneously and releases when a process exits. Running and failed tasks can be attempted again after interruption. An interruption between provider completion and checkpoint commit may repeat an inference. The current migration is transactionally applied via SQLite user_version.

The current story bible is a set of immutable structured artifacts, including seed interpretations, competing concepts, reviews, world facts, characters, chapter outlines, and evidence. It supplies the graph with explicit stage dependencies. Entity-level versioning, selective retrieval and summarization, and targeted regeneration are planned.

## Model output and quality

Each agent returns the corresponding JSON shape. The runner checks required properties, types, allowed seed categories, exact seed references, and other stage-specific invariants before checkpointing. Short seed references in prompts round-trip to stable IDs. Direct single-word exclusions receive a deterministic literal check in narrative sections, while exclusion evidence remains visible as evidence. It attempts bounded repair for malformed responses. Concept selection filters out rejected concepts and orders passing candidates by critic score. The story and revision are separate artifacts. Continuity and creative quality reviews are subjective model judgments. Structural validation does not independently prove that a seed was meaningfully incorporated.

## Inference boundaries

The entry points allow loopback endpoints, with HTTP redirects and proxy use disabled for built-in adapters. Ollama discovery lists local model artifacts and filters known cloud descriptors. A local compatible endpoint is a user-selected trust boundary and can implement forwarding itself. Use a locally hosted server that you control and configure for offline inference. The app sends only one generation request at a time within each process. Local memory is reported separately from model size. The current scheduler does not enforce a live memory cap or unload models.

Provider selection is stored with the adventure. Model overrides can be supplied through the core model per agent prompt key. Explicit hash-approved plugins load through the versioned provider SDK. Remote credentials, spending caps, fallback, and manual model capability settings are future work.
