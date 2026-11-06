"""Check that a tree follows every B-tree rule. Used by tests and the registry."""

from __future__ import annotations

from ..node import Node, all_keys
from ..steps import Rules


def validate(tree: Node | None, rules: Rules) -> None:
    """Raise AssertionError naming the first node that breaks a B-tree rule."""
    if tree is None:
        return
    keys = all_keys(tree)
    assert list(keys) == sorted(set(keys)), "keys must be sorted and unique"
    leaf_depths: set[int] = set()
    _check(tree, rules, 0, leaf_depths, is_root=True)
    assert len(leaf_depths) == 1, "all leaves must be on the same level"


def _check(node: Node, rules: Rules, depth: int, leaf_depths: set[int],
           is_root: bool) -> None:
    limit = rules.root_max_keys if is_root else rules.max_keys
    assert len(node.keys) <= limit, f"{node.label()} has too many keys"
    if not is_root:
        assert len(node.keys) >= rules.min_keys, f"{node.label()} has too few keys"
    assert node.keys, "no empty nodes"
    if node.is_leaf:
        leaf_depths.add(depth)
        return
    assert len(node.children) == len(node.keys) + 1, \
        f"{node.label()} needs exactly one more child than keys"
    for child in node.children:
        _check(child, rules, depth + 1, leaf_depths, is_root=False)
