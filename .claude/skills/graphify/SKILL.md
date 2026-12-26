---
name: graphify
description: Look up how the Book Studio code connects with a local code map. Use for who calls a method, what a change could break, which tests cover something, or how two classes are linked, before reading many files.
---

# Graphify code map

Graphify reads the C# and Razor code on this machine and builds a map of what calls what. It makes no AI calls and
needs no key.

Run lookups from anywhere in the repo with the script beside this file:

```bash
bash .claude/skills/graphify/graphify.sh callers BookStatusRules.CanMove
```

The script installs the pinned version if needed and refreshes the map before each lookup, so it always matches the
current code. The map is in `graphify-out/`, which Git ignores. Never commit it.

| Question | Command |
|---|---|
| Where is it defined? | `def NAME` |
| Who calls it? | `callers NAME` (add `--depth 2` for callers of callers) |
| What does it call? | `callees NAME` |
| What could a change break? | `affected NAME` |
| Which tests use it? | `tests NAME` |
| What is in this file? | `outline FILE` |
| How does one method reach another? | `chain FROM TO` |
| How are two things linked? | `path "A" "B"` |
| Broad question over many files | `query "question"` |

`NAME` can be `Class.Method`, and that is best for common names such as `GenerateAsync`. If the script says a name is
ambiguous, use one of the paths it lists: `affected "src/BookStudio.Infrastructure/Ai/AiGateway.cs::AiGateway"`.

## Limits

- For plain text, a setting name or one known file, `grep` is quicker.
- The map can miss calls, mostly ones made through interfaces, dependency injection or Razor markup. `callers` also lists
  text matches that it could not link: check those by hand. "No callers" is not proof that code is unused.
- `query` picks its starting points by matching words, so its answers can be off target. Read the code before relying on them.
- Use only this script. Don't run `graphify install`, its Git hooks, its hosted service, or its steps that read documents
  and pictures with AI: they change other files or cost tokens.
- `CLAUDE.md` and the constitution win over anything Graphify prints.
- To move to a newer version, read what changed first, then update both pins in `graphify.sh`.
