# Director Design Document

**Project:** Detailed Annotated B-Tree, B+Tree and B\*Tree Animations
**Course:** CS 4488, Fall 2026 — Idaho State University
**Team:** Team 3
**Director:** Saurav Bhusal
**Snapshot date:** 17 September 2026
**Snapshot commit:** `8a5e3b0` on `main`

---

## 1. Purpose of this document

This is the design document accompanying the bi-weekly code snapshot
(`code.zip`). It records what the system is, how it is built, what has been
delivered so far, what has been verified, and what remains.

It is written to be read alongside the source. Where it describes behaviour, the
relevant file and class are named so a reader can go check the claim.

---

## 2. Project overview

### 2.1 The objective

The project brief asks for step-by-step, user-controlled animations of B-Tree,
B+Tree and B\*Tree **insertion**, **search** and **deletion**. Each step must be
paired with an extensive written description, and a line must connect that
description to the node or nodes being changed. The stated goal is that a
CS 4412/5512 student could learn the algorithm well enough to implement it.

The brief sets out five steps:

| Step | Requirement | Status |
|------|-------------|--------|
| 1 | B-Tree insertion: step button, description, connector line, explain balance | **Substantially complete** |
| 2 | B-Tree search: same treatment | **Substantially complete** |
| 3 | B-Tree deletion: same treatment | **Not started** |
| 4 | B+Tree insertion/search/deletion, leaf vs non-leaf, duplicated keys | **Not started** |
| 5 | B\*Tree, same as step 4 | **Not started — no code exists** |

### 2.2 What was inherited

This project extends a codebase from a previous CS 4488 team. The inherited
system already provided:

- A working **B-Tree core** (`src/BTree-Visualization`) — insert, delete,
  search, range search and range delete.
- A working **B+Tree core** (`src/BPlusTree-Visualization`) — insert, delete
  and search.
- A **WinForms GUI** (`src/gui`) that renders the tree, with a speed slider, a
  play/pause control and an existing **Step** button.
- An **NUnit test suite** of 67 tests.
- Design diagrams (class, sequence, use case, DFA) under `Diagrams/`, and an
  algorithm description in `docs/BTreeAlgorithm_Desc.md`.

### 2.3 The key architectural inheritance

The single most important fact about this project is that **the previous team
already built the mechanism an annotated animation needs.**

The tree algorithms do not run silently and then hand back a result. As they
execute, they publish a stream of `NodeStatus` events describing each individual
move — descending into a node, inserting a key, overflowing, splitting,
promoting a median, creating a new root. These are documented in
`src/BTree-Visualization/Program.cs`.

That stream is the animation. Our work is therefore mostly **narrating an event
stream that already exists**, rather than instrumenting the algorithms from
scratch. This is why steps 1 and 2 moved quickly, and it is the reason the
remaining steps are tractable within the semester.

---

## 3. System architecture

### 3.1 Layers

```
┌──────────────────────────────────────────────────────────────┐
│  Tree cores          src/BTree-Visualization                 │
│                      src/BPlusTree-Visualization             │
│  Pure algorithms. No UI dependency. net8.0, cross-platform.  │
│  Emit NodeStatus events as they execute.                     │
└────────────────────────────┬─────────────────────────────────┘
                             │  BufferBlock<(NodeStatus, id, keys, …)>
                             │  (System.Threading.Tasks.Dataflow)
                             ▼
┌──────────────────────────────────────────────────────────────┐
│  Consumer            Form1.ConsumeOneOutput()                │
│  Takes exactly ONE event per Step click. This is what makes  │
│  the animation user-controlled.                              │
└────────────────────────────┬─────────────────────────────────┘
                             ▼
┌──────────────────────────────────────────────────────────────┐
│  Interpreter         Form1.ProcessFeedback()                 │
│  switch on NodeStatus →                                      │
│    • update the GUINode model (nodeDictionary)               │
│    • mark the node(s) highlighted                            │
│    • SetStepDescription(...)  ← the written explanation      │
└────────────────────────────┬─────────────────────────────────┘
                             ▼
┌──────────────────────────────────────────────────────────────┐
│  Render              Form1.panel1_Paint()                    │
│    • GUITree.DrawTree() draws nodes, recording each node's   │
│      on-screen rectangle into GUITree.NodeBounds             │
│    • DrawStepConnector() draws the line from the description │
│      panel to the highlighted node(s)                        │
└──────────────────────────────────────────────────────────────┘
```

### 3.2 Why the separation matters

The tree cores have **no reference to the GUI**. They target plain `net8.0` and
run on any platform; only `src/gui` is Windows-specific. This means the
algorithms can be unit-tested and run headless on any developer machine and in
CI, independent of the visualization.

### 3.3 Walkthrough: one insertion step

When a user types a key and presses **Insert**, then repeatedly presses **Step**:

1. A `TreeCommand.Insert` goes into the input buffer.
2. `BTree.Insert()` begins executing on a background task and emits
   `NodeStatus.Insert`, then one `ISearching` per node it descends through, then
   `Inserted` when the key lands in a leaf. If the leaf overflows it emits
   `Split`, two `SplitResult` events, and either `SplitInsert` (median absorbed
   by an existing parent) or `NewRoot` followed by `Shift` events.
3. Each press of **Step** dequeues exactly one of those events.
4. `ProcessFeedback` updates the drawn model, highlights the node the event
   concerns, and writes a plain-language explanation into the description panel.
5. The panel repaints, and a dashed connector is drawn from the description
   panel to the highlighted node.

The result is that the user advances through the algorithm one move at a time,
reading what each move does and seeing which node it applies to.

---

## 4. Component design

| Component | File(s) | Responsibility |
|-----------|---------|----------------|
| `BTree<T>` | `src/BTree-Visualization/Tree.cs` | B-Tree operations; emits `NodeStatus` events |
| `Node`, `LeafNode`, `NonLeafNode` | `src/BTree-Visualization/` | Node structure, split/merge/redistribute logic |
| `NodeStatus` | `src/BTree-Visualization/Program.cs` | The event vocabulary — effectively the annotation API |
| `BPlusTree<T>` and nodes | `src/BPlusTree-Visualization/` | B+Tree operations |
| `Form1` | `src/gui/Form1.cs` | Event consumption, narration, layout, connector rendering |
| `GUINode` | `src/gui/GUINode.cs` | One drawn node: keys, geometry, highlight state |
| `GUITree` | `src/gui/GUITree.cs` | Tree layout and drawing; records `NodeBounds` |
| `RJButton`, `PopupForm` | `src/gui/` | Inherited custom control and info dialog |

### 4.1 Visual encoding

Node outline colour carries meaning:

| Colour | Meaning |
|--------|---------|
| Slate blue | Internal (non-leaf) node |
| Green | Leaf node |
| Red | Node the current step is acting on |
| Blue | Node matched by a search |

Leaf/non-leaf differentiation is therefore already present, which is a partial
head start on step 4 of the brief.

---

## 5. Design decisions

Recorded with rationale, because these are the decisions a reader is most likely
to question.

### 5.1 Narrate the existing event stream rather than re-instrument

**Decision:** Attach descriptions inside the existing `ProcessFeedback` switch.

**Rationale:** The events already mark exactly the boundaries a student needs to
see. Re-instrumenting the algorithms would duplicate that work and risk the
animation drifting out of step with the real code. The granularity of the
annotation is bounded by the granularity of the event stream, which so far has
proven fine enough.

### 5.2 One event per Step press

**Decision:** `ConsumeOneOutput()` dequeues a single event per click.

**Rationale:** The brief requires user control over each move up and down the
tree. Consuming one event per press maps a press directly onto one algorithmic
move, rather than onto an arbitrary time slice.

### 5.3 Record node rectangles during drawing

**Decision:** `GUITree.DrawTree()` writes each node's on-screen rectangle into a
`NodeBounds` dictionary, cleared each frame.

**Rationale:** The connector must point at a node's actual screen position,
which is only known during layout. Recording it as a side effect of drawing
keeps a single source of truth and avoids recomputing the layout separately.

### 5.4 Aim the connector along the line of sight

**Decision:** `EdgePointToward()` attaches the arrow where the line from the
node's centre toward the description panel crosses the node's border.

**Rationale:** The original implementation always attached to the node's right
edge, which pointed sideways at nodes above or below the panel. Using the
sight-line crossing means the arrow points *at* the node from any direction.
The geometry was verified against node positions to the right, left, above,
below and diagonal to the origin, plus the degenerate case where the origin
coincides with the node centre.

### 5.5 Verify the Windows build in CI

**Decision:** CI builds the full solution on a Windows runner on every push.

**Rationale:** `src/gui` targets `net8.0-windows`. Not every team member
develops on Windows, so without CI there was no reliable way to confirm the GUI
still compiled before a snapshot was submitted — which is a Director
responsibility under the team charter.

### 5.6 Split the test suite

**Decision:** Fast tests run on every push; the full suite runs nightly and on
demand.

**Rationale:** Measurement showed the full suite takes **21 minutes 48 seconds**,
and that almost all of it comes from 13 tests (`RangeTests`, two fixtures of
10,000 keys each, plus `BPlusStressTests`). The remaining **54 tests complete in
139 milliseconds**. Running the fast set per push gives near-instant feedback;
the slow set still runs, just not in the edit-compile cycle.

---

## 6. Annotation coverage

This is the project's real progress measure: which algorithmic events currently
carry a written explanation. Measured against `main` at commit `8a5e3b0`.

### 6.1 Insertion — complete (7 of 7)

| Event | Narrated | What the description explains |
|-------|:--------:|-------------------------------|
| `Insert` | ✅ | Insertion starts at the root and descends to a leaf |
| `ISearching` | ✅ | Comparing the key to pick a child pointer |
| `Inserted` | ✅ | Key placed in sorted position in the leaf |
| `Split` | ✅ | Overflow breaks the `2t−1` invariant; why we split |
| `SplitResult` | ✅ | Lower half retained; new sibling takes the upper half |
| `SplitInsert` | ✅ | Median rises into the parent; may cascade |
| `NewRoot` | ✅ | Growing a new root is the only way height increases |

### 6.2 Search — complete (6 of 6)

| Event | Narrated |
|-------|:--------:|
| `Search`, `SearchRange`, `SSearching`, `Found`, `FoundRange`, `FoundRangeComplete` | ✅ |

### 6.3 Deletion — the main gap (1 of 12)

| Event | Narrated | Note |
|-------|:--------:|------|
| `Shift` | ✅ | Added incidentally for root-split re-parenting |
| `DSearching` | ❌ | Descending to find the key |
| `Deleted` | ❌ | Key removed from a node |
| `UnderFlow` | ❌ | Node dropped below `t−1` keys |
| `Merge`, `MergeParent`, `MergeRoot` | ❌ | Combining nodes; root collapse |
| `Forfeit` | ❌ | Borrowing from a sibling |
| `Restoration`, `DeleteRange`, `DeletedRange` | ❌ | Range deletion and repair |
| `FSearching` | ❌ | Search during forfeit |
| `Delete` | ❌ | **No case exists in the GUI switch at all** |

Two further statuses, `UpdateKeyValues` and `NodeDeleted`, are handled but not
narrated. `Rebalanced` has no GUI case.

**Overall: 14 of 27 handled statuses carry a description.**

Deletion is the largest single piece of remaining work, and the hardest —
it has more distinct states than insertion and search combined, because a
deletion can under-flow, borrow, merge and collapse the root.

---

## 7. Verification

### 7.1 What has been verified

| Check | Result |
|-------|--------|
| Tree core builds | Succeeds, 0 warnings |
| Full test suite | **67 / 67 passing** (21m 48s) |
| Fast test subset | **54 / 54 passing** (139 ms) |
| GUI compiles | Succeeds, 0 errors (2 pre-existing nullability warnings) |
| Connector geometry | Verified against 7 positional cases including the degenerate case |
| Branch integration | All three members' work merged into `main` without conflict |

### 7.2 What has NOT been verified

**The visualization has not been observed running.** The GUI targets
`net8.0-windows` and cannot execute on macOS, which is the Director's
development machine. Every change to date — the insertion narration, the search
narration and the connector — has been verified by compiler and unit tests only.

This is stated plainly because it is the most significant open risk in the
project. Compiling is not the same as rendering correctly, and a demonstration
is what the client will judge.

**Required action:** a full visual pass on a Windows machine before the next
client meeting.

### 7.3 Continuous integration

Two workflows in `.github/workflows/`:

- **`build.yml`** — per push and pull request. Builds the whole solution
  including the GUI on `windows-latest`; runs the fast test subset on
  `ubuntu-latest`.
- **`full-tests.yml`** — the complete suite, nightly and on demand. Should be
  triggered manually before each snapshot upload.

---

## 8. Building and running

Full instructions are in `docs/DEVELOPMENT.md`. In brief:

```bash
# Whole solution (Windows)
dotnet build BTree-Visualization.sln

# Tree cores only (any OS)
dotnet build src/BTree-Visualization/BTree-Visualization.csproj

# Fast tests
dotnet test tests/tests.csproj \
  --filter "FullyQualifiedName!~RangeTests&FullyQualifiedName!~BPlusStressTests"
```

On macOS or Linux the GUI can be **compile-checked**, though not run:

```bash
dotnet build "src/gui/B+TreeVisualizationGUI.csproj" -p:EnableWindowsTargeting=true
```

`global.json` pins the SDK floor to 8.0 with roll-forward, so newer SDKs work.

---

## 9. Risks and open issues

| # | Risk | Impact | Mitigation |
|---|------|--------|------------|
| 1 | GUI never visually verified | High — a broken demo is a failed client meeting | Windows pass before next client meeting |
| 2 | `Form1.cs` is a ~1,450-line class; all narration lives in one switch | High — three developers edit the same block; will worsen with deletion, B+Tree and B\*Tree | Extract a `StepNarrator` type before deletion narration is written |
| 3 | B\*Tree does not exist | High — step 5 is entirely unstarted | Assign an owner and produce a design before week 11 |
| 4 | `BenchMarkTests` and `ThreadTests` have their `[TestFixture]` attributes commented out | Medium — ~830 lines of dormant tests, including threading coverage of the event pipeline the animation depends on | Triage; do not re-enable blind (`BenchMarkTests` uses 1,000,000 keys) |
| 5 | `Form1.Designer.cs` has been hand-edited; `btnNext` is initialized twice | Low — confusing, and the visual designer may reshuffle it | Agree whether the description panel is designer- or code-managed |
| 6 | Repository is hosted under a personal account | Low/administrative | Ensure all members and the instructor have access |

---

## 10. Remaining work

### Immediate

1. **Visual verification pass on Windows** — highest priority.
2. **Extract `StepNarrator`** from `Form1.ProcessFeedback`, mapping
   `(tree type, NodeStatus, event data)` to description text. Doing this *before*
   deletion narration avoids refactoring roughly twice the volume later.
3. **Deletion narration** (step 3) — the 11 outstanding statuses, plus adding a
   GUI case for `NodeStatus.Delete`.

### Near term

4. **Step history** — a *Previous* and *Restart* control. The brief emphasises
   user control, and the ability to step backwards is what makes the
   visualization genuinely teachable. Requires recording GUI state per step.
5. **Step counter and pending key** in the description header, e.g.
   "Step 4 of 11 — inserting 42".

### Later

6. **B+Tree annotation** (step 4). The core already works and leaves are already
   drawn distinctly; what is missing is the leaf-level sibling chain and
   narration explaining why a key appears in two places.
7. **B\*Tree** (step 5). Nothing exists. Requires two-thirds-full nodes,
   redistribution before splitting, and split-into-three.

---

## 11. Team contributions this period

| Member | Contribution |
|--------|--------------|
| Pravesh Aryal | Step-through annotation panel and insertion narration; connector line and `NodeBounds` groundwork; solution file tracking |
| Himanshu Jha | Search narration across all six search statuses; GitHub issues for search and deletion annotation |
| Saurav Bhusal | CI workflows and Windows build verification; SDK pinning; development guide; connector targeting rewrite; this document |

All work is integrated into `main` through reviewed pull requests (#3, #4, #5).

---

## 12. Repository layout

```
BTree-Visualization.sln
global.json                      SDK floor
.github/workflows/               CI: build.yml, full-tests.yml
src/
  BTree-Visualization/           B-Tree core (net8.0)
  BPlusTree-Visualization/       B+Tree core (net8.0)
  gui/                           WinForms GUI (net8.0-windows)
tests/                           NUnit suite, 67 tests
docs/
  Director_Design_Document.md    this document
  DEVELOPMENT.md                 build/test/CI guide
  BTreeAlgorithm_Desc.md         inherited algorithm description
Diagrams/                        inherited class/sequence/use-case/DFA diagrams
```
