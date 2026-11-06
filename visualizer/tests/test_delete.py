import random

import pytest

from btree_stepper.core import Node, Phase, Rules, all_keys, delete
from helpers import assert_valid, build


def phases(op):
    return [s.phase for s in op.steps]


def test_delete_from_empty_tree():
    op = delete(None, 5, Rules(3))
    assert op.after is None
    assert op.steps[-1].phase is Phase.NOT_FOUND


def test_delete_missing_key():
    tree = build([10, 20, 30])
    op = delete(tree, 25, Rules(3))
    assert op.after is tree
    assert op.steps[-1].phase is Phase.NOT_FOUND


def test_delete_last_key_empties_tree():
    op = delete(Node((7,)), 7, Rules(3))
    assert op.after is None


def test_delete_from_leaf_no_repair():
    tree = build([10, 20, 30, 40])  # [20] -> [10] [30|40]
    op = delete(tree, 40, Rules(3))
    assert op.after == Node((20,), (Node((10,)), Node((30,))))
    assert Phase.BORROW not in phases(op) and Phase.MERGE not in phases(op)


def test_borrow_from_right_sibling():
    tree = build([10, 20, 30, 40])  # [20] -> [10] [30|40]
    op = delete(tree, 10, Rules(3))
    assert op.after == Node((30,), (Node((20,)), Node((40,))))
    assert Phase.BORROW in phases(op)


def test_merge_shrinks_tree():
    tree = build([10, 20, 30])  # [20] -> [10] [30]
    op = delete(tree, 10, Rules(3))
    assert op.after == Node((20, 30))
    assert Phase.MERGE in phases(op)


def test_delete_internal_key_uses_predecessor():
    tree = build([10, 20, 30, 40, 50])  # [20|40] -> [10] [30] [50]
    op = delete(tree, 40, Rules(3))
    assert 40 not in all_keys(op.after)
    assert any("predecessor" in s.detail for s in op.steps)


@pytest.mark.parametrize("order", [3, 4, 5, 6, 7])
def test_random_deletes_keep_tree_valid(order):
    rng = random.Random(100 + order)
    rules = Rules(order)
    keys = rng.sample(range(1000), 150)
    tree = build(keys, order)
    remaining = set(keys)
    rng.shuffle(keys)
    for k in keys:
        op = delete(tree, k, rules)
        tree = op.after
        remaining.discard(k)
        assert_valid(tree, rules)
        assert set(all_keys(tree)) == remaining
    assert tree is None


def _all_delete_steps(order):
    rng = random.Random(order)
    keys = rng.sample(range(1, 300), 60)
    rules, tree = Rules(order), build(keys, order)
    for key in rng.sample(keys, len(keys)):
        op = delete(tree, key, rules)
        yield from op.steps
        tree = op.after


@pytest.mark.parametrize("order", [3, 4, 5, 6, 7])
def test_delete_narration_has_no_lazy_plurals(order):
    for step in _all_delete_steps(order):
        assert "(s)" not in step.title + step.detail, step.detail


@pytest.mark.parametrize("order", [3, 4, 5, 6, 7])
def test_delete_never_repeats_a_step_word_for_word(order):
    previous = None
    for step in _all_delete_steps(order):
        text = (step.title, step.detail)
        assert text != previous, f"repeated step: {step.title}"
        previous = text


def test_predecessor_walk_names_each_node():
    tree = build(range(10, 300, 10), order=3)     # deep enough for a multi-level walk
    op = delete(tree, tree.keys[0], Rules(3))
    walk = [s for s in op.steps if s.title.startswith("Keep going right")]
    assert len(walk) >= 2
    assert all("[" in s.title for s in walk)
