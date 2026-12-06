"""Zoom limits and which nodes to keep in view: pure math, no Qt."""

import pytest

from btree_stepper.core import Node, Phase, Step
from btree_stepper.ui.layout import CELL_H, layout_tree
from btree_stepper.ui.viewport import (MAX_FIT_SCALE, MAX_ZOOM, MIN_READABLE_SCALE,
                                       MIN_ZOOM, Rect, auto_scale, fit_scale,
                                       focus_region, step_zoom)

TREE = Node((20, 40), (Node((10,)), Node((30,)), Node((50, 60))))


def step(**kwargs) -> Step:
    return Step(tree=TREE, phase=Phase.CHECK, title="t", detail="d", **kwargs)


# ---- scale -------------------------------------------------------------------

def test_fit_scale_matches_the_old_fit_for_small_trees():
    assert fit_scale(Rect(0, 0, 400, 200), 1000, 500) == MAX_FIT_SCALE   # never blown up
    assert fit_scale(Rect(0, 0, 1000, 250), 500, 500) == pytest.approx(0.5)


def test_fit_scale_of_an_empty_rect_is_one():
    assert fit_scale(Rect(0, 0, 0, 0), 500, 500) == 1.0


def test_auto_scale_never_drops_below_readable():
    huge = Rect(0, 0, 20_000, 600)
    assert fit_scale(huge, 1000, 500) < MIN_READABLE_SCALE
    assert auto_scale(huge, 1000, 500) == MIN_READABLE_SCALE


def test_auto_scale_is_the_fit_when_the_tree_is_readable():
    small = Rect(0, 0, 600, 300)
    assert auto_scale(small, 1000, 500) == fit_scale(small, 1000, 500)


def test_step_zoom_multiplies_and_clamps():
    assert step_zoom(1.0, 1) > 1.0
    assert step_zoom(1.0, -1) < 1.0
    assert step_zoom(step_zoom(1.0, 1), -1) == pytest.approx(1.0)
    assert step_zoom(1.0, 100) == MAX_ZOOM
    assert step_zoom(1.0, -100) == MIN_ZOOM


# ---- region to keep in view --------------------------------------------------

def test_rect_union_and_center():
    a, b = Rect(0, 0, 10, 10), Rect(20, 5, 10, 10)
    u = a.union(b)
    assert (u.x, u.y, u.right, u.bottom) == (0, 0, 30, 15)
    assert u.center == (15, 7.5)


def test_no_region_without_focus_or_group():
    assert focus_region(layout_tree(TREE), step(), 1000, 1000) is None


def test_region_covers_the_focused_node_and_the_arrow_above_it():
    boxes = layout_tree(TREE)
    region = focus_region(boxes, step(focus=(2,)), 1000, 1000, arrow_room=50)
    box = boxes[(2,)]
    assert region.x <= box.x and region.right >= box.x + box.width
    assert region.y <= box.y - 50 and region.bottom >= box.y + CELL_H


def test_region_includes_group_nodes_when_they_fit():
    boxes = layout_tree(TREE)
    region = focus_region(boxes, step(focus=(1,), group=((0,), (2,))), 1000, 1000)
    assert region.x <= boxes[(0,)].x
    assert region.right >= boxes[(2,)].x + boxes[(2,)].width


def test_region_keeps_only_the_focus_when_the_group_is_too_wide():
    boxes = layout_tree(TREE)
    focus = boxes[(1,)]
    region = focus_region(boxes, step(focus=(1,), group=((0,), (2,))), focus.width + 20, 1000)
    assert region.x >= boxes[(0,)].x + boxes[(0,)].width
    assert region.right <= boxes[(2,)].x


def test_region_from_group_alone_when_there_is_no_focus():
    boxes = layout_tree(TREE)
    region = focus_region(boxes, step(group=((0,), (1,))), 1000, 1000)
    assert region.x <= boxes[(0,)].x and region.right >= boxes[(1,)].x


def test_paths_missing_from_the_layout_are_ignored():
    boxes = layout_tree(TREE)
    assert focus_region(boxes, step(focus=(9,)), 1000, 1000) is None
