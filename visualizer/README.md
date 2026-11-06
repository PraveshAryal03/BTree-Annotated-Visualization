# B-Tree Step-by-Step Visualizer

A teaching tool that shows **every single step** of B-tree insert, delete and
search. A learner presses **Next step ▶** and watches each comparison, each
move down a pointer, each split, borrow and merge, with a plain-English
explanation of *why* it happens.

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

1. Pick an **Order** (3–7). Order *m* means each node has at most *m* children
   and at most *m − 1* keys. Order 3 holds 2 keys per node, so the 3rd key
   causes a split.
2. Type a number (or several: `10 20 30`) and press **Insert**, **Delete** or
   **Search**. Pressing Enter also inserts.
3. Press **Next step ▶** (or the → key) to move forward one step at a time.
   **◀ Previous** (or ←) goes back. **Auto-play** steps for you.
4. The blue **"working here"** arrow always points at the node the algorithm is
   looking at. The yellow cell is the key being compared, green cells were
   just added or moved, and a red outline means the node breaks a rule.
5. Click any operation in **History**, or any line in **Steps**, to jump there.
   You can go back as far as you like. A new operation always starts from the
   latest tree, so nothing you did earlier is lost.

## Project layout

```
src/btree_stepper/
  core/          pure Python, no Qt: the B-tree and step recording
    node.py        immutable Node + path helpers
    steps.py       Step, Operation, Rules (order m)
    descend.py     root-to-leaf walk with one step per comparison
    insert.py      insert + split
    delete.py      delete + borrow + merge
    search.py      search
    timeline.py    history of operations, current step
    parsing.py     validates what the learner types
  ui/            Qt (PySide6) widgets
    main_window.py   wires everything together
    tree_view.py     draws one step (nodes, edges, arrow, highlights)
    layout.py        where each node goes (pure math)
    narration_panel.py, controls.py, sidebar.py, theme.py
tests/           pytest suite (core + offscreen UI smoke tests)
docs/            QT_PRIMER.md, DESIGN_NOTES.md
```

## Tests

```bash
pytest --cov=btree_stepper
```

The UI tests run with `QT_QPA_PLATFORM=offscreen`, so no window opens.
