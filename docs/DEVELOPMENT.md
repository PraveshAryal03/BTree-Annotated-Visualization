# Development Guide

How to build, test and verify this project. Written for the CS 4488 team
extending the inherited B-Tree / B+Tree visualization.

## Prerequisites

- .NET SDK 8.0 or newer. `global.json` pins the minimum to 8.0 but rolls
  forward, so a newer SDK (10.x) also works.
- **Running the GUI requires Windows.** See "Working on macOS or Linux" below.

## Projects

| Path | Target | Notes |
|------|--------|-------|
| `src/BTree-Visualization` | `net8.0` | B-Tree core. Cross-platform. |
| `src/BPlusTree-Visualization` | `net8.0` | B+Tree core. Cross-platform. |
| `src/gui` | `net8.0-windows` | WinForms GUI. **Windows only to run.** |
| `tests` | `net8.0` | NUnit suite. Cross-platform. |

## Building

Whole solution (Windows):

```
dotnet build BTree-Visualization.sln
```

Just the tree cores (any OS):

```
dotnet build src/BTree-Visualization/BTree-Visualization.csproj
dotnet build src/BPlusTree-Visualization/BPlusTree-Visualization.csproj
```

## Testing

The full suite is 67 tests and takes roughly **22 minutes**. Almost all of that
comes from just 13 tests: `RangeTests` (two fixtures of 10,000 keys each) and
`BPlusStressTests`. The other 54 tests finish in well under a second, so most of
the time you want the fast subset, which is what CI runs on every push:

```
dotnet test tests/tests.csproj \
  --filter "FullyQualifiedName!~RangeTests&FullyQualifiedName!~BPlusStressTests"
```

Measured: 54 passed in 139 ms, versus 67 passed in 21m 48s for the full run.

Full suite, when you need it (before a snapshot upload, for example):

```
dotnet test tests/tests.csproj
```

### Dormant test files

`BenchMarkTests` (`tests/ScientificMethod.cs`) has its `[TestFixture]`
attributes commented out and contributes no tests. It is **not merely dormant:
it deadlocks**. `Setup()` builds the tree over an output buffer with
`BoundedCapacity = 20` and seeds 1,000,000 keys, but only starts the consumer
that drains that buffer *after* the seeding loop — so the tree blocks on a full
buffer and never returns. Because this happens in `[SetUp]`, it affects every
test in the fixture regardless of `[TestCase]` size.

**Do not re-enable those attributes without fixing that first** — the suite will
hang rather than fail. The file is kept because its node-count column is the
measurement needed to compare B-tree against B*Tree occupancy. The header
comment in the file records the diagnosis and what a fix requires.

`ThreadTests` (`tests/ThreadTest.cs`) had a similar problem and was reworked
successfully; see that file for the pattern.

## Working on macOS or Linux

The GUI targets `net8.0-windows`, so by default the SDK refuses to build it off
Windows with error `NETSDK1100`. You can still **compile-check** it — which is
enough to catch broken `Form1.cs` edits before they reach CI — by enabling
Windows targeting:

```
dotnet build "src/gui/B+TreeVisualizationGUI.csproj" -p:EnableWindowsTargeting=true
```

This downloads the Windows Desktop reference assemblies and compiles the code.
It does **not** let you run the application; WinForms needs a real Windows host.
To actually launch and demo the visualization you need Windows (a lab machine, a
VM, or Parallels).

## Continuous integration

Two workflows in `.github/workflows`:

- **`build.yml`** — runs on every push and PR.
  - `build` builds the whole solution, including the WinForms GUI, on a
    Windows runner. This is how we verify the GUI still compiles, since not
    everyone on the team is on Windows.
  - `fast-tests` runs the fast test subset on Linux.
- **`full-tests.yml`** — the complete ~22 minute suite. Runs nightly, and can be
  triggered by hand from the Actions tab. Run it manually before uploading a
  bi-weekly snapshot.

## Branching

Per `CODING_STANDARDS.md`, use meaningful branch names. Current working
branches are per-developer (`Sauravdev`, `Himanshu_dev`) with `main` as the
integration branch.

> **Heads up:** all annotation work lands in `src/gui/Form1.cs`, in the same
> `ProcessFeedback` switch statement. Insertion, search and deletion cases are
> owned by different people, so pull from `main` often and push small commits to
> keep conflicts manageable.
