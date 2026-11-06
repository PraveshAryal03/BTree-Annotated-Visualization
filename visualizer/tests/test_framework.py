"""The shared contract: rules per tree kind, leaf helpers, signpost walk, registry."""

import pytest

from btree_stepper.core import (ALGORITHMS, Node, Operation, Phase, Rules, TreeKind,
                                leaf_keys, leaf_paths)
from btree_stepper.core.descend import descend
from btree_stepper.core.steps import Recorder
from helpers import assert_valid, build

# order: (B/B+ max, B/B+ min, B* max, B* min, B* root max)
LIMITS = {
    3: (2, 1, 2, 1, 2),
    4: (3, 1, 3, 2, 4),
    5: (4, 2, 4, 2, 4),
    6: (5, 2, 5, 3, 6),
    7: (6, 3, 6, 4, 8),
}


@pytest.mark.parametrize("order", sorted(LIMITS))
def test_key_limits_per_kind(order):
    b_max, b_min, s_max, s_min, s_root = LIMITS[order]
    for kind in (TreeKind.BTREE, TreeKind.BPLUS):
        rules = Rules(order, kind)
        assert (rules.max_keys, rules.min_keys, rules.root_max_keys) == (b_max, b_min, b_max)
    star = Rules(order, TreeKind.BSTAR)
    assert (star.max_keys, star.min_keys, star.root_max_keys) == (s_max, s_min, s_root)


def test_signposts_and_summary_follow_kind():
    assert not Rules(3).uses_signposts
    assert Rules(3, TreeKind.BPLUS).uses_signposts
    assert Rules(3, TreeKind.BSTAR).uses_signposts
    assert "signposts" in Rules(4, TreeKind.BPLUS).summary()
    assert "two-thirds" in Rules(4, TreeKind.BSTAR).summary()
    assert "signpost" not in Rules(4).summary()


@pytest.mark.parametrize("order", [2, 8])
def test_order_out_of_range(order):
    with pytest.raises(ValueError):
        Rules(order, TreeKind.BSTAR)


def test_leaf_helpers_go_left_to_right():
    tree = Node((20, 40), (Node((10,)), Node((20, 30)), Node((40, 50))))
    assert leaf_paths(tree) == ((0,), (1,), (2,))
    assert leaf_keys(tree) == (10, 20, 30, 40, 50)
    assert leaf_paths(Node((5,))) == ((),)
    assert leaf_paths(None) == () and leaf_keys(None) == ()


def test_equal_signpost_keeps_walking_right():
    tree = Node((20,), (Node((10,)), Node((20, 30))))
    rec = Recorder()
    found = descend(rec, tree, 20, "find", equal_goes_right=True)
    assert found.path == (1,) and found.found_index == 0
    steps = rec.freeze()
    assert any("only a signpost" in s.title for s in steps)
    assert any("RIGHT of the signpost 20" in s.detail for s in steps)


def test_b_tree_walk_stops_at_equal_internal_key():
    tree = Node((20,), (Node((10,)), Node((30,))))
    found = descend(Recorder(), tree, 20, "find")
    assert found.path == () and found.found_index == 0


def test_operation_name_shows_every_key():
    assert Operation("insert", (5,), None, None, ()).name == "Insert 5"
    assert Operation("range", (10, 40), None, None, ()).name == "Range 10–40"


def test_every_kind_is_registered():
    assert set(ALGORITHMS) == set(TreeKind)


@pytest.mark.parametrize("kind", [TreeKind.BPLUS, TreeKind.BSTAR])
@pytest.mark.parametrize("name", ["insert", "delete", "search"])
def test_stubs_leave_tree_unchanged(kind, name):
    """Until the real modules land, B+ and B* explain and change nothing."""
    algorithms = ALGORITHMS[kind]
    if getattr(algorithms, name).__module__ != "btree_stepper.core.stubs":
        pytest.skip(f"{kind.value} {name} is implemented")
    tree = Node((1,))
    op = getattr(algorithms, name)(tree, 7, Rules(3, kind))
    assert op.after is tree and op.keys == (7,)
    assert op.steps[-1].phase is Phase.DONE
    assert "not implemented yet" in op.steps[-1].title


def test_b_tree_registry_entry_builds_valid_trees():
    rules = Rules(4)
    tree = build(range(1, 40, 3), order=4)
    assert_valid(tree, rules)
    assert ALGORITHMS[TreeKind.BTREE].stored_keys(tree) == tuple(range(1, 40, 3))


def test_validator_names_the_broken_node():
    too_full = Node((1, 2, 3))
    with pytest.raises(AssertionError, match=r"\[1 \| 2 \| 3\] has too many keys"):
        assert_valid(too_full, Rules(3))
    lopsided = Node((5,), (Node((1,)), Node((7,), (Node((6,)), Node((8,))))))
    with pytest.raises(AssertionError, match="same level"):
        assert_valid(lopsided, Rules(3))
