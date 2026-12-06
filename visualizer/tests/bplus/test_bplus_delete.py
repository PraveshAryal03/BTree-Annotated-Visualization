"""B+ tree delete: leaf removal, straight-across borrow, signpost-only merge."""

import random

import pytest
from bplus_checks import assert_operation_contract, internal_keys, steps_in
from helpers import assert_valid, build

from btree_stepper.core import Node, Phase, Rules, TreeKind, algorithms_for

ORDER3 = Rules(3, TreeKind.BPLUS)
ORDER5 = Rules(5, TreeKind.BPLUS)
delete = algorithms_for(TreeKind.BPLUS).delete


def leaf(*keys):
    return Node(tuple(keys))


def run(tree, key, rules):
    op = delete(tree, key, rules)
    assert_operation_contract(op)
    assert_valid(op.after, rules)
    return op


def test_empty_tree_and_missing_key_change_nothing():
    assert delete(None, 5, ORDER3).steps[-1].phase is Phase.NOT_FOUND
    tree = build([10, 20, 30], 3, TreeKind.BPLUS)
    op = run(tree, 15, ORDER3)
    assert op.after is tree and op.steps[-1].phase is Phase.NOT_FOUND


def test_removing_the_last_key_empties_the_tree():
    op = delete(leaf(10), 10, ORDER3)
    assert op.after is None
    assert_operation_contract(op)


def test_simple_removal_needs_no_repair():
    tree = Node((30,), (leaf(10, 20, 25), leaf(30, 40)))
    op = run(tree, 25, ORDER5)
    assert op.after == Node((30,), (leaf(10, 20), leaf(30, 40)))
    assert "B-tree" in steps_in(op, Phase.REMOVE)[0].detail


def test_borrow_from_left_updates_the_signpost():
    tree = Node((40,), (leaf(10, 20, 30), leaf(40, 50)))
    op = run(tree, 50, ORDER5)
    assert op.after == Node((30,), (leaf(10, 20), leaf(30, 40)))
    borrows = steps_in(op, Phase.BORROW)
    assert set(borrows[0].group) >= {(0,), (1,)}
    assert ((1,), 0) in borrows[0].marked
    assert any("signpost" in s.title and ((), 0) in s.marked for s in borrows)
    assert any("B-tree" in s.detail for s in borrows)


def test_borrow_from_right_updates_the_signpost():
    tree = Node((30,), (leaf(10, 20), leaf(30, 40, 50)))
    op = run(tree, 10, ORDER5)
    assert op.after == Node((40,), (leaf(20, 30), leaf(40, 50)))
    assert set(steps_in(op, Phase.BORROW)[0].group) >= {(0,), (1,)}


def test_left_sibling_is_tried_first():
    tree = Node((30, 60), (leaf(10, 20, 25), leaf(30, 40), leaf(60, 70, 80)))
    op = run(tree, 40, ORDER5)
    assert op.after == Node((25, 60), (leaf(10, 20), leaf(25, 30), leaf(60, 70, 80)))


def test_borrow_step_snapshots_key_move_before_signpost_update():
    tree = Node((40,), (leaf(10, 20, 30), leaf(40, 50)))
    first, second = steps_in(run(tree, 50, ORDER5), Phase.BORROW)
    assert first.tree == Node((40,), (leaf(10, 20), leaf(30, 40)))
    assert second.tree == Node((30,), (leaf(10, 20), leaf(30, 40)))


@pytest.mark.parametrize("tree, key, parent, rules", [
    (Node((40,), (leaf(10, 20, 30), leaf(40, 50))), 50, (), ORDER5),
    (Node((30,), (leaf(10, 20), leaf(30, 40, 50))), 10, (), ORDER5),
    (Node((50,), (Node((20,), (leaf(10), leaf(20, 25))), Node((70,), (leaf(50), leaf(70))))),
     10, (0,), ORDER3),
], ids=["from-left", "from-right", "parent-below-the-root"])
def test_borrow_flags_the_stale_signpost_until_the_next_step(tree, key, parent, rules):
    moved, updated = steps_in(run(tree, key, rules), Phase.BORROW)
    assert moved.warn == (parent,)
    assert "is now out of date; the next step fixes it." in moved.detail
    assert updated.warn == ()


def test_leaf_merge_removes_the_signpost_instead_of_pulling_it_down():
    tree = Node((20, 30), (leaf(10), leaf(20), leaf(30)))
    op = run(tree, 20, ORDER3)
    assert op.after == Node((30,), (leaf(10), leaf(30)))
    merges = steps_in(op, Phase.MERGE)
    assert merges[0].group == ((0,), (1,)) and merges[0].warn == ((1,),)
    assert any("B-tree" in s.detail and "signpost" in s.detail for s in merges)


def test_merging_the_last_two_leaves_collapses_the_root():
    tree = Node((20,), (leaf(10), leaf(30)))
    op = run(tree, 30, ORDER3)
    assert op.after == leaf(10)
    assert any("only child" in s.title for s in op.steps)


def test_stale_signpost_is_replaced_as_its_own_step():
    tree = Node((20,), (leaf(10), leaf(20, 30)))
    op = run(tree, 20, ORDER3)
    assert op.after == Node((30,), (leaf(10), leaf(30)))
    update = next(s for s in op.steps if "signpost" in s.title.lower()
                  and "20" in s.title and "30" in s.title)
    assert update.focus == () and update.marked == (((), 0),)
    assert (1,) in update.group


def test_stale_signpost_higher_up_uses_smallest_key_of_right_subtree():
    tree = Node((30,), (
        Node((20,), (leaf(10), leaf(20))),
        Node((40,), (leaf(30, 35), leaf(40))),
    ))
    op = run(tree, 30, ORDER3)
    assert op.after.keys == (35,)
    assert 30 not in internal_keys(op.after)


def test_internal_borrow_from_right_rotates_through_the_parent():
    tree = Node((50,), (
        Node((20,), (leaf(10), leaf(20))),
        Node((70, 90), (leaf(50), leaf(70), leaf(90))),
    ))
    op = run(tree, 10, ORDER3)
    assert op.after == Node((70,), (
        Node((50,), (leaf(20), leaf(50))),
        Node((90,), (leaf(70), leaf(90))),
    ))


def test_internal_borrow_from_left_rotates_through_the_parent():
    tree = Node((50,), (
        Node((20, 30), (leaf(10), leaf(20), leaf(30))),
        Node((70,), (leaf(50), leaf(70))),
    ))
    op = run(tree, 70, ORDER3)
    assert op.after == Node((30,), (
        Node((20,), (leaf(10), leaf(20))),
        Node((50,), (leaf(30), leaf(50))),
    ))
    assert any("like a B-tree" in s.detail for s in steps_in(op, Phase.BORROW))


def test_internal_merge_pulls_the_separator_down_and_shrinks_the_tree():
    tree = Node((30,), (
        Node((20,), (leaf(10), leaf(20))),
        Node((40,), (leaf(30), leaf(40))),
    ))
    op = run(tree, 10, ORDER3)
    assert op.after == Node((30, 40), (leaf(20), leaf(30), leaf(40)))
    assert any("comes down" in s.detail and "like a B-tree" in s.detail
               for s in steps_in(op, Phase.MERGE))
    assert any("only child" in s.title for s in op.steps)


def test_borrow_step_warns_that_the_signpost_is_stale():
    tree = build([10, 20, 30, 40], 3, TreeKind.BPLUS)
    op = run(tree, 20, ORDER3)
    borrow = steps_in(op, Phase.BORROW)[0]
    assert () in borrow.warn
    assert "signpost 30 above is now out of date" in borrow.detail


def _all_delete_steps(order):
    rng = random.Random(order)
    keys = rng.sample(range(1, 300), 60)
    rules = Rules(order, TreeKind.BPLUS)
    tree = build(keys, order, TreeKind.BPLUS)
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
