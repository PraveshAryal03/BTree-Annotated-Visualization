"""Check that a tree follows every B* tree rule. Used by tests and the registry."""

from __future__ import annotations

from ..node import Node, leaf_keys
from ..steps import Rules


def validate(tree: Node | None, rules: Rules) -> None:
    """Raise AssertionError naming the first node that breaks a B* tree rule."""
    if tree is None:
        return
    keys = leaf_keys(tree)
    assert list(keys) == sorted(set(keys)), "leaf keys must be sorted and unique"
    leaf_depths: set[int] = set()
    _check(tree, rules, 0, leaf_depths, (None, None))
    assert len(leaf_depths) == 1, "all leaves must be on the same level"


def _check(node: Node, rules: Rules, depth: int, leaf_depths: set[int],
           bounds: tuple[int | None, int | None]) -> None:
    is_root = depth == 0
    assert node.keys, f"empty node found at depth {depth}"
    limit = rules.root_max_keys if is_root else rules.max_keys
    where = "the root" if is_root else "a node"
    assert len(node.keys) <= limit, \
        f"{node.label()} has too many keys for {where} (limit {limit})"
    if not is_root:
        assert len(node.keys) >= rules.min_keys, \
            f"{node.label()} has too few keys (minimum {rules.min_keys})"
    assert list(node.keys) == sorted(set(node.keys)), \
        f"{node.label()}: keys must be sorted and unique"
    low, high = bounds
    assert all((low is None or k >= low) and (high is None or k < high)
               for k in node.keys), \
        f"{node.label()} breaks the signpost ordering of its parent"
    if node.is_leaf:
        leaf_depths.add(depth)
        return
    assert len(node.children) == len(node.keys) + 1, \
        f"{node.label()} needs exactly one more child than keys"
    edges = (low,) + node.keys + (high,)
    for i, child in enumerate(node.children):
        _check(child, rules, depth + 1, leaf_depths, (edges[i], edges[i + 1]))

