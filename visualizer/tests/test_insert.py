import random

import pytest

from btree_stepper.core import Node, Phase, Rules, all_keys, height, insert
from helpers import assert_valid, build


def test_first_insert_creates_root():
    op = insert(None, 10, Rules(3))
    assert op.after == Node((10,))
    assert op.steps[-1].phase is Phase.DONE


def test_order_3_splits_on_the_third_key():
    """Order 3 = at most 2 keys per node, so the 3rd key causes a split."""
    rules = Rules(3)
    two = build([10, 20], 3)
    assert two == Node((10, 20))

    op = insert(two, 30, rules)
    assert op.after == Node((20,), (Node((10,)), Node((30,))))
    assert any(s.phase is Phase.SPLIT for s in op.steps)


def test_order_5_splits_on_the_fifth_key():
    tree = build([1, 2, 3, 4], 5)
    assert tree == Node((1, 2, 3, 4))
    tree = build([1, 2, 3, 4, 5], 5)
    assert tree.keys == (3,)


def test_insert_between_keys_explains_direction():
    tree = build([40, 20, 60, 80, 70, 10], 3)
    # root [40 | 70] with three children
    assert tree.keys == (40, 70)
    op = insert(tree, 50, Rules(3))
    titles = [s.title for s in op.steps]
    assert "Compare 50 with 40: 50 is bigger" in titles
    assert "Compare 50 with 70: 50 is smaller" in titles
    move = next(s for s in op.steps if s.phase is Phase.MOVE)
    assert "BETWEEN 40 and 70" in move.detail
    assert move.focus == (1,) and move.edge_to == (1,)


def test_compare_steps_point_at_the_node_being_compared():
    tree = build([40, 20, 60, 80, 70, 10], 3)
    op = insert(tree, 50, Rules(3))
    for step in op.steps:
        if step.phase is Phase.COMPARE:
            assert step.focus is not None and step.compare_index is not None
            node = tree
            for i in step.focus:
                node = node.children[i]
            assert step.compare_index < len(node.keys)


def test_duplicate_insert_changes_nothing():
    tree = build([5, 10, 15], 3)
    op = insert(tree, 10, Rules(3))
    assert op.after is tree
    assert "already" in op.steps[-1].title


def test_root_split_grows_height():
    tree = build(range(1, 8), 3)
    assert height(tree) == 3


@pytest.mark.parametrize("order", [3, 4, 5, 6, 7])
def test_random_inserts_keep_tree_valid(order):
    rng = random.Random(order)
    rules = Rules(order)
    tree = None
    inserted = set()
    for _ in range(200):
        k = rng.randint(0, 500)
        op = insert(tree, k, rules)
        for step in op.steps:
            assert step.title and step.detail
        tree = op.after
        inserted.add(k)
        assert_valid(tree, rules)
    assert set(all_keys(tree)) == inserted


def test_rules_reject_bad_order():
    with pytest.raises(ValueError):
        Rules(2)
    with pytest.raises(ValueError):
        Rules(8)
