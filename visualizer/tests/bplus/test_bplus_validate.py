"""The validator names the node that breaks a rule, and the registry entry is real."""

import pytest

from btree_stepper.core import ALGORITHMS, Node, Rules, TreeKind, leaf_keys
from helpers import build

RULES = Rules(3, TreeKind.BPLUS)
validate = ALGORITHMS[TreeKind.BPLUS].validate


def leaf(*keys):
    return Node(tuple(keys))


@pytest.mark.parametrize("tree", [
    None,
    leaf(10),
    Node((20,), (leaf(10), leaf(20, 30))),
])
def test_valid_trees_pass(tree):
    validate(tree, RULES)


@pytest.mark.parametrize("tree, message", [
    (Node(()), r"\[ empty \] has too few keys"),
    (leaf(1, 2, 3), r"\[1 \| 2 \| 3\] has too many keys"),
    (leaf(2, 1), r"\[2 \| 1\] keys must be sorted"),
    (leaf(1, 1), r"\[1 \| 1\] keys must be sorted"),
    (Node((20,), (leaf(10), Node(()))), r"\[ empty \] has too few keys"),
    (Node((20,), (leaf(10),)), r"\[20\] needs exactly one more child"),
    (Node((20,), (leaf(25), leaf(30))), r"\[25\] .*signpost"),
    (Node((20,), (leaf(10), leaf(15))), r"\[15\] .*signpost"),
    (Node((20,), (leaf(20), leaf(30))), r"\[20\] .*signpost"),
    (Node((20,), (leaf(10), Node((30,), (leaf(20), leaf(30))))), r"same level"),
])
def test_broken_trees_are_named(tree, message):
    with pytest.raises(AssertionError, match=message):
        validate(tree, RULES)


def test_registry_points_at_the_real_b_plus_tree():
    entry = ALGORITHMS[TreeKind.BPLUS]
    for function in (entry.insert, entry.delete, entry.search, entry.range_search,
                     entry.validate):
        assert function.__module__.startswith("btree_stepper.core.bplus.")
    assert entry.stored_keys is leaf_keys
    assert entry.stored_keys(build([10, 20, 30], 3, TreeKind.BPLUS)) == (10, 20, 30)
