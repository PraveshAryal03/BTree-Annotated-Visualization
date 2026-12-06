# B-Tree, B+ Tree and B* Tree Step-by-Step Visualizer

A teaching tool that shows **every single step** of insert, delete and search
on a B-tree, a B+ tree and a B* tree. A learner presses **Next step ▶** and
watches each comparison, each move down a pointer, each split, borrow, merge
and redistribution, with a plain-English explanation of *why* it happens.

Built with **Python + Qt** (via [PySide6](https://doc.qt.io/qtforpython-6/), the
official Qt for Python library).

## Run it

Requires Python 3.11 or newer.

```bash
python -m venv .venv
# Windows:
.venv\Scripts\activate
# macOS / Linux:
source .venv/bin/activate

pip install -e ".[dev]"
python -m btree_stepper
```

## How to use it

1. Pick a **Tree** type (B-tree, B+ tree or B* tree) and an **Order** (3–7).
   Order *m* means each node has at most *m* children and at most *m − 1*
   keys. Order 3 holds 2 keys per node, so the 3rd key causes a split.
   Changing either one starts a new, empty tree.
2. Type a number (or several: `10 20 30`) and press **Insert**, **Delete** or
   **Search**. Pressing Enter also inserts.
3. Press **Next step ▶** (or the → key) to move forward one step at a time.
   **◀ Previous** (or ←) goes back. **Auto-play** (Space) steps for you.
   See [Keyboard shortcuts](#keyboard-shortcuts) for the rest.
4. The blue **"working here"** arrow always points at the node the algorithm is
   looking at. The yellow cell with a solid border is the key being compared,
   green cells with a dotted border were just added or moved, and a red
   double outline means the node breaks a rule. A dashed violet outline marks
   every node taking part in a borrow, split, merge or redistribution. Each
   one has its own shape, so they can be told apart without colour.
5. Click any operation in **History**, or any line in **Steps**, to jump there.
   You can go back as far as you like. A new operation always starts from the
   latest tree, so nothing you did earlier is lost.
6. **Zoom and pan:** use **−**, **+** and **Fit** in the corner of the tree, the
   mouse wheel, or Ctrl + / Ctrl − / Ctrl 0. Drag the tree to move around it.
   A large tree is never shrunk below a readable size; the view scrolls
   instead and follows the node being worked on at every step.

### Keyboard shortcuts

| Key | Does |
|-----|------|
| → | Next step |
| ← | Previous step |
| Home | Restart: first step of the first operation |
| End | Skip to end: last step of the last operation |
| Space | Start or pause auto-play |
| Ctrl + / Ctrl − / Ctrl 0 | Zoom in / zoom out / fit |
| Tab / Shift+Tab | Move between controls |
| Enter | Insert the typed value (in the Value box) or search the range (in the Range box) |

While you are typing in a box, the arrow keys, Home, End and Space work on
the text as usual. If a button or drop-down has focus, Space presses it.

On macOS, Tab only reaches text boxes and lists unless **Keyboard
navigation** is turned on in System Settings → Keyboard. The shortcuts above
work either way.

### What is different in B+ and B* trees

- **Signposts:** keys in upper nodes have a blue-grey fill. They are copies that
  point the way; every real key lives in a leaf.
- **Leaf links:** dashed arrows join the leaves left to right. The link being
  followed is drawn bold.
- **Range search** (all three trees): type two numbers, e.g. `10 40`, and
  press **Search range**. The keys found so far appear under the narration.
  The B+ and B* trees walk down once and then follow the leaf links. The
  B-tree has no leaf links, so it keeps climbing back up to read the next key.
- **Occupancy bars** (B* tree): the bar under each node shows how full it is,
  and the tick marks the two-thirds minimum. A bar turns amber when a node is
  below it. The root may hold more keys than other nodes; the hint next to
  Order says how many.

## Project layout

```
src/btree_stepper/
  core/          pure Python, no Qt: the trees and step recording
    steps.py       shared contract: TreeKind, Rules, Phase, Step, Operation
    registry.py    which algorithms run for each tree kind
    node.py        immutable Node + path and leaf helpers
    descend.py     root-to-leaf walk with one step per comparison
    timeline.py    history of operations, current step
    parsing.py     validates what the learner types (keys and ranges)
    btree/         B-tree: insert, delete, search, validate
    bplus/         B+ tree
    bstar/         B* tree
  ui/            Qt (PySide6) widgets
    main_window.py   wires everything together
    tree_view.py     draws one step (nodes, edges, arrow, highlights)
    decor.py         signposts, leaf links, occupancy per tree kind (pure)
    layout.py        where each node goes (pure math)
    viewport.py      zoom limits and what to keep in view (pure math)
    zoom_bar.py      the − / + / Fit buttons over the tree
    narration_panel.py, controls.py, sidebar.py, theme.py
tests/           pytest suite (core + offscreen UI smoke tests)
docs/            QT_PRIMER.md, DESIGN_NOTES.md
```

## Tests

```bash
pytest --cov=btree_stepper
```

The UI tests run with `QT_QPA_PLATFORM=offscreen`, so no window opens.
