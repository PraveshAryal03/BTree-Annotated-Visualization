# Director Design Document

> **Historical record.** This report describes the project on 8 October 2026,
> when it was still the C# / WinForms version. That code has since been
> replaced by the Python + Qt visualizer in `visualizer/`, so names like
> `Form1.cs` and `StepDescriptions.cs` no longer exist on `main`. It is kept
> as written. For the current design see `docs/Architecture_Diagrams.md` and
> `docs/BTreeAlgorithm_Desc.md`.

**Project:** Detailed Annotated B-Tree, B+Tree and B\*Tree Animations
**Course:** CS 4488, Fall 2026 — Idaho State University
**Team:** Team 3 · **Director:** Saurav Bhusal
**Report date:** 8 October 2026
**Period covered:** 18 September – 8 October 2026
**Revision:** 2 (supersedes the 17 September edition)

---

## 1. Purpose

Design document accompanying the bi-weekly code snapshot. It records the state
of the system, the design decisions behind it, what has been verified, and what
remains. Revision 2 also responds to the instructor's feedback on revision 1,
which is addressed first because it changed what this period produced.

---

## 2. Response to instructor feedback

The feedback on the first Director report was:

> This was a solid initial director report. Note there are various variations
> of the B+tree and b\*tree, in particular under what circumstances nodes are
> split and combined and whether 1 node is split into 2 or if 2 nodes are split
> into three or whether 2 nodes are combined into 1 or 3 into 2. Those details
> need to be explained to the user and ideally visualized.

Taken as two requirements: **be explicit about which variant we implement**, and
**explain that variant to the student on screen**. Three pieces of work follow
from it.

### 2.1 A written specification of the variants

`docs/BStarTree_Design.md` (new) states, for each structure, exactly when nodes
split and combine and in what shape:

| | **B-tree** | **B+Tree** | **B\*Tree** |
|---|---|---|---|
| Min occupancy (non-root) | ~1/2 | ~1/2 | **~2/3** |
| First response to overflow | Split immediately | Split immediately | **Redistribute into a sibling** |
| Split shape | **1 → 2** | **1 → 2** | **2 → 3** (1 → 2 at the root only) |
| Key promoted on split | Median **moves** up | Leaf: **copied** up; internal: **moves** up | Separators **copied** up at leaf level |
| Merge shape | **2 → 1** | **2 → 1** | **3 → 2** |
| A key can appear twice | No | **Yes** | **Yes** |

The document also explains *why* the shapes differ — a B\*Tree cannot merge two
nodes into one because each is already about two-thirds full, so the result
would overflow; and the root is the one place a B\*Tree still splits 1 → 2,
because it has no sibling to redistribute into.

### 2.2 A correctness defect the feedback exposed

Checking the existing narration against the instructor's point found a real
bug. Every insertion and search description was written for the B-tree, but the
GUI runs the same descriptions in B+Tree mode. A student working in B+Tree mode
was told that a split "lifts the median out" — which is wrong for a B+Tree leaf,
where the separator is **copied** upward and the key **stays in the leaf**.

That is precisely the duplicated-key behaviour step 4 of the brief asks us to
explain, and we were actively teaching the opposite of it.

All insertion and search descriptions now branch on the active structure and,
where it matters, on whether the node is a leaf. They explain:

- a B+Tree leaf split copies the separator up, so the same key exists in two
  places at once; an internal split moves the median, as a B-tree does
- a B+Tree search cannot stop at a match in an internal node, because records
  live only in leaves
- range scans follow leaf sibling links in a B+Tree, but must walk up and down
  through parents in a B-tree

The split description also names the variant in use — one-into-two with a
promoted median — and notes that a B\*Tree would first try redistribution and
then split two full nodes into three.

### 2.3 Visualization requirements

Section 7 of `docs/BStarTree_Design.md` specifies what must be *shown*, not just
said. The requirement we consider most important:

> Redistribution must look different from a split. A split creates a node; a
> redistribution does not. If redistribution looks like a split, the single most
> important difference in the structure has not been communicated.

Also specified: showing all three result nodes of a 2 → 3 split together, a
per-node occupancy indicator so "two-thirds full" is visible rather than merely
asserted, and drawing the leaf-level sibling chain.

**Honest status:** 2.1 and 2.2 are delivered. 2.3 is specified but not built,
because the B\*Tree core does not exist yet.

---

## 3. Status against the brief

| Step | Requirement | Status |
|---|---|---|
| 1 | B-Tree insertion | **Complete** |
| 2 | B-Tree search | **Complete** |
| 3 | B-Tree deletion | **Complete** this period |
| 4 | B+Tree insertion, search, deletion | **Partial** — deletion narration covers B+Tree; insertion and search now branch correctly; leaf-link drawing outstanding |
| 5 | B\*Tree | **Designed, not implemented** |

---

## 4. Annotation coverage

The project's real progress measure: which algorithmic events carry a written
explanation.

| Operation | Narrated | Note |
|---|---|---|
| Insertion | **7 / 7** | |
| Search | **6 / 6** | |
| Deletion | **13 / 13** | Completed this period |
| Other (`UpdateKeyValues`, `NodeDeleted`) | **2 / 2** | |
| **Total** | **28 / 28** | Every status the GUI handles |

Two gaps named in revision 1 are closed. `NodeStatus.Delete` previously had no
case in the GUI switch at all — deletion never announced that it had begun — and
`NodeDeleted` removed a node from the drawing with no explanation. Both now
narrate.

---

## 5. Architecture change this period

Revision 1 recorded a risk: all narration lived inside one `switch` statement in
a ~1,450-line `Form1.cs` that three people edit, and deletion, B+Tree and
B\*Tree work would multiply it.

That is resolved. Narration now lives in **`src/gui/StepDescriptions.cs`**, a
static class with one method per status. `Form1.ProcessFeedback` holds no
narration text at all — it updates the drawn model and asks `StepDescriptions`
for the words. The longest line in `Form1.cs` dropped from 455 characters to
193.

```
Tree cores  --NodeStatus-->  BufferBlock  --one per Step press-->  Form1
                                                                     |
                                      ProcessFeedback ---------------+
                                        |                   |
                                        v                   v
                              StepDescriptions        GUITree + connector
                              (all narration)         (NodeBounds -> arrow)
```

The practical benefit showed up immediately: the B+Tree correctness fix in §2.2
was a change to one file, and three developers can now add annotation text
without editing the same lines.

Updated class and sequence diagrams are in `docs/Architecture_Diagrams.md`,
written as Mermaid so they diff in version control and render on GitHub.

---

## 6. Verification

| Check | Result |
|---|---|
| Tree cores build | Pass — 0 warnings |
| GUI compiles | Pass — 0 errors (2 pre-existing warnings) |
| Fast test subset | Pass — 54 / 54 in ~140 ms |
| Full suite (previous measurement) | Pass — 67 / 67 in 21m 48s |
| `ThreadTests` revived | Pass — 3 fixtures, status-ordering DFA |
| **GUI observed running on Windows** | **Pass — resolved this period** |

### 6.1 The open risk from revision 1 is closed

Revision 1 stated plainly that nobody had watched the visualization run. On
17 September the Producer ran it on Windows, inserted a key, and confirmed the
tree renders, the narration displays, and the connector points at the correct
node.

That pass found four defects, which is exactly why it mattered:

1. Internal node IDs (e.g. "leaf 639252750414334555") appear in student-facing text
2. A false "Key 0 placed into leaf" message at startup, before any insertion
3. Missing space after sentence-ending periods
4. The window title still reads "Form1"

**Defect 1 is the serious one.** A 19-digit internal identifier in a sentence
meant to teach an algorithm is noise, and it appears in most descriptions. It is
assigned to the Producer for the next period; the refactor in §5 means the fix
is now confined to one file.

### 6.2 BenchMarkTests: triaged, found broken

`BenchMarkTests` was recorded in revision 1 as dormant. It is worse than that —
**it deadlocks.** `Setup()` builds the tree over an output buffer with
`BoundedCapacity = 20` and seeds 1,000,000 keys, but starts the consumer that
drains the buffer only *after* the seeding loop. The tree blocks on a full
buffer and never returns. Because it happens in `[SetUp]`, it affects every test
in the fixture regardless of the configured size — which is why the previous
team had to comment out the fixture attributes and not merely the test cases.

Verified by enabling the smallest configuration (degree 3, 1,000 keys): it did
not complete.

The file is kept rather than deleted, because its node-count column is the
measurement that will show a B\*Tree keeps nodes fuller than a B-tree. The
diagnosis, a warning against re-enabling it as-is, and what a fix requires are
recorded in the file header and in `docs/DEVELOPMENT.md`.

---

## 7. Risks

| # | Risk | Impact | Mitigation |
|---|---|---|---|
| 1 | B\*Tree core does not exist; step 5 entirely unbuilt | High | Design complete; implementation must start now to fit the schedule |
| 2 | Node IDs in student-facing text undermine the teaching goal | Medium | Assigned to Producer; now a single-file fix |
| 3 | `chkBTreeTrue` checkbox cannot express three tree modes, and its name says "B-tree" while checking it selects B+Tree | Medium | Replace with a three-way selector *before* B\*Tree work, as an isolated change |
| 4 | B+Tree leaf sibling links are not drawn | Medium | Required by step 4; the structure is already modelled |
| 5 | `BenchMarkTests` deadlocks | Low | Documented and disabled; 4–6 hours to fix when needed |
| 6 | Three feature branches unmerged at report time | Low | Merge order recorded in §9 |
| 7 | Repository hosted under a personal account | Low | Instructor access scheduled |

Risk 2 from revision 1 — narration concentrated in one unmaintainable switch —
is closed.

---

## 8. Remaining work

**Next period**

1. Replace the two-way tree checkbox with a three-way selector (blocks B\*Tree)
2. Fix the four defects from the Windows pass, node IDs first
3. Draw B+Tree leaf sibling links and narrate the duplicated-key point (step 4)
4. Begin the B\*Tree core: node rules and redistribution before splitting

**Following period**

5. B\*Tree 2 → 3 split and 3 → 2 merge, with narration per §6 of the design
6. Occupancy indicator on each node, so "two-thirds full" is visible
7. Step history: Previous and Restart controls
8. Step counter and pending key in the description header

**Opportunistic**

9. Fix `BenchMarkTests` and produce the B-tree vs B\*Tree occupancy comparison

---

## 9. Contributions and integration

| Member | Contribution this period |
|---|---|
| Pravesh Aryal | Deletion narration for B-Tree and B+Tree (`StepDescriptions.cs`, 16 methods); revived `ThreadTests` with a status-ordering DFA; Windows visual verification pass and defect report |
| Himanshu Jha | Search narration (previous period); GitHub issues for search and deletion |
| Saurav Bhusal | Migrated insertion and search narration into `StepDescriptions` and fixed the B+Tree correctness defect; `NodeDeleted` narration completing 28/28 coverage; B\*Tree design document; updated architecture diagrams; `BenchMarkTests` triage; this document |

**Integration state at report time.** `main` holds everything through
pull request #5. Three branches are outstanding and should merge in this order,
because each builds on the previous:

1. `Pravesh_dev` — deletion narration, creates `StepDescriptions.cs`
2. `Saurav_dev_oct` — this period's Director work, based on `Pravesh_dev`
3. `Pravesh_dev_tests` — `ThreadTests` revival, independent of the other two

---

## 10. Document map

| Document | Contents |
|---|---|
| `docs/Director_Design_Document.md` | This document |
| `docs/BStarTree_Design.md` | B\*Tree specification; variant comparison; narration and visualization requirements |
| `docs/Architecture_Diagrams.md` | Class and sequence diagrams for the annotation components |
| `docs/DEVELOPMENT.md` | Build, test and CI instructions; dormant test files |
| `docs/BTreeAlgorithm_Desc.md` | Inherited description of the B-tree implementation |
| `Diagrams/` | UML set for the Python design; the inherited C# PDFs are in `Diagrams/archive-csharp/` |
