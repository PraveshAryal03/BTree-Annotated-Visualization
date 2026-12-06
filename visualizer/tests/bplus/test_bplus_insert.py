"""B+ tree insert: the key stays in the leaf and only a copy goes up."""

import pytest
from bplus_checks import assert_operation_contract, steps_in
from helpers import assert_valid, build

from btree_stepper.core import Node, Phase, Rules, TreeKind, algorithms_for

RULES = Rules(3, TreeKind.BPLUS)
insert = algorithms_for(TreeKind.BPLUS).insert


def test_first_key_becomes_a_leaf_root():
    op = insert(None, 10, RULES)
    assert op.after == Node((10,))
    assert op.steps[0].phase is Phase.INSERT
    assert_operation_contract(op)


def test_order_3_leaf_split_copies_the_key_up():
    tree = build([10, 20], 3, TreeKind.BPLUS)
    op = insert(tree, 30, RULES)
    assert op.after == Node((20,), (Node((10,)), Node((20, 30))))
    assert_operation_contract(op)


def test_copy_up_step_is_explained_against_a_b_tree():
    op = insert(build([10, 20], 3, TreeKind.BPLUS), 30, RULES)
    copy = steps_in(op, Phase.COPY_UP)[0]
    assert "20" in copy.title and "copy" in copy.title.lower()
    assert "B-tree" in copy.detail and "20" in copy.detail
    assert set(copy.group) >= {(0,), (1,)}
    assert ((), 0) in copy.marked


def test_overflow_is_warned_before_the_split():
    op = insert(build([10, 20], 3, TreeKind.BPLUS), 30, RULES)
    warning = next(s for s in op.steps if s.warn)
    assert warning.warn == ((),) and "[10 | 20 | 30]" in warning.title


def test_even_overflow_splits_at_len_over_two():
    tree = build([10, 20, 30, 40], 4, TreeKind.BPLUS)
    assert tree == Node((30,), (Node((10, 20)), Node((30, 40))))


def test_leaf_split_below_the_root_adds_a_signpost_to_the_parent():
    tree = build([10, 20, 30, 40], 3, TreeKind.BPLUS)
    assert tree == Node((20, 30), (Node((10,)), Node((20,)), Node((30, 40))))


def test_internal_split_moves_the_middle_key_up():
    tree = build([10, 20, 30, 40], 3, TreeKind.BPLUS)
    op = insert(tree, 50, RULES)
    assert op.after == Node((30,), (
        Node((20,), (Node((10,)), Node((20,)))),
        Node((40,), (Node((30,)), Node((40, 50)))),
    ))
    moved = [s for s in steps_in(op, Phase.SPLIT) if "moves up" in s.title]
    assert moved and "like a B-tree" in moved[0].detail
    assert_operation_contract(op)
    assert_valid(op.after, RULES)


def test_internal_split_below_the_root_keeps_the_tree_valid():
    tree = build(range(10, 130, 10), 3, TreeKind.BPLUS)
    assert_valid(tree, RULES)
    assert len(tree.children) >= 2 and not tree.children[0].is_leaf


def test_duplicate_is_rejected_with_a_clear_step():
    tree = build([10, 20, 30], 3, TreeKind.BPLUS)
    op = insert(tree, 20, RULES)
    assert op.after is tree
    assert "already" in op.steps[-1].title
    assert op.steps[-1].focus == (1,)
    assert_operation_contract(op)


@pytest.mark.parametrize("key", [5, 25, 35])
def test_new_key_lands_in_sorted_order(key):
    tree = build([10, 20, 30], 4, TreeKind.BPLUS)
    op = insert(tree, key, Rules(4, TreeKind.BPLUS))
    assert algorithms_for(TreeKind.BPLUS).stored_keys(op.after) == \
        tuple(sorted((10, 20, 30, key)))
