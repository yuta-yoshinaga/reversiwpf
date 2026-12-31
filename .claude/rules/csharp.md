---
paths: ["**/*.cs"]
---
# C# Development Rules

- Preserve existing tabs, spaces, byte order marks, and line endings. Do not reformat legacy files as a whole.
- Run `bash scripts/lint.sh` and `bash scripts/test.sh` after C# changes.
- Add or update xUnit tests with implementation changes. Keep tests deterministic; do not depend on reset randomness or CPU move selection.
- `ReversiConst` is visible to tests because the Model is compiled directly into the test assembly. Write expected values directly in tests instead of referencing constants.
- Add each new `ReversiWpf/Model/*.cs` file to the old-style `Compile` items in `ReversiWpf/ReversiWpf.csproj`; the test project includes Model files by glob.
- Model code compiles for both .NET Framework 4.6.1 and `net10.0`. Use C# 7.3 syntax only because the `net461` side uses LangVersion 7.3. Use APIs available in both and do not depend on `System.Windows` UI types.
- Do not edit `*.Designer.cs` or `*.resx` by hand; Visual Studio designers generate them.
- Run the changed-line coverage gate for C# changes.
