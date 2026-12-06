"""Where each node goes on screen. Pure math, no Qt, so it is testable.

The arrow, highlights and edges are all drawn from these same boxes, which
is what keeps the "you are here" arrow on the node that is being worked on.
"""

from __future__ import annotations

from dataclasses import dataclass

from btree_stepper.core import Node, Path

CELL_W = 46
CELL_H = 38
SIBLING_GAP = 28
LINKED_GAP = 48   # wider, so leaf-link arrows fit between linked leaves
LEVEL_GAP = 90


@dataclass(frozen=True)
class Box:
    x: float      # left edge
    y: float      # top edge
    width: float
    keys: tuple[int, ...]

    @property
    def center_x(self) -> float:
        return self.x + self.width / 2

    @property
    def bottom(self) -> float:
        return self.y + CELL_H

    def cell_x(self, index: int) -> float:
        """Left edge of key cell ``index``."""
        return self.x + index * CELL_W

    def pointer_x(self, child_index: int) -> float:
        """Where the pointer to child ``child_index`` leaves the node."""
        return self.x + child_index * CELL_W if self.keys else self.center_x


def node_width(node: Node) -> float:
    return max(1, len(node.keys)) * CELL_W


def layout_tree(root: Node | None, gap: float = SIBLING_GAP) -> dict[Path, Box]:
    """Place every node; ``gap`` is the space between neighbouring subtrees."""
    boxes: dict[Path, Box] = {}
    if root is not None:
        _place(root, (), 0.0, 0, boxes, gap)
    return boxes


def _subtree_width(node: Node, gap: float) -> float:
    own = node_width(node)
    if node.is_leaf:
        return own
    kids = sum(_subtree_width(c, gap) for c in node.children)
    kids += gap * (len(node.children) - 1)
    return max(own, kids)


def _place(node: Node, path: Path, left: float, depth: int,
           boxes: dict[Path, Box], gap: float) -> None:
    total = _subtree_width(node, gap)
    own = node_width(node)
    if node.is_leaf:
        center = left + total / 2
    else:
        widths = [_subtree_width(c, gap) for c in node.children]
        cursor = left + (total - sum(widths) - gap * (len(widths) - 1)) / 2
        for i, (child, w) in enumerate(zip(node.children, widths, strict=True)):
            _place(child, path + (i,), cursor, depth + 1, boxes, gap)
            cursor += w + gap
        first = boxes[path + (0,)].center_x
        last = boxes[path + (len(node.children) - 1,)].center_x
        center = (first + last) / 2
    boxes[path] = Box(center - own / 2, depth * (CELL_H + LEVEL_GAP), own, node.keys)
