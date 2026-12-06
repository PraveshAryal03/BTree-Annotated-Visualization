"""B-tree range search: visit only the subtrees that can hold the range,
climbing back up between them (a B-tree has no leaf links)."""
import random
from itertools import pairwise

import pytest
from bplus.bplus_checks import assert_operation_contract, steps_in
from helpers import build

from btree_stepper.core import Node, Phase, Rules, TreeKind, algorithms_for

RULES = Rules(3)
range_search = algorithms_for(TreeKind.BTREE).range_search


def test_btree_is_registered_for_range_search():
    assert range_search is not None


def test_small_example_collects_keys_in_order():
    tree = build([10, 20, 30, 40, 50], 3)
    op = range_search(tree, 15, 45, RULES)
    assert op.kind == "range" and op.keys == (15, 45) and op.after is tree
    assert op.steps[-1].found == (20, 30, 40)
    assert op.steps[-1].phase is Phase.DONE
    assert_operation_contract(op)


def test_found_grows_one_key_per_collect_step():
    tree = build(range(10, 110, 10), 3)
    collects = steps_in(range_search(tree, 30, 60, RULES), Phase.COLLECT)
    assert [s.found for s in collects] == [(30,), (30, 40), (30, 40, 50), (30, 40, 50, 60)]
    assert all(s.marked and s.compare_index is not None for s in collects)


def test_walk_climbs_back_up_and_says_why():
    tree = Node((20,), (Node((10,)), Node((30,))))
    op = range_search(tree, 5, 35, RULES)
    assert op.steps[-1].found == (10, 20, 30)
    ups = [s for s in op.steps if s.title.startswith("Climb back up")]
    assert ups and ups[0].focus == ()
    assert "leaf links" in ups[0].detail
    assert "B+ tree" in op.steps[-1].detail


def test_subtrees_outside_the_range_are_skipped():
    tree = Node((20, 40), (Node((10,)), Node((30,)), Node((50,))))
    op = range_search(tree, 25, 35, RULES)
    visited = {s.focus for s in op.steps if s.phase is Phase.MOVE}
    assert (0,) not in visited and (2,) not in visited
    assert op.steps[-1].found == (30,)


def test_stops_at_first_key_past_high():
    tree = Node((20,), (Node((10,)), Node((30, 40))))
    op = range_search(tree, 5, 15, RULES)
    stop = next(s for s in op.steps if "past the end" in s.title)
    assert stop.focus == () and stop.compare_index == 0
    assert op.steps[-1].found == (10,)


def test_nothing_in_range():
    tree = build([10, 20, 30], 3)
    assert range_search(tree, 11, 12, RULES).steps[-1].phase is Phase.NOT_FOUND
    op = range_search(tree, 90, 95, RULES)
    assert op.steps[-1].phase is Phase.NOT_FOUND and op.steps[-1].found == ()
    assert_operation_contract(op)


def test_empty_tree_and_backwards_range():
    op = range_search(None, 1, 5, RULES)
    assert op.steps[-1].phase is Phase.NOT_FOUND
    assert_operation_contract(op)
    with pytest.raises(ValueError, match="larger"):
        range_search(None, 5, 1, RULES)


@pytest.mark.parametrize("order", range(3, 8))
def test_range_matches_brute_force(order):
    rng = random.Random(7 + order)
    rules = Rules(order)
    keys = rng.sample(range(300), 80)
    tree = build(keys, order)
    for _ in range(25):
        low = rng.randrange(300)
        high = low + rng.randrange(60)
        op = range_search(tree, low, high, rules)
        assert op.steps[-1].found == tuple(sorted(k for k in keys if low <= k <= high))
        assert "(s)" not in "".join(s.title + s.detail for s in op.steps)
        assert_operation_contract(op)


def test_single_node_tree_skips_then_collects():
    op = range_search(Node((10, 20, 30)), 15, 30, RULES)
    assert op.steps[-1].found == (20, 30)
    skip = steps_in(op, Phase.COMPARE)[0]
    assert skip.title == "Skip 10: smaller than 15" and "pass over it" in skip.detail
    assert "one node" in op.steps[-1].detail


@pytest.mark.parametrize("order", range(3, 8))
def test_never_repeats_a_step_word_for_word(order):
    rng = random.Random(order)
    keys = rng.sample(range(300), 60)
    tree = build(keys, order)
    for low in range(0, 300, 37):
        steps = range_search(tree, low, low + 50, Rules(order)).steps
        for before, after in pairwise(steps):
            assert (before.title, before.detail) != (after.title, after.detail)
