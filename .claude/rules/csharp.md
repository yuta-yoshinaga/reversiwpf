---
paths: ["**/*.cs"]
---
# C# Development Rules

- Preserve existing tabs, spaces, byte order marks, and line endings. Do not reformat legacy files as a whole.
- Run `bash scripts/lint.sh` and `bash scripts/test.sh` after C# changes.
- Add or update xUnit tests with implementation changes. Keep tests deterministic; do not depend on reset randomness or CPU move selection.
- `ReversiConst` is visible to tests because the Model is compiled directly into the test assembly. Write expected values directly in tests instead of referencing constants.
- The SDK-style app project includes C# files automatically; the test project links Model files by glob.
- Model code targets `net10.0` in the test project and must not depend on `System.Windows` UI types.
- Do not edit `*.Designer.cs` or `*.resx` by hand; Visual Studio designers generate them.
- Run the changed-line coverage gate for C# changes.
