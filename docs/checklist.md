# Development checklist

- [x] Inspect installed tools, Windows hardware, repository directory, available disk, and local AI services.
- [x] Preserve existing repositories and establish an independent DungeonForge repository.
- [x] Add .NET 10 solution, production provider adapters, SQLite migration, and editable versioned prompts.
- [x] Implement story generation through competing concepts, scoring, editorial revision, and continuity review.
- [x] Persist intermediate outputs and run metadata.
- [x] Add desktop seed entry, local provider discovery, previews, and checkpoint recovery controls.
- [x] Test invalid JSON repair, dependency ordering, concept rejection, checkpoint recovery, local endpoint restrictions, per-agent model selection, and compatible streaming.
- [x] Verify desktop window startup, SQLite creation, and clean close.
- [x] Load a hash-approved sample plugin and reject mismatched hashes and SDK versions.
- [x] Check exclusion violations in nested narrative independently of the model reviewer.
- [ ] Complete all milestone 1 and 2 scope listed in the roadmap.
- [ ] Complete the full module acceptance workflow with maps, optional artwork, rules validation and split publishing.

## Live check

The monastery seed set completed all 12 initial stages with the installed qwen3:8b model over the native Ollama adapter. The revision contains four chapter outlines, two endings, and five seed evidence entries. The deterministic exclusion check passed. Manual review identified an unresolved continuity issue involving the necromancer's fate after the reliquary is destroyed. Current AI review scores are advisory.

The same 12-stage check passed through Ollama's local OpenAI-compatible endpoint. These two live runs preceded the custom challenge controls. Automated tests verify challenge bounds, older database defaults, and forwarding the stored range to agents before and after resuming.
