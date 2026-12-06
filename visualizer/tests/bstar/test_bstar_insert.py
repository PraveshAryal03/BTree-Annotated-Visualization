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


def test_first_key_becomes_a_root_leaf():
    op = BSTAR.insert(None, 7, rules(4))
    assert op.after == Node((7,))
    assert_steps_sound(op)


def test_duplicate_is_rejected_and_tree_unchanged():
    tree = build([10, 20, 30], 4, TreeKind.BSTAR)
    op = BSTAR.insert(tree, 20, rules(4))
    assert op.after == tree
    assert_steps_sound(op)


def test_order_4_scripted_demo():
    r = rules(4)
    tree = build([10, 20, 30, 40], 4, TreeKind.BSTAR)
    assert tree == Node((10, 20, 30, 40))       # the root may hold 4 keys

    tree = BSTAR.insert(tree, 50, r).after
    assert tree.keys == (30,)
    assert leaves(tree) == ((10, 20), (30, 40, 50))

    op = BSTAR.insert(tree, 60, r)
    assert Phase.REDISTRIBUTE in phases(op)
    assert op.after.keys == (40,)
    assert leaves(op.after) == ((10, 20, 30), (40, 50, 60))

    op = BSTAR.insert(op.after, 70, r)
    assert Phase.SPLIT_2_TO_3 in phases(op)
    assert op.after.keys == (40, 60)
    assert leaves(op.after) == ((10, 20, 30), (40, 50), (60, 70))


def test_redistribute_creates_no_node():
    tree = build([10, 20, 30, 40, 50], 4, TreeKind.BSTAR)
    op = BSTAR.insert(tree, 60, rules(4))
    assert count_nodes(op.after) == count_nodes(tree)


def test_split_2_to_3_adds_one_node_and_keeps_all_three_two_thirds_full():
    r = rules(4)
    tree = build([10, 20, 30, 40, 50, 60], 4, TreeKind.BSTAR)
    op = BSTAR.insert(tree, 70, r)
    assert count_nodes(op.after) == count_nodes(tree) + 1
    _assert_three_results_full(op, r)


def _assert_three_results_full(op, r):
    results = [s for s in op.steps
               if s.phase is Phase.SPLIT_2_TO_3 and len(s.group) == 3]
    assert results, "a 2->3 split must show its three result nodes"
    for step in results:
        for path in step.group:
            assert len(node_at(step.tree, path).keys) >= r.min_keys


@pytest.mark.parametrize("order", range(3, 8))
@pytest.mark.parametrize("seed", range(3))
def test_random_inserts_stay_valid(order, seed):
    r = rules(order)
    keys = random.Random(seed).sample(range(1000), 200)
    tree = None
    for i, key in enumerate(keys):
        op = BSTAR.insert(tree, key, r)
        _check_insert(op, tree, r)
        tree = op.after
        assert_valid(tree, r)
        assert leaf_keys(tree) == tuple(sorted(keys[:i + 1]))


def _check_insert(op, before, r):
    assert_steps_sound(op)
    assert_signposts_are_real(op.after)
    grew = count_nodes(op.after) - count_nodes(before)
    splits = [s for s in op.steps
              if s.phase is Phase.SPLIT_2_TO_3 and len(s.group) == 3]
    root_splits = [s for s in op.steps if s.phase is Phase.SPLIT]
    if before is None:
        assert grew == 1
        return
    # 2->3 adds one node, a root split 1->2 adds two (a half and a new root),
    # and a redistribution adds none.
    assert grew == len(splits) + 2 * len(root_splits)
    if splits:
        _assert_three_results_full(op, r)


COPIES_COST_MORE = pytest.mark.xfail(strict=True, reason=(
    "B+ layout: every key sits in a leaf AND ~1 in 3 is copied up as a "
    "signpost, so at small orders the copies outweigh the fuller nodes. "
    "The B* tree should be compared with the B+ tree, which shares its layout."))


@pytest.mark.parametrize("order", [pytest.param(4, marks=COPIES_COST_MORE),
                                   pytest.param(5, marks=COPIES_COST_MORE), 6, 7])
def test_bstar_uses_no_more_nodes_than_a_btree(order):
    keys = random.Random(order).sample(range(10_000), 500)
    bstar = build(keys, order, TreeKind.BSTAR)
    btree = build(keys, order, TreeKind.BTREE)
    assert count_nodes(bstar) <= count_nodes(btree)


@pytest.mark.parametrize("order", range(3, 8))
def test_bstar_uses_fewer_nodes_than_a_bplus_tree(order):
    """Same layout, so this isolates what 2->3 splits and redistribution buy."""
    keys = random.Random(order).sample(range(10_000), 500)
    bstar = build(keys, order, TreeKind.BSTAR)
    bplus = build(keys, order, TreeKind.BPLUS)
    assert count_nodes(bstar) < count_nodes(bplus)


def _fill(tree, r):
    """Average share of capacity used by the non-root nodes."""
    sizes = [len(n.keys) for child in tree.children for n in _walk(child)]
    return sum(sizes) / (len(sizes) * r.max_keys)


def _walk(node):
    yield node
    for child in node.children:
        yield from _walk(child)


@pytest.mark.parametrize("order", range(4, 8))
def test_bstar_nodes_are_fuller_than_btree_nodes(order):
    keys = random.Random(order).sample(range(10_000), 500)
    bstar = _fill(build(keys, order, TreeKind.BSTAR), rules(order))
    btree = _fill(build(keys, order, TreeKind.BTREE), rules(order))
    assert bstar >= 2 / 3
    assert bstar > btree


def test_narration_contrasts_with_the_btree():
    r = rules(4)
    tree = build([10, 20, 30, 40, 50], 4, TreeKind.BSTAR)
    for key, phase in ((60, Phase.REDISTRIBUTE), (70, Phase.SPLIT_2_TO_3)):
        op = BSTAR.insert(tree, key, r)
        text = " ".join(s.detail for s in op.steps if s.phase is phase)
        assert "B-tree" in text
        tree = op.after
