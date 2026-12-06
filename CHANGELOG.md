# Changelog

## 1.0.0 (2026-12-06)

The first release of the Python + Qt visualizer. It replaces the C# / WinForms
version from Spring 2024, which is still in the git history.

### Trees

- B-tree, B+ tree and B\* tree, each with insert, delete, search and range
  search, at orders 3 to 7.
- B+ tree: leaf splits copy a signpost up, leaves are linked, and range search
  walks the leaf links. A signpost left behind by a borrow or a delete is
  named and updated.
- B\* tree: redistribution before splitting, 2→3 splits, 3→2 merges, and a
  larger root so a root split leaves both halves two-thirds full.
- B-tree range search does an in-order walk that skips subtrees outside the
  range.

### Stepping and narration

- Every comparison, move, split, borrow, merge and redistribution is its own
  step, with a title saying what happened and a detail saying why.
- Narration compares each tree with the others where they differ, and avoids
  "key(s)", repeated steps and "N instead of N" at every order.
- Next, Previous, Restart, Skip to end and Auto-play move across the whole
  history. History and step lists let you jump to any step.

### Display

- Highlights for the node being worked on, the key being compared, keys that
  just moved, nodes that break a rule and nodes taking part together. Each one
  has its own shape as well as its own colour.
- Signpost shading, leaf links and B\* occupancy bars.
- Zoom and pan. Large trees stay readable and the view follows the step.
- Readable in light and dark mode; keyboard shortcuts for every control.

### Project

- A test suite of about 400 tests with a coverage gate of 80%.
- CI runs ruff, mypy and the tests on Linux, Windows and macOS.
- Standalone apps for Windows, macOS and Linux that need no Python.
- The dependency is now `PySide6-Essentials`, which leaves out the unused
  QtWebEngine and saves over 500 MB of disk.
- Demo script, design notes, a manual test checklist and UML diagrams for the
  Python design.
