"""Placeholders for tree kinds whose algorithms are not written yet.

They let the UI offer every tree kind from day one. Each one records a single
step explaining that the operation is coming, and leaves the tree unchanged.
Delete an entry from ``registry.py`` once the real module is registered.
"""

from __future__ import annotations

from collections.abc import Callable

from .node import Node
from .steps import Operation, Phase, Rules, Step

KeyOperation = Callable[[Node | None, int, Rules], Operation]


def not_ready(kind: str) -> KeyOperation:
    """Return an insert/delete/search stand-in for operation ``kind``."""
    def run(tree: Node | None, key: int, rules: Rules) -> Operation:
        step = Step(
            tree=tree, phase=Phase.DONE, focus=() if tree else None,
            title=f"{rules.kind.value} {kind} is not implemented yet",
            detail=f"The {rules.kind.value} algorithms are being written. "
                   "Nothing changed. Switch to the B-tree to try this now.",
        )
        return Operation(kind, (key,), tree, tree, (step,))
    return run


def accept_any(tree: Node | None, rules: Rules) -> None:
    """Validator stand-in: the stubs never change the tree, so nothing can break."""
