"""Check that a tree follows every B+ tree rule. Used by tests and the registry."""

from __future__ import annotations

from ..node import Node
from ..steps import Rules


def validate(tree: Node | None, rules: Rules) -> None:
    """Raise AssertionError naming the first node that breaks a B+ tree rule."""
    if tree is None:
        return
    leaf_depths: set[int] = set()
    _check(tree, rules, 0, leaf_depths, None, None)
    assert len(leaf_depths) == 1, "all leaves must be on the same level"


def _check(node: Node, rules: Rules, depth: int, leaf_depths: set[int],
           low: int | None, high: int | None) -> None:
    """``low`` and ``high`` are the signposts on either side of this subtree."""
    _check_limits(node, rules, is_root=depth == 0)
    _check_order(node, low, high)
    if node.is_leaf:
        leaf_depths.add(depth)
        return
    assert len(node.children) == len(node.keys) + 1, \
        f"{node.label()} needs exactly one more child than keys"
    bounds = (low,) + node.keys + (high,)
    for i, child in enumerate(node.children):
        _check(child, rules, depth + 1, leaf_depths, bounds[i], bounds[i + 1])


def _check_limits(node: Node, rules: Rules, is_root: bool) -> None:
    least = 1 if is_root else rules.min_keys
    assert len(node.keys) >= least, f"{node.label()} has too few keys"
    assert len(node.keys) <= rules.max_keys, f"{node.label()} has too many keys"


def _check_order(node: Node, low: int | None, high: int | None) -> None:
    assert list(node.keys) == sorted(set(node.keys)), \
        f"{node.label()} keys must be sorted and unique"
    for key in node.keys:
        assert low is None or key >= low, \
            f"{node.label()} has {key}, smaller than the signpost {low} on its left"
        assert high is None or key < high, \
            f"{node.label()} has {key}, not smaller than the signpost {high} on its right"
