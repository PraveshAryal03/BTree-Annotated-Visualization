import random

import pytest
from bstar_support import (
    assert_signposts_are_real,
    assert_steps_sound,
    count_nodes,
    leaves,
    phases,
    rules,
)
from helpers import assert_valid, build

from btree_stepper.core import Node, Phase, TreeKind, algorithms_for, node_at
from btree_stepper.core.node import leaf_keys

BSTAR = algorithms_for(TreeKind.BSTAR)


def _demo_tree():
    """Order 4: leaves [10 20] [40 50] [60 70] under the root [40 | 60]."""
    tree = build([10, 20, 30, 40, 50, 60, 70], 4, TreeKind.BSTAR)
    tree = BSTAR.delete(tree, 30, rules(4)).after
    assert leaves(tree) == ((10, 20), (40, 50), (60, 70))
    return tree


def test_delete_from_empty_tree():
    op = BSTAR.delete(None, 5, rules(4))
    assert op.after is None
    assert_steps_sound(op)


def test_delete_missing_key_changes_nothing():
    tree = _demo_tree()
    op = BSTAR.delete(tree, 45, rules(4))
    assert op.after == tree
    assert_steps_sound(op)


def test_deleting_the_last_key_empties_the_tree():
    op = BSTAR.delete(Node((5,)), 5, rules(4))
    assert op.after is None
    assert_steps_sound(op)


def test_stale_signpost_is_replaced():
    tree = build([10, 20, 30, 40, 50, 60, 70], 4, TreeKind.BSTAR)
    op = BSTAR.delete(tree, 40, rules(4))       # 40 is also the root signpost
    assert 40 not in op.after.keys
    assert_signposts_are_real(op.after)
    assert_valid(op.after, rules(4))


def test_borrow_from_sibling():
    tree = build([10, 20, 30, 40, 50, 60, 70], 4, TreeKind.BSTAR)
    op = BSTAR.delete(tree, 50, rules(4))       # [40 50] borrows 30 from the left
    assert Phase.BORROW in phases(op)
    assert leaves(op.after) == ((10, 20), (30, 40), (60, 70))
    assert op.after.keys == (30, 60)
    assert count_nodes(op.after) == count_nodes(tree)


def test_merge_3_to_2_removes_one_node():
    r = rules(4)
    tree = _demo_tree()
    op = BSTAR.delete(tree, 20, r)
    assert Phase.MERGE_3_TO_2 in phases(op)
    assert count_nodes(op.after) == count_nodes(tree) - 1
    assert leaves(op.after) == ((10, 40, 50), (60, 70))
    assert op.after.keys == (60,)
    text = " ".join(s.detail for s in op.steps if s.phase is Phase.MERGE_3_TO_2)
    assert "B-tree" in text and "2→1" in text


def test_merge_2_to_1_under_the_root_shrinks_the_tree():
    r = rules(4)
    tree = BSTAR.delete(_demo_tree(), 20, r).after   # [10 40 50] [60 70]
    tree = BSTAR.delete(tree, 10, r).after
    op = BSTAR.delete(tree, 40, r)
    assert Phase.MERGE in phases(op)
    assert op.after == Node((50, 60, 70))


def test_merge_groups_show_sources_then_results():
    op = BSTAR.delete(_demo_tree(), 20, rules(4))
    groups = [len(s.group) for s in op.steps if s.phase is Phase.MERGE_3_TO_2]
    assert groups == [3, 2]


@pytest.mark.parametrize("order", range(3, 8))
@pytest.mark.parametrize("seed", range(3))
def test_random_inserts_then_delete_everything(order, seed):
    r = rules(order)
    rng = random.Random(100 + seed)
    keys = rng.sample(range(1000), 200)
    tree = build(keys, order, TreeKind.BSTAR)
    remaining = set(keys)
    rng.shuffle(keys)
    for key in keys:
        op = BSTAR.delete(tree, key, r)
        _check_delete(op, tree, r)
        tree = op.after
        remaining.discard(key)
        assert_valid(tree, r)
        assert leaf_keys(tree) == tuple(sorted(remaining))
    assert tree is None


def _check_delete(op, before, r):
    assert_steps_sound(op)
    assert_signposts_are_real(op.after)
    merges = [s for s in op.steps
              if s.phase is Phase.MERGE_3_TO_2 and len(s.group) == 2]
    for step in merges:
        for path in step.group:
            assert len(node_at(step.tree, path).keys) >= r.min_keys
    only_3_to_2 = merges and Phase.MERGE not in phases(op)
    if only_3_to_2:
        assert count_nodes(op.after) == count_nodes(before) - len(merges)
