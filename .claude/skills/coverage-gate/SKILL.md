---
name: coverage-gate
description: Check changed C# executable lines against Cobertura coverage, requiring 80% per file.
allowed-tools: Read, Grep, Glob, Bash
argument-hint: "[base-ref]"
---

# Coverage Gate

Run `bash .claude/skills/coverage-gate/scripts/coverage-gate.sh [base-ref]` (defaults to `develop`). The gate checks changed executable lines in `ReversiWpf/Model/**/*.cs`. Screen `*.xaml.cs` files cannot be tested and are outside the gate. Every changed file needs 80% line coverage. No in-scope changes or no changed executable lines pass without running tests. Missing base or no tracked target files exits 2; test or coverage failures exit 1.

Changed lines include committed, staged, unstaged, and untracked changes relative to the merge base. Coverage comes from `coverage.cobertura.xml` produced by `scripts/test.sh`.
