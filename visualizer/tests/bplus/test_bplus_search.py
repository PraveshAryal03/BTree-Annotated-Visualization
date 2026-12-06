"""B+ tree search never stops at a signpost."""

from bplus_checks import assert_operation_contract, phases
from helpers import build

from btree_stepper.core import Node, Phase, Rules, TreeKind, algorithms_for, node_at

RULES = Rules(3, TreeKind.BPLUS)
search = algorithms_for(TreeKind.BPLUS).search
TREE = Node((20,), (Node((10,)), Node((20, 30))))


def test_search_for_a_signpost_value_reaches_the_leaf():
    op = search(TREE, 20, RULES)
    assert op.steps[-1].phase is Phase.FOUND
    assert op.steps[-1].focus == (1,) and op.steps[-1].compare_index == 0
    assert any("only a signpost" in s.title for s in op.steps)
    assert_operation_contract(op)


def test_found_step_says_how_this_differs_from_a_b_tree():
    assert "B-tree" in search(TREE, 20, RULES).steps[-1].detail


def test_search_never_changes_the_tree():
    op = search(TREE, 30, RULES)
    assert op.before is TREE and op.after is TREE and op.keys == (30,)


def test_missing_key_ends_at_a_leaf():
    op = search(TREE, 15, RULES)
    assert phases(op)[-1] is Phase.NOT_FOUND
    assert op.steps[-1].focus == (0,)
    assert_operation_contract(op)


def test_empty_tree():
    op = search(None, 5, RULES)
    assert phases(op) == [Phase.NOT_FOUND] and op.after is None
    assert_operation_contract(op)


def test_every_stored_key_is_found_in_a_leaf():
    tree = build(range(10, 210, 10), 4, TreeKind.BPLUS)
    rules = Rules(4, TreeKind.BPLUS)
    for key in range(10, 210, 10):
        last = search(tree, key, rules).steps[-1]
        assert last.phase is Phase.FOUND
        assert node_at(tree, last.focus).is_leaf
