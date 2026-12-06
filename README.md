# Annotated B-Tree, B+ Tree and B* Tree Visualizer

A teaching tool that shows **every single step** of insert, delete and search
on a B-tree, a B+ tree and a B* tree. The learner presses **Next step ▶** and
watches each comparison, each move down a pointer, and each split, borrow,
merge and redistribution, with a plain-English explanation of *why* it
happens and how the other tree variants would have done it differently.

CS 4488 Capstone Project, Idaho State University (Team 3, Fall 2026).
Built with **Python + Qt** ([PySide6](https://doc.qt.io/qtforpython-6/)).

## Download

Ready-to-run apps for Windows, macOS (Apple silicon) and Linux are on the
[Releases page](https://github.com/PraveshAryal03/BTree-Annotated-Visualization/releases).
They don't need Python. Unzip and open the app; the release notes explain how to
get past the warning your OS shows the first time, because the app is not
signed.

## Run it from source

Requires Python 3.11 or newer.

```bash
cd visualizer
python -m venv .venv
# Windows:
.venv\Scripts\activate
# macOS / Linux:
source .venv/bin/activate

pip install -e ".[dev]"
python -m btree_stepper
```

See [visualizer/README.md](visualizer/README.md) for how to use the app.

## Status

| Tree | Insert | Delete | Search | Range search |
|------|--------|--------|--------|--------------|
| B-tree  | done | done | done | done |
| B+ tree | done | done | done | done |
| B* tree | done | done | done | done |

## Repository layout

```
visualizer/          the application (Python package, tests, app docs)
  src/btree_stepper/
    core/            pure Python, no Qt: trees and step recording
      steps.py         shared contract: TreeKind, Rules, Phase, Step, Operation
      registry.py      which algorithms run for each tree kind
      btree/ bplus/ bstar/   one folder per tree kind
    ui/              Qt widgets
  tests/             pytest suite (core + offscreen UI smoke tests)
docs/                design documents, reports and the team charter
  DEVELOPMENT.md       how to test, branch and contribute
  BStarTree_Design.md  B* tree rules and what the learner must be shown
Diagrams/            UML diagrams (Mermaid) for the Python design; old C# PDFs in archive-csharp/
```

The original C# / WinForms version was removed from `main` when the project
moved to Python. It is still in the git history, and the C# step visualizer
with B+ tree mode is kept under the tag `archive/csharp-step-visualizer`.

## Contributing

Read [docs/DEVELOPMENT.md](docs/DEVELOPMENT.md) and
[CODING_STANDARDS.md](CODING_STANDARDS.md) before opening a pull request.

## License

MIT. See [LICENSE](LICENSE).

## Team (Fall 2026)

- Pravesh Aryal ([PraveshAryal03](https://github.com/PraveshAryal03))
- Saurav Bhusal ([Sauravbhusal1](https://github.com/Sauravbhusal1))
- Himanshu Jha ([himanshujha05](https://github.com/himanshujha05))

## Past contributors

The Spring 2024 team, who built the original C# version:

- Andreas Kramer
- Tristan Anderson
- Dakota DeAnda
- Emily Elzinga
- Alice Giola
- Zackary Beck
