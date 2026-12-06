# Tree Algorithms

What each tree does, as the Python code does it. Paths are under
`visualizer/src/btree_stepper/core/`.

This replaces the Spring 2024 description of the C# engine. That version, and
its notes on the `NodeStatus` message order, are still in the git history.

## Shared rules

- Every tree has **order m** (3 to 7): at most m children and m − 1 keys per
  node. We never use minimum degree t.
- Every node except the root needs at least `Rules.min_keys` keys:
  - B-tree and B+ tree: ⌈m/2⌉ − 1
  - B* tree: ⌈(2m − 1)/3⌉ − 1, so nodes stay about two-thirds full
- All leaves sit on the same level.
- Every operation walks down with `descend.py`: compare the key with each key
  in the node, then move into the right child. In a B+ or B* tree a key equal
  to a signpost keeps going right, because the real key is in a leaf.
- Nothing is changed in place. Each algorithm builds new nodes and records a
  `Step` with its own snapshot (see `steps.py`).

## B-tree (`btree/`)

Keys live anywhere in the tree, and each key is stored once.

**Search.** Walk down until the key is found or a leaf is reached without it.

**Range search** (`range.py`). Read the tree in sorted order, but only go
into children that can hold keys in the range. There are no leaf links, so
after each child we climb back up to read the key between it and the next
child. Stop at the first key past the high end.

**Insert.**
1. Walk to the leaf and put the key in sorted position.
2. If the leaf now has m keys, split it. The middle key **moves up** into the
   parent and the two halves become its children.
3. If the parent overflows, split it the same way. A root split makes a new
   root, which is the only way the tree gets taller.

**Delete.**
1. Find the key. If it is in an internal node, swap in its predecessor (the
   largest key in its left subtree), so the removal always happens in a leaf.
2. Remove it from the leaf.
3. If the node is now short, borrow through the parent: a sibling's key goes
   up and the parent's key comes down.
4. If no sibling can lend, merge with one. The parent's key comes down
   between them. Check the parent next.
5. If the root ends up with no keys, its only child becomes the root.

## B+ tree (`bplus/`)

Every real key is in a leaf. Keys in internal nodes are **signposts**, copies
that only point the way. Leaves are linked left to right.

**Search.** Always walk to a leaf, even if a signpost matches.

**Range search** (`range.py`). Walk down once to the leaf that could hold the
low end, then follow the leaf links to the right, collecting keys until one
is past the high end.

**Insert.**
1. Walk to the leaf and insert the key.
2. A leaf split **copies** the first key of the right half up as a signpost.
   The key stays in the leaf.
3. An internal split works like a B-tree split: the middle key **moves** up.

**Delete.**
1. Remove the key from its leaf.
2. A short leaf borrows **straight across** from a sibling, then the parent's
   signpost is updated in a second step. During the first step the parent is
   outlined in red, because its signpost is out of date.
3. If no leaf can lend, two leaves merge and the signpost between them is
   **dropped**, not pulled down.
4. Internal nodes borrow and merge like a B-tree.
5. If a signpost still names the deleted key, it is replaced with the
   smallest key on its right.

## B* tree (`bstar/`)

Same layout as a B+ tree (keys in leaves, signposts above, linked leaves), but
nodes are kept about two-thirds full.

**Search and range search.** Same as the B+ tree; `range.py` reuses the B+
walk because the leaves are linked the same way.

**Insert** (`insert.py`, `grow.py`).
1. Walk to the leaf and insert the key.
2. If it overflows, first **redistribute**: share keys with a neighbour that
   has room. No node is created.
3. If the neighbour is full too, **split 2→3**: the two full nodes become
   three, each about two-thirds full.
4. The root has no neighbours, so it splits **1→2**. It may hold up to
   `Rules.root_max_keys` keys first, so the two halves still meet the
   two-thirds minimum.

**Delete** (`delete.py`, `shrink.py`).
1. Remove the key from its leaf and fix any signpost that copied it.
2. A short node borrows one key from a neighbour with a spare.
3. If none can lend, **merge 3→2**: three neighbours become two nodes.
4. Merge **2→1** only when the parent has just two children, so a third node
   does not exist.
5. If the root is left with one child, that child becomes the root.

See `docs/BStarTree_Design.md` for the full B* rules and
`visualizer/docs/DESIGN_NOTES.md` for why each tree does it this way.

## Checking a tree

Each tree has a `validate.py` that raises `AssertionError` if a rule is broken
(key counts, sorted order, keys inside the range their parent allows, equal leaf depth).
The tests call it after every operation.
