"""Which decorations each tree kind gets: signposts, leaf links, occupancy bars."""

import pytest

from btree_stepper.core import Node, Rules, TreeKind
from btree_stepper.ui import decor

LEAF = Node((10,))
TREE = Node((20, 40), (Node((10,)), Node((20, 30)), Node((40, 50, 60))))


@pytest.mark.parametrize("kind, expected", [
    (TreeKind.BTREE, False), (TreeKind.BPLUS, True), (TreeKind.BSTAR, True)])
def test_internal_keys_are_signposts_only_in_leaf_trees(kind, expected):
    rules = Rules(4, kind)
    assert decor.is_signpost(rules, TREE) is expected
    assert decor.is_signpost(rules, LEAF) is False


def test_leaf_links_join_neighbours_left_to_right():
    links = decor.leaf_links(Rules(4, TreeKind.BPLUS), TREE)
    assert links == (((0,), (1,)), ((1,), (2,)))


def test_no_leaf_links_for_b_tree_single_leaf_or_empty():
    assert decor.leaf_links(Rules(4), TREE) == ()
    assert decor.leaf_links(Rules(4, TreeKind.BPLUS), LEAF) == ()
    assert decor.leaf_links(Rules(4, TreeKind.BPLUS), None) == ()


def test_occupancy_only_for_b_star():
    assert decor.occupancy(Rules(4), TREE, ()) is None
    assert decor.occupancy(Rules(4, TreeKind.BPLUS), TREE, (1,)) is None


def test_b_star_occupancy_for_child_and_root():
    rules = Rules(4, TreeKind.BSTAR)          # max 3, min 2, root max 4
    full = decor.occupancy(rules, TREE, (2,))
    assert (full.keys, full.capacity, full.minimum) == (3, 3, 2)
    assert full.fill == 1.0 and full.ok and full.minimum_mark == pytest.approx(2 / 3)

    short = decor.occupancy(rules, TREE, (0,))
    assert short.keys == 1 and not short.ok   # below the 2/3 minimum

    root = decor.occupancy(rules, TREE, ())
    assert (root.capacity, root.minimum, root.minimum_mark) == (4, 0, None)
    assert root.fill == 0.5 and root.ok


def test_linked_trees_get_a_wider_sibling_gap():
    from btree_stepper.ui.layout import LINKED_GAP, SIBLING_GAP, layout_tree
    plain, linked = layout_tree(TREE), layout_tree(TREE, LINKED_GAP)
    gap = linked[(1,)].x - (linked[(0,)].x + linked[(0,)].width)
    assert gap == pytest.approx(LINKED_GAP) and LINKED_GAP > SIBLING_GAP
    assert plain[(1,)].x - (plain[(0,)].x + plain[(0,)].width) == pytest.approx(SIBLING_GAP)


def test_overfull_node_caps_the_bar_and_is_not_ok():
    rules = Rules(3, TreeKind.BSTAR)          # max 2
    occ = decor.occupancy(rules, Node((1,), (Node((0,)), Node((1, 2, 3)))), (1,))
    assert occ.fill == 1.0 and not occ.ok
