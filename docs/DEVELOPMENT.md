# Development Guide

How to run, test and contribute to the visualizer. Everything below runs from
the `visualizer/` folder.

## Setup

```bash
cd visualizer
python -m venv .venv
.venv\Scripts\activate          # Windows
source .venv/bin/activate       # macOS / Linux
pip install -e ".[dev]"
```

Python 3.11 or newer. Works on Windows, macOS and Linux.

## Run

```bash
python -m btree_stepper
```

## Test

```bash
pytest --cov=btree_stepper --cov-report=term-missing
```

The whole suite takes a few seconds. UI tests run without opening a window
(`QT_QPA_PLATFORM=offscreen` is set in `tests/test_ui.py`). CI fails below
80% coverage.

Name new test files after your tree kind, for example
`tests/bplus/test_bplus_insert.py`. Pytest needs every test file name to be
unique across folders.

## Who owns what

| Area | Owner | Files |
|------|-------|-------|
| Shared contract, UI, CI, docs | Team lead | `core/steps.py`, `core/node.py`, `core/descend.py`, `core/timeline.py`, `core/registry.py`, `core/stubs.py`, `ui/`, `tests/helpers.py` |
| B-tree | Team lead | `core/btree/` |
| B+ tree | B+ owner | `core/bplus/`, `tests/bplus/` |
| B* tree | B* owner | `core/bstar/`, `tests/bstar/`, `docs/BStarTree_Design.md` |

Work only inside your own files. To change the shared contract, ask the team
lead, who makes it as one small PR. The single exception: when your tree is
ready, change its entry in `core/registry.py` to point at your functions.

## The contract in one paragraph

Every algorithm takes an immutable `Node` tree and returns an `Operation`
holding a tuple of `Step`s. Each step is one click of **Next**: it carries its
own snapshot of the tree, a phase badge, a title (what happened) and a detail
(why), and paths saying which node to point at (`focus`), which nodes take
part (`group`), which keys just moved (`marked`), which nodes break a rule
(`warn`) and which leaf link is being followed (`link`). Nothing is ever
mutated. Build new nodes with `replace_at` instead. See `core/steps.py`.

## Conventions

- **Order m** everywhere: at most m children and m − 1 keys per node.
  Orders 3 to 7. Never use minimum degree t.
- Frozen dataclasses and tuples only.
- Functions under 50 lines, files under 400 lines.
- Name nodes in narration by their keys, e.g. `[40 | 70]`.
- Commit messages: `feat:`, `fix:`, `test:`, `docs:`, `refactor:`, `ci:`.

## Branching and pull requests

- Branch from `main`: `feature/<topic>` or `fix/<topic>`.
- Small PRs into `main`, at least one review, and CI must pass.
- Before opening a PR, run the app and step through your change yourself.
  Narration that reads fine in a test can read badly on screen.

## Continuous integration

`.github/workflows/python.yml` runs the test suite with coverage on Python
3.11 and 3.13 for every push and pull request.
