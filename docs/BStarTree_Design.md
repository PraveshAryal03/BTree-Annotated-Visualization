# B*Tree Design

**Project:** Detailed Annotated B-Tree, B+Tree and B\*Tree Animations
**Course:** CS 4488, Fall 2026 — Team 3
**Author:** Saurav Bhusal (Director)
**Date:** 8 October 2026
**Status:** Implemented in `visualizer/src/btree_stepper/core/bstar/` (#47)

---

## 1. Why this document exists

Step 5 of the project brief asks for annotated animations of the B\*Tree. No
B\*Tree code exists in the repository, so this document specifies the structure
before anyone writes it.

It also answers the instructor's feedback on the first Director report:

> There are various variations of the B+tree and b\*tree, in particular under
> what circumstances nodes are split and combined and whether 1 node is split
> into 2 or if 2 nodes are split into three or whether 2 nodes are combined
> into 1 or 3 into 2. Those details need to be explained to the user and
> ideally visualized.

That feedback is the organising principle here. Section 4 states exactly which
variant each structure uses, section 5 specifies the rules we are implementing,
and sections 6–7 specify what the student must be *told* and *shown* at each
step — because under this brief, an unexplained rule is an unmet requirement.

---

## 2. Notation

Two conventions appear in the literature and mixing them causes errors.

| Convention | Meaning | Used by |
|---|---|---|
| **Minimum degree `t`** | A node holds `t-1` to `2t-1` keys | CLRS; the existing B-tree code and `BTreeAlgorithm_Desc.md` |
| **Order `m`** | A node holds at most `m-1` keys and `m` children | Knuth; most B\*Tree literature |

They relate as `m = 2t`. The existing codebase uses **`t`**. B\*Tree occupancy
rules divide into thirds, which `t` expresses badly, so **this document uses
order `m`** and converts where it touches existing code. Every formula below
states which convention it is in.

---

## 3. The point of a B\*Tree

A B-tree guarantees that every non-root node is at least **half** full. In the
worst case half of the allocated space holds nothing, the tree is taller than
it needs to be, and every search pays for that extra height in disk reads.

A B\*Tree raises the guarantee to **two-thirds** full. It buys that with more
work on overflow: rather than splitting a full node immediately, it first tries
to push keys sideways into a sibling that has room. Splitting is the fallback,
not the first move.

The measurable consequence is fewer nodes for the same number of keys. The
node-count tests in `visualizer/tests/bstar/test_bstar_insert.py` check this.

---

## 4. Which variant each structure uses

This table is the direct answer to the instructor's question, and its content
must also reach the student on screen.

| | **B-tree** | **B+Tree** | **B\*Tree** |
|---|---|---|---|
| Where records live | Any node, any level | Leaves only | Leaves only (B+ layout) |
| Min occupancy (non-root) | ~1/2 | ~1/2 | **~2/3** |
| First response to overflow | Split immediately | Split immediately | **Redistribute into a sibling** |
| Split shape | **1 → 2** | **1 → 2** | **2 → 3** (1 → 2 only at the root) |
| Key promoted on split | Median **moves** up | Leaf: separator **copied** up; internal: **moves** up | Separators **copied** up at leaf level |
| First response to underflow | Borrow from sibling | Borrow from sibling | Borrow from sibling |
| Merge shape | **2 → 1** | **2 → 1** | **3 → 2** |
| Leaf-to-leaf links | No | Yes | Yes |
| A key can appear twice | No | **Yes** — leaf record + internal separator copy | **Yes** |

Two rows deserve emphasis because they are the ones students get wrong:

- **1 → 2 versus 2 → 3.** A B-tree and a B+Tree split one overfull node into
  two half-full ones. A B\*Tree takes the overfull node *and a full sibling* —
  two nodes holding `2(m-1)` keys between them — and redistributes them plus
  one parent separator across *three* nodes, each left about two-thirds full.
- **2 → 1 versus 3 → 2.** A B-tree merges an underfull node with one sibling
  into a single node. A B\*Tree cannot: merging two ~2/3-full nodes would
  overflow. It instead takes three adjacent nodes and redistributes them into
  two.

---

## 5. Rules we are implementing

We implement **Knuth's B\*Tree**, with the B+Tree data layout (records in
leaves, linked leaves). Stating this explicitly matters: "B\*Tree" in the wild
sometimes means only "B-tree with 2/3 occupancy" without the 2→3 split, and
sometimes refers to the unrelated Apple HFS+ node format.

### 5.1 Invariants

For order `m`, every node other than the root:

```
children:  ceil((2m - 1) / 3)  <=  c  <=  m
keys:      c - 1
```

For `m = 5`: non-root nodes hold 3 to 5 children, i.e. 2 to 4 keys.

**The root is different.** It holds from 1 key up to

```
root_max_keys = 2 * floor((2m - 2) / 3)
```

| m | non-root keys | root keys |
|---|---|---|
| 3 | 1 – 2 | 1 – 2 |
| 4 | 2 – 3 | 1 – 4 |
| 5 | 2 – 4 | 1 – 4 |
| 6 | 3 – 5 | 1 – 6 |
| 7 | 4 – 6 | 1 – 8 |

So for m = 4, 6 and 7 the root may hold more than `m - 1` keys. This closes a
gap in the first draft of this document: if the root split 1→2 as soon as it
went over `m - 1` keys, the two halves would sit *below* the B\* minimum (for
m = 7, 7 keys split 3 + 4 against a minimum of 4). Letting the root fill to
`root_max_keys` first means its split always leaves both halves at least
`ceil((2m - 1) / 3) - 1` keys, i.e. about two-thirds full. In code this is
`Rules(m, TreeKind.BSTAR).root_max_keys`.

### 5.2 Insertion

1. Descend from the root to the target leaf, as in a B+Tree.
2. Insert the key in sorted position.
3. If the leaf is **not** overfull, stop.
4. If it is overfull:
   a. **Try redistribution.** Look at an adjacent sibling (left first, then
      right). If that sibling has room, move keys across until the two are
      evenly loaded, and update the separator in the parent. **No split, no new
      node, and the tree does not grow.** This is the step that has no
      counterpart in a B-tree.
   b. **Otherwise split two into three.** The overfull node and its full
      sibling hold `2(m-1)` keys; together with the separator between them that
      is `2m - 1` keys. Allocate one new node and distribute those keys across
      the three nodes, leaving two separators in the parent. Each of the three
      ends roughly `(2m-2)/3` keys — about two-thirds full.
   c. The parent gained one child. If the parent is now overfull, repeat from
      (a) one level up.
5. **Root special case.** The root has no sibling, so redistribution and a 2→3
   split are both impossible. The root splits **1 → 2** as in a B-tree, but
   only once it goes **over `root_max_keys`** (not over `m - 1`). A leaf root
   copies the first key of its right half up; an internal root moves its middle
   key up. Both halves meet the B\* minimum. This is the only way a B\*Tree
   gets taller.

Details fixed by the implementation (`visualizer/src/btree_stepper/core/bstar/`):

- **Redistribution** pools the two siblings and shares the keys as evenly as
  possible, extra keys to the left. At leaf level the parent signpost becomes a
  copy of the first key of the right leaf; at internal level the keys rotate
  through the parent separator.
- **2 → 3 split** uses the left sibling, or the right one when the node is its
  parent's first child. Leaf level: `2m - 1` keys go into three leaves and the
  one signpost becomes two copies. Internal level: `m + (m - 1)` keys plus the
  separator make `2m`; two move up and `2m - 2` go into three nodes. Extra keys
  go to the left nodes.

### 5.3 Deletion

1. Descend to the leaf and remove the key.
2. If the node still meets the minimum, stop.
3. If it is underfull:
   a. **Try borrowing** from an adjacent sibling that is above minimum, rotating
      through the parent separator. Same as a B-tree.
   b. **Otherwise merge three into two.** Take the underfull node and two
      adjacent siblings — or one sibling where the node is at the end of the
      parent — along with their separators, and redistribute across two nodes.
      One node is freed and the parent loses one child.
   c. If the parent is now underfull, repeat one level up.
4. **Root special case.** If the root ends with a single child, that child
   becomes the new root and the tree loses a level.

Details fixed by the implementation:

- After removing a key, any signpost still equal to it is replaced by the
  smallest key on its right, so every signpost is a copy of a stored key.
- **3 → 2 merge** takes one neighbour on each side, or the two nearest on one
  side when the node is at the end of its parent.
- **2 → 1 merge** is used only when the parent has just two children: at
  order 3, or directly under a root with one key. The merged node then becomes
  the root, and fits because of `root_max_keys` (for m = 7 it can hold 7 or 8
  keys, more than `m - 1`).
- **Three-way share.** At the end of a parent, the second neighbour was never
  asked to lend and may have spare keys. If the three nodes then hold more than
  two nodes can, they are shared evenly across the same three nodes instead of
  merged. No node is freed.

---

## 6. What the student must be told

The brief requires an extensive written description at every step, and the
instructor's feedback requires that the split/merge variants specifically be
explained. The following statuses therefore need narration. This table is the
specification for the B\* narration text in `core/bstar/`.

| Status | The description must make clear |
|---|---|
| `BStarInsert` | B\*Tree keeps nodes 2/3 full, not 1/2, and will try to avoid splitting |
| `BStarRedistribute` | **No split happened.** Keys moved sideways into a sibling with room; the parent separator was updated; no node was created and the tree did not grow. This is the B\*Tree's defining move |
| `BStarSplitTwoToThree` | The sibling was also full, so redistribution failed. Two full nodes plus one parent separator — `2m-1` keys — are being spread over **three** nodes. Contrast explicitly with the B-tree's 1→2 split |
| `BStarSplitResult` | Each of the three nodes is now ~2/3 full; two separators now sit in the parent |
| `BStarRootSplit` | The root has no sibling, so it splits 1→2 like a B-tree. Only way the tree gains height |
| `BStarUnderFlow` | Node fell below `ceil((2m-1)/3)` children; borrowing is tried first |
| `BStarMergeThreeToTwo` | Two nodes cannot merge into one without overflowing, because each is already ~2/3 full. Three nodes collapse into two instead |
| `BStarRootShrink` | Root left with one child; that child becomes the root |

Each description should name the alternative the *other* structures would have
taken, since the instructor's concern is that students understand these are
variants rather than the single way a tree behaves.

---

## 7. What the student must be shown

"Ideally visualized" is the instructor's phrasing; these are the visual
requirements that follow from it.

1. **Redistribution must look different from a split.** A split creates a node;
   a redistribution does not. Animate keys sliding from the full node through
   the parent separator into the sibling, with all three highlighted and no new
   node appearing. If redistribution looks like a split, the single most
   important difference in the structure has not been communicated.
2. **A 2→3 split must show all three result nodes at once**, with the two
   source nodes highlighted in one colour before the step and the three results
   in another after it. A step's `group` field takes any number of
   nodes, so this is a matter of listing all three.
3. **Occupancy should be visible.** A small fill indicator on each node — keys
   held against capacity — makes "two-thirds full" something the student can
   see rather than read. This is what distinguishes the B\*Tree animation from
   the B-tree one at a glance.
4. **Leaf sibling links must be drawn**, as for the B+Tree, since a B\*Tree in
   this design uses the B+ layout.
5. **A side-by-side or before/after comparison** of the same insertion sequence
   into a B-tree and a B\*Tree would make the occupancy argument concrete. Worth
   doing if time allows; not required by the brief.

---

## 8. Where it lives in the code

The original plan here was a C# project feeding `NodeStatus` events to
`Form1`. The project moved to Python before the B\*Tree was built, so it was
written as a third tree kind in the shared step contract instead:

```
visualizer/src/btree_stepper/core/bstar/
  insert.py     walk to the leaf, insert, then grow.py if it overflows
  grow.py       redistribute, 2->3 split, 1->2 root split
  delete.py     walk to the leaf, remove, fix signposts, then shrink.py
  shrink.py     borrow, 3->2 merge, 2->1 merge
  pool.py       helpers to gather keys from several nodes and deal them out
  search.py     same walk as the B+ tree
  validate.py   checks the 2/3 rule and the root limit after each step
```

Each move is recorded as a `Step` with its own `Phase` (`REDISTRIBUTE`,
`SPLIT_2_TO_3`, `MERGE_3_TO_2`) and narration text, and the entry in
`core/registry.py` is all the UI needs. The UI already draws group outlines
for the nodes taking part, leaf links and the occupancy bars from section 7.

---

## 9. Test plan

| Test | Asserts |
|---|---|
| Invariant check after every insert | Every non-root node has `ceil((2m-1)/3)` to `m` children |
| Invariant check after every delete | As above; root has `>= 2` children unless it is a leaf |
| Redistribution preferred over split | Inserting into a full node with a non-full sibling creates **no** new node |
| 2→3 split occurs | Inserting into a full node whose sibling is also full increases node count by exactly one and leaves three nodes ~2/3 full |
| 3→2 merge occurs | Deleting to underflow with minimal siblings decreases node count by exactly one |
| Occupancy benchmark | For the same key sequence, the B\*Tree uses fewer nodes than the B+ tree at every order, in `tests/bstar/test_bstar_insert.py` |
| Fullness benchmark | Non-root B\* nodes average at least 2/3 full, and fuller than B-tree nodes, at orders 4 to 7 |
| Narration | No "(s)" plurals, no step repeated word for word, no "N keys instead of N", and redistribute text stays short, at orders 3 to 7, in `tests/bstar/test_bstar_narration.py` |
| Step contract | Every step's paths exist in its own snapshot, and the last step is `DONE` |

### 9.1 Why the node count is compared with the B+ tree

The first plan compared the B\*Tree with the B-tree. That turned out to be the
wrong yardstick. Our B\*Tree uses the B+ layout: every key sits in a leaf, and
about one key in three is also copied up as a signpost. Those copies cost nodes
that a B-tree never pays for, so at small orders they cancel out what the fuller
nodes save. The B+ tree has the same layout, so comparing against it shows only
what redistribution and 2→3 splits buy.

Node counts for the same 500 random keys (seeded by the order, as in the tests):

| Order | B-tree | B+ tree | B\*Tree | B\* vs B+ | B\* vs B-tree |
|---|---|---|---|---|---|
| 3 | 376 | 574 | 482 | 16% fewer | 28% more |
| 4 | 263 | 331 | 265 | 20% fewer | 1% more |
| 5 | 179 | 232 | 185 | 20% fewer | 3% more |
| 6 | 151 | 182 | 139 | 24% fewer | 8% fewer |
| 7 | 125 | 144 | 119 | 17% fewer | 5% fewer |

At orders 3 and 5 the B\* minimum is the same number as the B-tree minimum
(1 and 2 keys). The narration says so in those cases, instead of contrasting the
two minimums.

---

## 10. Risks

| Risk | Note |
|---|---|
| 3→2 merge is the hardest case | Index arithmetic across three nodes and two separators, with end-of-parent edge cases. Budget more time than the 2→3 split |
| Scope | Three operations × full narration, on top of a core that does not exist. If the schedule slips, insertion and search are worth more than deletion for the brief's teaching goal |
| Terminology drift | The `t` vs `m` conventions must not be mixed inside the new code. The new project should use `m` throughout and convert only at the GUI boundary |
| Three-way mode selector | A GUI change that touches the file everyone edits. Do it early, as a small isolated change, rather than as part of the B\*Tree merge |
