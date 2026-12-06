"""B* range search: same linked-leaf layout as a B+ tree, so the same walk."""

import random

import pytest

from bplus.bplus_checks import assert_operation_contract, steps_in
from btree_stepper.core import Phase, Rules, TreeKind, algorithms_for, height
from helpers import build

range_search = algorithms_for(TreeKind.BSTAR).range_search


def test_bstar_walks_down_once_then_follows_leaf_links():
    rules = Rules(3, TreeKind.BSTAR)
    tree = build(range(10, 210, 10), 3, TreeKind.BSTAR)
    op = range_search(tree, 20, 150, rules)
    assert len(steps_in(op, Phase.MOVE)) == height(tree) - 1
    assert steps_in(op, Phase.LEAF_HOP)
    assert op.steps[-1].found == tuple(range(20, 160, 10))


@pytest.mark.parametrize("order", range(3, 8))
def test_range_matches_brute_force(order):
    rng = random.Random(11 + order)
    rules = Rules(order, TreeKind.BSTAR)
    keys = rng.sample(range(300), 80)
    tree = build(keys, order, TreeKind.BSTAR)
    for _ in range(25):
        low = rng.randrange(300)
        high = low + rng.randrange(60)
        op = range_search(tree, low, high, rules)
        assert op.steps[-1].found == tuple(sorted(k for k in keys if low <= k <= high))
        assert_operation_contract(op)
