import pytest
from bstar_support import assert_steps_sound, phases, rules
from helpers import build

from btree_stepper.core import Node, Phase, TreeKind, algorithms_for

BSTAR = algorithms_for(TreeKind.BSTAR)


def _tree():
    return build([10, 20, 30, 40, 50, 60, 70], 4, TreeKind.BSTAR)


def test_registry_entry_is_wired():
    assert BSTAR.range_search is not None
    assert BSTAR.stored_keys(_tree()) == (10, 20, 30, 40, 50, 60, 70)


def test_search_empty_tree():
    op = BSTAR.search(None, 3, rules(4))
    assert phases(op)[-1] is Phase.NOT_FOUND
    assert_steps_sound(op)


def test_search_passes_signpost_and_ends_in_a_leaf():
    op = BSTAR.search(_tree(), 40, rules(4))
    assert phases(op)[-1] is Phase.FOUND
    assert op.steps[-1].focus == (1,)            # the leaf [40 50], not the root
    assert_steps_sound(op)


def test_search_missing_key():
    op = BSTAR.search(_tree(), 45, rules(4))
    assert phases(op)[-1] is Phase.NOT_FOUND
    assert op.after == op.before
    assert_steps_sound(op)


@pytest.mark.parametrize("tree, message", [
    (Node((2, 1)), "sorted"),
    (Node((1, 2, 3, 4, 5)), "too many"),
    (Node((5,), (Node((1,)), Node((5, 6)))), "too few"),
    (Node((5,), (Node((1, 2)), Node((3, 6)))), "signpost"),
    (Node((5,), (Node((1, 2)),)), "one more child"),
    (Node((5,), (Node((1, 2)), Node((7, 9), (Node((5, 6)), Node((7, 8)),
                                              Node((9, 10)))))),
     "same level"),
    (Node(()), "empty"),
])
def test_validate_names_the_broken_rule(tree, message):
    with pytest.raises(AssertionError, match=message):
        BSTAR.validate(tree, rules(4))


def test_validate_accepts_empty_and_valid_trees():
    BSTAR.validate(None, rules(4))
    BSTAR.validate(_tree(), rules(4))
