"""B+ tree range search: one walk down, then slide along the leaf links."""

import random

import pytest

from bplus_checks import assert_operation_contract, steps_in
from btree_stepper.core import (Node, Phase, Rules, TreeKind, algorithms_for, height,
                                leaf_paths)
from helpers import build

RULES = Rules(3, TreeKind.BPLUS)
range_search = algorithms_for(TreeKind.BPLUS).range_search


def test_order_3_example_collects_20_and_30():
    tree = build([10, 20, 30], 3, TreeKind.BPLUS)
    op = range_search(tree, 15, 35, RULES)
    assert op.kind == "range" and op.keys == (15, 35) and op.name == "Range 15–35"
    assert op.steps[-1].found == (20, 30)
    assert op.after is tree
    assert_operation_contract(op)


def test_found_grows_one_key_per_collect_step():
    tree = build(range(10, 110, 10), 3, TreeKind.BPLUS)
    collects = steps_in(range_search(tree, 30, 60, RULES), Phase.COLLECT)
    assert [s.found for s in collects] == [(30,), (30, 40), (30, 40, 50), (30, 40, 50, 60)]
    assert all(s.marked and s.compare_index is not None for s in collects)


def test_only_one_walk_down_and_the_final_step_says_so():
    tree = build(range(10, 210, 10), 3, TreeKind.BPLUS)
    op = range_search(tree, 20, 150, RULES)
    assert len(steps_in(op, Phase.MOVE)) == height(tree) - 1
    assert "one" in op.steps[-1].detail and "B-tree" in op.steps[-1].detail
    assert op.steps[-1].phase is Phase.DONE


def test_leaf_hops_follow_neighbouring_links():
    tree = build(range(10, 110, 10), 3, TreeKind.BPLUS)
    hops = steps_in(range_search(tree, 20, 90, RULES), Phase.LEAF_HOP)
    leaves = leaf_paths(tree)
    assert hops
    for hop in hops:
        start, end = hop.link
        assert leaves.index(end) == leaves.index(start) + 1
        assert hop.focus == end and set(hop.group) == {start, end}


def test_scan_stops_at_first_key_past_high():
    tree = Node((20, 40), (Node((10,)), Node((20, 30)), Node((40, 50))))
    op = range_search(tree, 20, 25, RULES)
    assert op.steps[-1].found == (20,)
    assert not steps_in(op, Phase.LEAF_HOP)
    stop = next(s for s in op.steps if "past" in s.title)
    assert stop.focus == (1,) and stop.compare_index == 1


def test_narration_stays_true_when_nothing_is_read_or_hopped():
    tree = Node((20, 40), (Node((10,)), Node((20, 30)), Node((40, 50))))
    within_one_leaf = range_search(tree, 20, 25, RULES)
    assert "leaf links did" not in within_one_leaf.steps[-1].detail
    collect = steps_in(within_one_leaf, Phase.COLLECT)[0]
    assert "20 to 25" in collect.detail
    hop = steps_in(range_search(tree, 15, 25, RULES), Phase.LEAF_HOP)[0]
    assert "read all" not in hop.detail


def test_low_above_every_key_in_its_leaf_hops_to_the_next_leaf():
    tree = Node((20,), (Node((10,)), Node((20, 30))))
    op = range_search(tree, 15, 20, RULES)
    assert len(steps_in(op, Phase.LEAF_HOP)) == 1 and op.steps[-1].found == (20,)


def test_low_past_the_last_key_finds_nothing():
    tree = build([10, 20, 30], 3, TreeKind.BPLUS)
    op = range_search(tree, 90, 95, RULES)
    assert op.steps[-1].phase is Phase.NOT_FOUND and op.steps[-1].found == ()
    assert_operation_contract(op)


def test_gap_between_keys_finds_nothing():
    tree = build([10, 20, 30], 3, TreeKind.BPLUS)
    assert range_search(tree, 11, 12, RULES).steps[-1].phase is Phase.NOT_FOUND


def test_empty_tree_and_single_value_range():
    op = range_search(None, 1, 5, RULES)
    assert op.steps[-1].phase is Phase.NOT_FOUND and op.keys == (1, 5)
    assert_operation_contract(op)
    tree = build([10, 20, 30], 3, TreeKind.BPLUS)
    assert range_search(tree, 20, 20, RULES).steps[-1].found == (20,)


def test_backwards_range_is_refused():
    with pytest.raises(ValueError, match="larger"):
        range_search(None, 5, 1, RULES)


@pytest.mark.parametrize("order", range(3, 8))
def test_range_matches_brute_force(order):
    rng = random.Random(42 + order)
    rules = Rules(order, TreeKind.BPLUS)
    keys = rng.sample(range(300), 80)
    tree = build(keys, order, TreeKind.BPLUS)
    for _ in range(25):
        low = rng.randrange(300)
        high = low + rng.randrange(60)
        op = range_search(tree, low, high, rules)
        assert op.steps[-1].found == tuple(sorted(k for k in keys if low <= k <= high))
        assert_operation_contract(op)
