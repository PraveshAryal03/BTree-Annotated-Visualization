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

## Why each variant does it this way

The three trees answer the same questions differently: where keys live, what
happens when a node is too full, and what happens when it is too empty. This
section explains each choice and what it costs. It uses **order m**
throughout: at most m children and m − 1 keys per node. The B* tree rules
are specified in full in
[`docs/BStarTree_Design.md`](../../docs/BStarTree_Design.md).

### Why a B+ tree keeps every key in the leaves and links them

In a B-tree a key can be in any node, so a search can stop early, but the
keys are spread over every level. Reading them in order means climbing up
and down the tree: an in-order traversal.

A B+ tree stores every key in a leaf. Upper nodes only hold **signposts**,
copies that say which way to go. That has two consequences:

- **Every search ends in a leaf**, so every search costs the same number of
  steps: the tree's height. A signpost that equals the key does not end the
  search ("equal, but 20 is only a signpost").
- **The leaves hold the whole sorted list**, so linking each leaf to the next
  turns a range search into one walk down to the start of the range, then a
  walk along the leaves. Databases do range scans constantly, which is why
  most of them use B+ trees.

Because upper nodes hold no real keys, they can also be changed without
touching the data. A B+ delete always removes the key from a leaf; it never
needs the B-tree's "swap in the predecessor" step.

### Why a leaf split copies a key up while an internal split moves it

When a B+ **leaf** splits, the first key of the right half is **copied** into
the parent. It must stay in the leaf, because every real key lives in a leaf.
The copy in the parent only means "keys from here upward are on my right".

When an **internal** node splits, its middle key **moves** up, exactly as in a
B-tree. That key is already only a signpost, and the real key is safe in a
leaf, so leaving a copy behind would add nothing.

Order 3, inserting `10 20 30 40 50` into a B+ tree. The last insert does both:

```
before 50:  [20 | 30]{[10] [20] [30 | 40]}
leaf split: [30 | 40 | 50] → [30] [40 | 50], and 40 is COPIED up
            (the parent [20 | 30 | 40] now has 3 keys, too many)
internal split: [20 | 30 | 40] → [20] [40], and 30 MOVES up
after 50:   [30]{[20]{[10] [20]} [40]{[30] [40 | 50]}}
```

40 appears twice (a signpost and a leaf key), but 30 appears only once
above the leaves: in the root, not also in `[20]` or `[40]`.

### Why a B* tree redistributes first, and splits 2→3

A B-tree or B+ tree splits one overfull node into **two half-full** nodes, so
in the worst case nearly half of every node is empty. A B* tree promises
**two-thirds** full instead: every non-root node holds at least
⌈(2m − 1) / 3⌉ − 1 keys. Splitting one node into two can't keep that
promise, because each half would be only about half full. So the B* tree:

1. **Redistributes first.** If a neighbouring sibling has room, keys slide
   across and the parent signpost changes. No node is created and the tree
   does not grow. This is the move a B-tree does not have.
2. **Splits 2→3 when the sibling is full too.** The two full nodes hold
   2m − 1 keys between them (at leaf level). Spread over **three** nodes,
   each gets about (2m − 2) / 3 keys: two-thirds full.

Deletion mirrors this. Merging two two-thirds-full nodes into one would
overflow it, so a B* tree merges **3→2** where a B-tree merges 2→1. It
borrows from a sibling first, as a B-tree does.

### Why the B* root has its own larger limit

The root has no sibling, so it can't redistribute or split 2→3. It splits
1→2, as in a B-tree. If it split as soon as it went over m − 1 keys, the two
halves would be **below** the B* minimum. At order 7, a root with 7 keys would
split 3 + 4, but the minimum is 4.

So the B* root may grow to `root_max_keys = 2 × ⌊(2m − 2) / 3⌋` keys before it
splits, which leaves both halves at the minimum or above. At orders 4, 6
and 7 this is more than m − 1 (4, 6 and 8 keys). In code it is
`Rules(m, TreeKind.BSTAR).root_max_keys`, and the app shows it next to
**Order** (for example, "root up to 4"). See §5 of `docs/BStarTree_Design.md`.

### What each choice costs

| Choice | Benefit | Cost |
|--------|---------|------|
| B+ keeps every key in a leaf | Equal-length searches, simple deletes, range scans along the leaves | Signposts are **extra copies** of keys, so more keys are stored in total. A search can't stop early at an upper node |
| B+ copies keys up | The leaves stay a complete sorted list | A delete can leave a **stale signpost** (a copy of a key that is gone), which has to be updated |
| B+ links the leaves | A range search needs one walk down | Every leaf split and merge must also update the links |
| B* redistributes first | Nodes about two-thirds full: fewer nodes, often a shorter tree | Each overflow first checks a sibling and moves several keys. The algorithm is more complex |
| B* splits 2→3 and merges 3→2 | Keeps the two-thirds promise after splits and merges | Touches three nodes and two separators at once. End-of-parent cases need extra rules |
| B* root limit | Root splits also meet the two-thirds minimum | The root can hold more than m − 1 keys, an exception to explain |

### Comparison

| | B-tree | B+ tree | B* tree |
|---|---|---|---|
| **Where keys live** | Any node | Leaves only; upper keys are signposts | Leaves only; upper keys are signposts |
| **Insert into a full node** | Split 1→2; middle key moves up | Split 1→2; leaf: key copied up, internal: key moves up | Redistribute into a sibling; if it is full too, split 2→3. Root splits 1→2 |
| **Delete from a node that gets too small** | Borrow through the parent, else merge 2→1 | Leaves borrow directly, then fix the signpost; else merge 2→1 | Borrow, else merge 3→2 (2→1 only under a two-child parent) |
| **Delete a key in an upper node** | Swap in its predecessor first | Never needed: the real key is in a leaf. A stale signpost may need updating | Same as B+ |
| **Minimum fullness (non-root)** | ⌈m / 2⌉ − 1 keys, about half | ⌈m / 2⌉ − 1 keys, about half | ⌈(2m − 1) / 3⌉ − 1 keys, about two-thirds |
| **Root** | 1 to m − 1 keys | 1 to m − 1 keys | 1 to 2 × ⌊(2m − 2) / 3⌋ keys |
| **Range search** | Up and down the tree (in-order walk) | One walk down, then along the leaf links | Leaves are linked the same way; not in the app yet |

### Worked example: the same keys in all three trees

Order 4 (at most 3 keys per node). Insert `10 20 30 40 50 60 70`, one at a
time. Every shape below is what the app produces.

| After | B-tree | B+ tree | B* tree |
|-------|--------|---------|---------|
| 30 | `[10 \| 20 \| 30]` | `[10 \| 20 \| 30]` | `[10 \| 20 \| 30]` |
| 40 | `[30]{[10 \| 20] [40]}` (split, 30 moves up) | `[30]{[10 \| 20] [30 \| 40]}` (split, 30 copied up) | `[10 \| 20 \| 30 \| 40]` (no split: a B* root may hold 4) |
| 50 | `[30]{[10 \| 20] [40 \| 50]}` | `[30]{[10 \| 20] [30 \| 40 \| 50]}` | `[30]{[10 \| 20] [30 \| 40 \| 50]}` (root splits 1→2) |
| 60 | `[30]{[10 \| 20] [40 \| 50 \| 60]}` | `[30 \| 50]{[10 \| 20] [30 \| 40] [50 \| 60]}` (split) | `[40]{[10 \| 20 \| 30] [40 \| 50 \| 60]}` (redistribute, no new node) |
| 70 | `[30 \| 60]{[10 \| 20] [40 \| 50] [70]}` (split) | `[30 \| 50]{[10 \| 20] [30 \| 40] [50 \| 60 \| 70]}` | `[40 \| 60]{[10 \| 20 \| 30] [40 \| 50] [60 \| 70]}` (split 2→3) |

What to notice:

- At **40** the B-tree's leaf `[40]` lost 30 to the root, but the B+ tree's
  leaf `[30 | 40]` kept it. The B* tree didn't split at all yet.
- At **60** the B+ tree made a new node; the B* tree made none and just
  shared the keys between the two leaves.
- At **70** the B* tree split two full leaves into three. All three hold at
  least 2 of 3 keys, its minimum.

Carrying on to `100` (ten keys) makes the difference in size clearer:

| Order 4, keys 10 to 100 | B-tree | B+ tree | B* tree |
|---|---|---|---|
| Nodes | 5 | 8 | 5 |
| Height | 2 | 3 | 2 |
| Keys stored (including signpost copies) | 10 | 14 | 13 |
| Average leaf fullness | 7 of 12 slots (58%) | 10 of 15 (67%) | 10 of 12 (83%) |

The B+ tree pays for its signposts with an extra level here. The B* tree
holds the same ten keys in as few nodes as the B-tree, with fuller leaves.
These keys arrive in increasing order, which is the worst case for splitting.
Other orders give different numbers, but every non-root B* node always holds
at least the B* minimum of ⌈(2m − 1) / 3⌉ − 1 keys.
