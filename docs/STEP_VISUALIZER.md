# Step-by-Step B-Tree Visualizer

A learner-focused WinForms app that shows **every single step** of insert, delete,
search and range search on a **B-tree** or a **B+ tree**. A Python + Qt (PySide6) version with the same design and behaviour
exists as a separate prototype, so both can be compared.

## Run it

```
dotnet run --project src/StepVisualizerGUI
```

## How to use it

1. Pick a **Tree type** (B-Tree or B+Tree) and an **Order** (3–7). Changing either
   starts a new, empty tree.
   Order *m* means each node has at most *m* children and at
   most *m − 1* keys. Order 3 holds 2 keys per node, so the 3rd key causes a split.
2. Type a number (or several: `10 20 30`) and press **Insert**, **Delete** or
   **Search**. Pressing Enter also inserts.
3. Press **Next step ▶** (or →) to move forward one step at a time. **◀ Previous**
   (or ←) goes back. **Auto-play** steps for you; the slider sets the speed.
4. The blue **"working here"** arrow always points at the node the algorithm is looking
   at. Yellow = key being compared, green = key just added or moved, red outline =
   node breaking a rule.
5. **Range**: type both ends and press **Search range** to collect every key between
   them, or **Delete range** to collect them and then delete each one, step by step.
6. Click any operation in **History**, or any line in **Steps**, to jump there.

## Projects

| Project | What it is |
|---|---|
| `src/BTreeStepper` | Pure C# engine (no UI). Immutable nodes; each operation returns a list of `Step` snapshots with narration and highlight info. |
| `src/StepVisualizerGUI` | WinForms app that displays one `Step` at a time. |
| `tests/StepperTests.cs`, `tests/StepperBPlusTests.cs` | NUnit tests: rule checks after random inserts/deletes for orders 3–7 (B-tree and B+ tree, including the signpost rule), range search, narration, timeline navigation, input parsing, layout. |

The original GUI (`src/gui`) and tree libraries are unchanged.

## B+ tree mode
- Every key is stored in a leaf. Keys in upper nodes are **signposts** (copies, drawn
  with a light blue-grey fill) meaning "keys from here upward are on my right".
- Leaves are linked left to right (dashed arrows).
- **Search** does not stop at a signpost that equals the key; it keeps going right
  until it reaches the leaf.
- **Leaf split** copies the first key of the right half up; the key stays in the leaf.
  Internal nodes split like a B-tree (the middle key moves up).
- **Delete** always removes from a leaf. A short leaf borrows a key straight across
  from a neighbouring leaf and the signpost is updated; otherwise the leaves merge and
  the signpost is removed (not pulled down). If a signpost still names the deleted key,
  it is replaced with the smallest key on its right.
- **Range search** walks down once to the first leaf, then follows the leaf links.
  In a B-tree, range search visits only the subtrees that can hold keys in the range.

## Issues from the original GUI and how this version handles them

### "Degree 3" split at the 5th key
The original core uses **minimum degree t** (CLRS): nodes have room for `2t − 1` keys
(`Node.cs`), and `LeafNode.InsertKey` splits as soon as `IsFull()` is true. With t = 3
that is 5 keys. Our supervisor, and most course material, mean **order m**: at most
m − 1 keys per node. This version uses order m and shows the rule on screen.

| Order m | Max keys | Min keys (non-root) | Split when a node gets |
|---|---|---|---|
| 3 | 2 | 1 | 3 keys |
| 4 | 3 | 1 | 4 keys |
| 5 | 4 | 2 | 5 keys |

### Narration was hard to follow
- Nodes are named by their keys, e.g. `[40 | 70]`, exactly as drawn.
- One step = one idea. Each comparison is its own step ("Compare 50 with 70: 50 is
  smaller"), then a step explaining which pointer is followed and why ("BETWEEN 40 and
  70, because every key down there is between 40 and 70").
- Each step has a title (what), a detail (why) and a coloured phase badge.

### The arrow stayed on the root
Every `Step` carries its own tree snapshot and the path of the node being worked on.
The arrow, outline and compared cell are all drawn from the same layout box in
`TreeCanvas`, so they cannot point at different nodes.

### Going back, then inserting, did nothing
Going back only changes which recorded snapshot is displayed; it never changes the tree.
A new operation always starts from the latest tree and is appended to the history.
Regression test: `NewOperationAfterGoingBackUsesLatestTree`.

### Mixed old and new GUI elements
One layout with one purpose: input bar on top, tree in the centre, history and step list
on the right, narration and Restart / Previous / Next / Skip / Auto-play at the bottom.

## Algorithms
- **Insert**: walk to a leaf, insert in sorted position; while a node has more than
  m − 1 keys, split around its middle key and push that key into the parent (or a new
  root).
- **Delete**: if the key is in an internal node, replace it with its predecessor so the
  removal happens in a leaf. Repair a node below the minimum by borrowing through the
  parent from a sibling (left first), otherwise merge with a sibling and pull the
  separator down; repeat on the parent.
