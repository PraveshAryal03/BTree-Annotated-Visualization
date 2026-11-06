# Design notes

These notes cover the problems found in the earlier C# version, and how this
version handles each one.

## 1. "Degree 3" split at the 5th key

The old C# code used **minimum degree t** (the CLRS textbook definition):

```csharp
// Node.cs
protected int[] _Keys = new int[2 * degree - 1];   // t = 3 → room for 5 keys
public bool IsFull() => _NumKeys == 2 * _Degree - 1;  // full at 5
// LeafNode.InsertKey: insert first, then  if (IsFull()) return Split(...)
```

So choosing "3" built a tree whose nodes split when they reached **5** keys.
Most course material and visualizers (and our supervisor) use **order m**
(the Knuth definition): *m* is the maximum number of **children**, so a node
holds at most *m − 1* keys. With order 3 a node holds 2 keys and the 3rd key
causes a split.

This project uses **order m** everywhere and says so on screen:

| Order m | Max keys | Min keys (non-root) | Split when a node gets |
|---------|----------|---------------------|------------------------|
| 3       | 2        | 1                   | 3 keys                 |
| 4       | 3        | 1                   | 4 keys                 |
| 5       | 4        | 2                   | 5 keys                 |

Tests: `test_order_3_splits_on_the_third_key`, `test_order_5_splits_on_the_fifth_key`.

## 2. Narration that was hard to follow

- Narration talked about "nodes" in ways that were hard to match to the
  drawing. Now nodes are named by their keys, e.g. `[40 | 70]`, which is
  exactly what is drawn.
- One step = one idea. Every comparison is its own step ("Compare 50 with
  70: 50 is smaller"), followed by a step that explains which pointer is
  followed and why ("BETWEEN 40 and 70, because every key down there is
  between 40 and 70").
- Each step has a short **title** (what) and a **detail** (why), plus a
  coloured phase badge (COMPARE, MOVE DOWN, SPLIT, BORROW, MERGE…).

## 3. The arrow stayed on the root

In the old GUI the node highlight moved but the arrow stayed on the root.
Here there is no separate arrow state at all: every `Step`
carries its own tree snapshot **and** the path of the node being worked on.
The arrow, the outline and the compared cell are all drawn from the same
layout box in `tree_view.py`, so they cannot point at different nodes.

## 4. Going back, then inserting, did nothing

Steps are immutable snapshots stored in a `Timeline`. Going back only
changes which snapshot is displayed; it never changes the tree. A new
operation always starts from the latest tree and is appended to the
history, then the view jumps to its first step.
Regression tests: `test_new_operation_after_going_back_uses_latest_tree`,
`test_insert_after_going_back_works`.

## 5. Mixed old/new GUI elements

The new UI has one purpose: step through operations. Top row: order, value,
Insert/Delete/Search/Clear. Centre: the tree. Right: history and the step
list. Bottom: narration and Restart / Previous / Next / Skip to end /
Auto-play.

## Algorithms used

- **Insert**: walk down to a leaf, insert in sorted position, then while a
  node has more than *m − 1* keys, split it around its middle key and push
  that key into the parent (a new root if needed).
- **Delete**: if the key is in an internal node, replace it with its
  predecessor (right-most key of the left subtree) so the removal happens in
  a leaf. Repair any node below the minimum by borrowing from a sibling
  through the parent (left sibling first), otherwise merge with a sibling and
  pull the separator down, then repeat on the parent.
