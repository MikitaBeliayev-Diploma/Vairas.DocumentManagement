# Vairas.DocumentManagement — code coverage

**Line coverage 88.22 %** (4877/5528 executable lines), branch coverage 77.36 % — threshold 70 % **met**. Generated 2026-12-25.

| Assembly | Line % | Lines | Branch % |
|---|---:|---:|---:|
| Vairas.DocumentManagement | 75.6 | 1865/2467 | 59.82 |
| Vairas.DocumentManagement.Business | 98.94 | 2431/2457 | 93.43 |
| Vairas.DocumentManagement.Domain | 100.0 | 197/197 | 91.94 |
| Vairas.DocumentManagement.Persistence | 94.35 | 384/407 | 88.89 |

## How it was measured

- Tool: coverlet (`XPlat Code Coverage`) driven by `Backend/local/coverage.py`; settings `Vairas.DocumentManagement/coverage.runsettings` (migrations and test assemblies excluded).
- Test projects: `Vairas.DocumentManagement.Business.Tests`, `Vairas.DocumentManagement.Domain.Tests`, `Vairas.DocumentManagement.Tests`; line hits of all test projects of the service are merged (maximum per line), so shared code is never counted twice.
- Filter: `TestCategory!=Broker`. Broker tests need the Service Bus emulator and are executed (and passed) separately by `local/test_all.py`.
- The numbers are measured line coverage, not a statement about functional completeness; acceptance status is tracked in `Verification/ba-traceability.md` of the project workspace.

## Reproduce

```powershell
cd Backend
py -3 local/coverage.py --services Vairas.DocumentManagement --filter "TestCategory!=Broker" --threshold 70
```

## Files

`coverage-summary.json` (machine-readable, per file) and `index.html` (per-file table, lowest coverage first) are in this folder.

## Least covered files

| File | Line % | Lines |
|---|---:|---:|
| `Configuration/Options/OriginValidation.cs` | 0.0 | 0/5 |
| `Rendering/PdfConverter.cs` | 0.0 | 0/83 |
| `Startup/DatabaseCommands.cs` | 0.0 | 0/20 |
| `Startup/DemoFiles.cs` | 0.0 | 0/79 |
| `Startup/DemoSeed.cs` | 0.0 | 0/90 |
| `Vairas.DocumentManagement.Persistence/DataAccess/DocumentDbContextFactory.cs` | 0.0 | 0/10 |
| `Workers/DocumentWorker.cs` | 9.84 | 6/61 |
| `Configuration/Options/DependencyOptionsValidator.cs` | 25.0 | 5/20 |
