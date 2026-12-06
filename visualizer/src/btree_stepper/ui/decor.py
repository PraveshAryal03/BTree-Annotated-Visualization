"""What to decorate on a tree, per tree kind. Pure logic, no Qt, so it is testable.

``tree_view.py`` asks these functions *what* to draw (which cells are
signposts, which leaves are linked, how full each node is) and only decides
*how* it looks.
"""
from __future__ import annotations

from dataclasses import dataclass
from itertools import pairwise

from btree_stepper.core import Node, Path, Rules, TreeKind, leaf_paths, node_at


def is_signpost(rules: Rules, node: Node) -> bool:
    """Keys in an internal node of a B+ or B* tree are copies, not stored keys."""
    return rules.uses_signposts and not node.is_leaf


def leaf_links(rules: Rules, tree: Node | None) -> tuple[tuple[Path, Path], ...]:
    """Pairs of neighbouring leaves, left to right, for trees that link leaves."""
    if not rules.uses_signposts or tree is None:
        return ()
    paths = leaf_paths(tree)
    return tuple(pairwise(paths))


@dataclass(frozen=True)
class Occupancy:
    keys: int
    capacity: int
    minimum: int        # 0 for the root, which has no minimum worth marking

    @property
    def fill(self) -> float:
        return min(1.0, self.keys / self.capacity) if self.capacity else 0.0

    @property
    def minimum_mark(self) -> float | None:
        return self.minimum / self.capacity if self.minimum and self.capacity else None

    @property
    def ok(self) -> bool:
        return self.minimum <= self.keys <= self.capacity


def occupancy(rules: Rules, tree: Node, path: Path) -> Occupancy | None:
    """How full the node at ``path`` is. Only B* trees show this."""
    if rules.kind is not TreeKind.BSTAR:
        return None
    node = node_at(tree, path)
    if not path:
        return Occupancy(len(node.keys), rules.root_max_keys, 0)
    return Occupancy(len(node.keys), rules.max_keys, rules.min_keys)
