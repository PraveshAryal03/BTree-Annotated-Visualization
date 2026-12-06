# Coding Standards

For the Python visualizer in `visualizer/`. `docs/DEVELOPMENT.md` has the
setup, ownership and PR rules; this file is just the style.

## Naming (PEP 8)

- `snake_case` for functions, variables and modules
- `PascalCase` for classes
- `UPPER_SNAKE_CASE` for constants
- A leading `_` for helpers used only inside their module

## Code

- Frozen dataclasses and tuples. Never change a node in place; build a new one
  with `replace_at`.
- Type hints on every public function.
- Functions under 50 lines, files under 400 lines.
- `core/` must not import Qt. Put drawing in `ui/`.
- Named constants instead of magic numbers.
- Lines up to about 100 characters.

## Comments and narration

- Comment the *why*, not the *what*.
- A short docstring on each module and on public functions.
- Narration is for a student: short, plain sentences. Name nodes by their keys,
  e.g. `[40 | 70]`, and write "1 key" / "2 keys", never "key(s)".

## Git

- Branches: `feature/<topic>` or `fix/<topic>`, from `main`.
- Commits: `feat:`, `fix:`, `test:`, `docs:`, `refactor:`, `ci:`, `chore:`.
- Small PRs into `main`. Tests must pass with at least 80% coverage.
