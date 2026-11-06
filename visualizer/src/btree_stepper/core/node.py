"""Immutable B-tree node and path helpers.

A *path* is a tuple of child indexes starting from the root:
``()`` is the root, ``(1,)`` is the root's second child, ``(1, 0)`` is that
child's first child, and so on. Because nodes are frozen, every change builds
a new tree, so each recorded step can safely keep its own snapshot.
"""

from __future__ import annotations

from dataclasses import dataclass

Path = tuple[int, ...]


@dataclass(frozen=True)
class Node:
    keys: tuple[int, ...]
    children: tuple["Node", ...] = ()

    @property
    def is_leaf(self) -> bool:
        return not self.children

    def label(self) -> str:
        """Human-friendly name for narration, e.g. ``[40 | 60]``."""
        if not self.keys:
            return "[ empty ]"
        return "[" + " | ".join(str(k) for k in self.keys) + "]"


def node_at(root: Node, path: Path) -> Node:
    node = root
    for index in path:
        node = node.children[index]
    return node


def replace_at(root: Node, path: Path, new_node: Node) -> Node:
    """Return a new tree where the node at ``path`` is ``new_node``."""
    if not path:
        return new_node
    head, rest = path[0], path[1:]
    child = replace_at(root.children[head], rest, new_node)
    children = root.children[:head] + (child,) + root.children[head + 1:]
    return Node(root.keys, children)


def all_keys(root: Node | None) -> tuple[int, ...]:
    """In-order traversal: the keys in sorted order for a valid B-tree."""
    if root is None:
        return ()
    if root.is_leaf:
        return root.keys
    result: tuple[int, ...] = ()
    for i, child in enumerate(root.children):
        result += all_keys(child)
        if i < len(root.keys):
            result += (root.keys[i],)
    return result


def leaf_paths(root: Node | None) -> tuple[Path, ...]:
    """Paths of every leaf, left to right. In B+ and B* trees these are linked."""
    if root is None:
        return ()
    if root.is_leaf:
        return ((),)
    return tuple((i,) + sub for i, child in enumerate(root.children)
                 for sub in leaf_paths(child))


def leaf_keys(root: Node | None) -> tuple[int, ...]:
    """Keys stored in the leaves, left to right: every key of a B+ or B* tree."""
    if root is None:
        return ()
    return tuple(k for path in leaf_paths(root) for k in node_at(root, path).keys)


def height(root: Node | None) -> int:
    if root is None:
        return 0
    return 1 + (height(root.children[0]) if root.children else 0)
