"""Step records: one Step is one click of the "Next" button."""

from __future__ import annotations

import math
from dataclasses import dataclass
from enum import Enum

from .node import Node, Path

MIN_ORDER = 3
MAX_ORDER = 7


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


@dataclass(frozen=True)
class Rules:
    """B-tree rules for a given *order* m (maximum children per node)."""

    order: int

    def __post_init__(self) -> None:
        if not MIN_ORDER <= self.order <= MAX_ORDER:
            raise ValueError(f"order must be between {MIN_ORDER} and {MAX_ORDER}")

    @property
    def max_keys(self) -> int:
        return self.order - 1

    @property
    def min_keys(self) -> int:
        """Minimum keys for every node except the root."""
        return math.ceil(self.order / 2) - 1

    def summary(self) -> str:
        return (
            f"Order {self.order}: each node has at most {self.order} children "
            f"and at most {self.max_keys} keys. Every node except the root needs "
            f"at least {self.min_keys} key{'s' if self.min_keys != 1 else ''}. "
            f"All leaves sit on the same level."
        )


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


@dataclass(frozen=True)
class Operation:
    kind: str
    key: int
    before: Node | None
    after: Node | None
    steps: tuple[Step, ...]

    @property
    def name(self) -> str:
        return f"{self.kind.capitalize()} {self.key}"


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
        detail=f"The tree now follows every B-tree rule. {rules.summary()}",
    ))
    return Operation(kind, key, before, after, rec.freeze())
