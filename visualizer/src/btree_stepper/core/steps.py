"""Step records: one Step is one click of the "Next" button.

This module is the shared contract between the framework and the three tree
cores (``btree/``, ``bplus/``, ``bstar/``). Change it only through the team
lead, in a small PR of its own.
"""

from __future__ import annotations

import math
from dataclasses import dataclass
from enum import Enum

from .node import Node, Path

MIN_ORDER = 3
MAX_ORDER = 7


class TreeKind(Enum):
    BTREE = "B-tree"
    BPLUS = "B+ tree"
    BSTAR = "B* tree"


class Phase(Enum):
    START = "Start"
    COMPARE = "Compare"
    MOVE = "Move down"
    INSERT = "Insert"
    SPLIT = "Split"
    REMOVE = "Remove"
    BORROW = "Borrow"
    MERGE = "Merge"
    CHECK = "Check"
    FOUND = "Found"
    NOT_FOUND = "Not found"
    DONE = "Done"
    # B+ and B* trees
    COPY_UP = "Copy up"            # signpost copied into the parent; key stays in the leaf
    LEAF_HOP = "Leaf link"         # follow the link to the next leaf
    COLLECT = "Collect"            # range search: a key joins the result list
    # B* tree
    REDISTRIBUTE = "Redistribute"  # keys slide into a sibling instead of splitting
    SPLIT_2_TO_3 = "Split 2→3"
    MERGE_3_TO_2 = "Merge 3→2"


@dataclass(frozen=True)
class Rules:
    """Key limits for a tree of *order* m (maximum children per node)."""

    order: int
    kind: TreeKind = TreeKind.BTREE

    def __post_init__(self) -> None:
        if not MIN_ORDER <= self.order <= MAX_ORDER:
            raise ValueError(f"order must be between {MIN_ORDER} and {MAX_ORDER}")

    @property
    def max_keys(self) -> int:
        """Maximum keys for every node except the root."""
        return self.order - 1

    @property
    def min_keys(self) -> int:
        """Minimum keys for every node except the root."""
        if self.kind is TreeKind.BSTAR:
            return math.ceil((2 * self.order - 1) / 3) - 1
        return math.ceil(self.order / 2) - 1

    @property
    def root_max_keys(self) -> int:
        """A B* root may grow past ``max_keys`` so that its split stays 2/3 full."""
        if self.kind is TreeKind.BSTAR:
            return 2 * ((2 * self.order - 2) // 3)
        return self.max_keys

    @property
    def uses_signposts(self) -> bool:
        """True when every key lives in a leaf and upper keys are only copies."""
        return self.kind is not TreeKind.BTREE

    def summary(self) -> str:
        plural = "s" if self.min_keys != 1 else ""
        limits = (f"Order {self.order}: each node has at most {self.order} children "
                  f"and at most {self.max_keys} keys. Every node except the root "
                  f"needs at least {self.min_keys} key{plural}")
        if self.kind is TreeKind.BPLUS:
            return (f"{limits}. Every key lives in a leaf; keys in upper nodes are "
                    "signposts (copies) that point the way. Leaves are linked left "
                    "to right, and all leaves sit on the same level.")
        if self.kind is TreeKind.BSTAR:
            return (f"{limits}, so nodes stay about two-thirds full. The root may "
                    f"hold up to {self.root_max_keys} keys. Every key lives in a "
                    "leaf, upper keys are signposts, and all leaves sit on the "
                    "same level.")
        return f"{limits}. All leaves sit on the same level."


Cell = tuple[Path, int]


@dataclass(frozen=True)
class Step:
    tree: Node | None
    phase: Phase
    title: str
    detail: str
    focus: Path | None = None          # node the "you are here" arrow points at
    compare_index: int | None = None   # key cell inside ``focus`` being compared
    edge_to: Path | None = None        # child we just moved down to
    marked: tuple[Cell, ...] = ()      # keys that were just added or moved
    warn: tuple[Path, ...] = ()        # nodes that break a rule right now
    group: tuple[Path, ...] = ()       # nodes taking part: siblings in a borrow,
                                       # sources/results of a split or merge
    link: tuple[Path, Path] | None = None  # leaf link being followed (from, to)
    found: tuple[int, ...] = ()        # range search: results collected so far


@dataclass(frozen=True)
class Operation:
    kind: str                   # "insert" | "delete" | "search" | "range"
    keys: tuple[int, ...]       # (key,) or (low, high) for a range
    before: Node | None
    after: Node | None
    steps: tuple[Step, ...]

    @property
    def name(self) -> str:
        values = "–".join(str(k) for k in self.keys)
        return f"{self.kind.capitalize()} {values}"


class Recorder:
    """Collects steps while an algorithm runs, then freezes them."""

    def __init__(self) -> None:
        self._steps: list[Step] = []

    def add(self, step: Step) -> None:
        self._steps.append(step)

    def freeze(self) -> tuple[Step, ...]:
        return tuple(self._steps)


def finish(rec: Recorder, kind: str, key: int, before: Node | None,
           after: Node | None, rules: Rules) -> Operation:
    """Add the closing step and package the recorded steps."""
    rec.add(Step(
        tree=after, phase=Phase.DONE, focus=() if after else None,
        title=f"{kind.capitalize()} {key} is complete",
        detail=f"The tree now follows every {rules.kind.value} rule. {rules.summary()}",
    ))
    return Operation(kind, (key,), before, after, rec.freeze())
