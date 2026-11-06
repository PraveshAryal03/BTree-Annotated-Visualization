"""Random inserts then deletes across every order and several seeds."""

import random

import pytest

from bplus_checks import assert_operation_contract, internal_keys
from btree_stepper.core import Rules, TreeKind, algorithms_for, leaf_keys, leaf_paths, node_at
from helpers import assert_valid

ALGORITHMS = algorithms_for(TreeKind.BPLUS)


def check(op, rules, expected):
    assert_operation_contract(op)
    assert_valid(op.after, rules)
    assert leaf_keys(op.after) == tuple(sorted(expected))
    firsts = {node_at(op.after, p).keys[0] for p in leaf_paths(op.after)[1:]}
    assert set(internal_keys(op.after)) == firsts, "every signpost starts a leaf"


@pytest.mark.parametrize("seed", [1, 7, 42])
@pytest.mark.parametrize("order", range(3, 8))
def test_insert_then_delete_everything(order, seed):
    rng = random.Random(seed * 1000 + order)
    rules = Rules(order, TreeKind.BPLUS)
    keys = rng.sample(range(1000), 200)
    tree = None
    present: set[int] = set()
    for key in keys:
        op = ALGORITHMS.insert(tree, key, rules)
        present.add(key)
        check(op, rules, present)
        tree = op.after
    for key in rng.sample(keys, len(keys)):
        op = ALGORITHMS.delete(tree, key, rules)
        present.remove(key)
        check(op, rules, present)
        tree = op.after
    assert tree is None
