"""UI for three tree kinds, tested with hand-made steps (no B+ / B* core needed)."""

import os
from dataclasses import replace

import pytest

os.environ.setdefault("QT_QPA_PLATFORM", "offscreen")

from PySide6.QtWidgets import QApplication  # noqa: E402

from btree_stepper.core import (Node, Operation, Phase, Rules, Step,  # noqa: E402
                                TreeKind, algorithms_for)
from btree_stepper.ui import main_window as mw  # noqa: E402
from btree_stepper.ui import theme  # noqa: E402
from btree_stepper.ui.tree_view import TreeView  # noqa: E402

TREE = Node((20, 40), (Node((10,)), Node((20, 30)), Node((40, 50))))


@pytest.fixture(scope="module")
def app():
    return QApplication.instance() or QApplication([])


@pytest.fixture
def window(app):
    w = mw.MainWindow()
    yield w
    w.close()


def scene_colors(view: TreeView) -> set[str]:
    """Every fill and outline colour currently drawn, as lowercase hex."""
    colors = set()
    for item in view.scene().items():
        for getter in ("brush", "pen"):
            if hasattr(item, getter):
                colors.add(getattr(item, getter)().color().name())
    return colors


def fake_range_search(tree, low, high, rules):
    step = Step(tree=tree, phase=Phase.COLLECT, title="Collect 20", detail="In range.",
                focus=(1,), link=((0,), (1,)), found=(20, 30))
    return Operation("range", (low, high), tree, tree, (step,))


# ---- tree view ---------------------------------------------------------------

@pytest.mark.parametrize("kind", list(TreeKind))
def test_every_kind_draws_a_rich_step(app, kind):
    step = Step(tree=TREE, phase=Phase.REDISTRIBUTE, title="t", detail="d", focus=(1,),
                group=((1,), (2,)), link=((1,), (2,)), marked=(((2,), 0),), warn=((0,),))
    view = TreeView()
    view.show_step(step, Rules(4, kind))
    assert view.scene().items()
    assert theme.GROUP in scene_colors(view)


def test_signpost_fill_and_leaf_links_only_when_kind_uses_them(app):
    step = Step(tree=TREE, phase=Phase.START, title="t", detail="d")
    view = TreeView()
    view.show_step(step, Rules(4))
    plain = scene_colors(view)
    view.show_step(step, Rules(4, TreeKind.BPLUS))
    linked = scene_colors(view)
    assert theme.SIGNPOST not in plain and theme.LINK not in plain
    assert theme.SIGNPOST in linked and theme.LINK in linked


def test_followed_link_is_highlighted(app):
    step = Step(tree=TREE, phase=Phase.LEAF_HOP, title="t", detail="d", link=((0,), (1,)))
    view = TreeView()
    view.show_step(step, Rules(4, TreeKind.BPLUS))
    assert theme.FOCUS in scene_colors(view)


def test_occupancy_bars_only_for_b_star(app):
    step = Step(tree=TREE, phase=Phase.START, title="t", detail="d")
    view = TreeView()
    view.show_step(step, Rules(4, TreeKind.BPLUS))
    assert theme.OCCUPANCY_TRACK not in scene_colors(view)
    view.show_step(step, Rules(4, TreeKind.BSTAR))
    colors = scene_colors(view)
    assert theme.OCCUPANCY_TRACK in colors
    assert theme.OCCUPANCY_LOW in colors      # [10] is below the B* minimum of 2


def test_wide_b_star_root_is_drawn(app):
    root = Node(tuple(range(1, 9)))           # 8 keys: allowed for a B* root at order 7
    view = TreeView()
    view.show_step(Step(tree=root, phase=Phase.START, title="t", detail="d"),
                   Rules(7, TreeKind.BSTAR))
    assert view.sceneRect().width() > 8 * 40


# ---- main window -------------------------------------------------------------

def test_switching_kind_on_empty_tree(window):
    window.input_bar.kind_box.setCurrentIndex(window.input_bar.kind_box.findData(TreeKind.BSTAR))
    assert window.timeline.rules.kind is TreeKind.BSTAR
    assert window.windowTitle() == "B* tree Step-by-Step Visualizer"
    assert "two-thirds" in window.narration._rules.text()
    assert window.input_bar._order_hint.text() == "(max 2 keys per node)"  # order 3: same
    window.input_bar.order_box.setCurrentIndex(1)                         # order 4
    assert window.input_bar._order_hint.text() == "(max 3 keys per node, root up to 4)"


def test_switching_kind_keeps_order(window):
    window.input_bar.order_box.setCurrentIndex(2)            # order 5
    window.input_bar.kind_box.setCurrentIndex(1)             # B+ tree
    assert window.timeline.rules == Rules(5, TreeKind.BPLUS)


def test_declining_kind_switch_keeps_tree(window, monkeypatch):
    window.run_operation("insert", "10 20")
    monkeypatch.setattr(window, "_confirm", lambda question: False)
    window.input_bar.kind_box.setCurrentIndex(2)
    assert window.timeline.rules.kind is TreeKind.BTREE
    assert window.input_bar.kind_box.currentData() is TreeKind.BTREE
    assert len(window.timeline.operations) == 2


def test_accepting_kind_switch_resets_tree(window, monkeypatch):
    window.run_operation("insert", "10 20")
    monkeypatch.setattr(window, "_confirm", lambda question: True)
    window.input_bar.kind_box.setCurrentIndex(1)
    assert window.timeline.rules.kind is TreeKind.BPLUS
    assert window.timeline.operations == ()


def test_operations_use_the_selected_kind(window):
    window.input_bar.kind_box.setCurrentIndex(1)             # B+ tree
    window.run_operation("insert", "7")
    op = window.timeline.current_operation
    expected = algorithms_for(TreeKind.BPLUS).insert(None, 7, Rules(3, TreeKind.BPLUS))
    assert op == expected


def test_range_disabled_without_range_search(window, monkeypatch):
    real = mw.algorithms_for(window.timeline.rules.kind)
    monkeypatch.setattr(mw, "algorithms_for",
                        lambda kind: replace(real, range_search=None))
    window.run_operation("insert", "10 20 30")
    assert not window.input_bar.range_btn.isEnabled()
    window.run_range("10 20")                                # ignored, no crash
    assert len(window.timeline.operations) == 3


def test_range_search_runs_and_shows_results(window, monkeypatch):
    real = algorithms_for(TreeKind.BTREE)
    with_range = replace(real, range_search=fake_range_search)
    monkeypatch.setattr(mw, "algorithms_for", lambda kind: with_range)
    window.run_operation("insert", "10 20 30")
    assert window.input_bar.range_btn.isEnabled()
    window.input_bar.range_edit.setText("15 35")
    window.input_bar.range_btn.click()
    op = window.timeline.current_operation
    assert op.kind == "range" and op.keys == (15, 35)
    assert window.sidebar.history.item(3).text() == "4. Range 15–35"
    assert not window.narration.found_label.isHidden()
    assert "20, 30" in window.narration.found_label.text()


def test_bad_range_shows_error(window, monkeypatch):
    real = algorithms_for(TreeKind.BTREE)
    monkeypatch.setattr(mw, "algorithms_for",
                        lambda kind: replace(real, range_search=fake_range_search))
    window.run_operation("insert", "10")
    window.run_range("40 10")
    assert "smaller number first" in window.input_bar.error_label.text()
    assert len(window.timeline.operations) == 1


def test_welcome_names_the_kind(window):
    window.input_bar.kind_box.setCurrentIndex(1)
    assert "B+ tree" in window.narration._title.text()
    assert not window.narration.signpost_swatch.isHidden()


@pytest.mark.parametrize("kind", list(TreeKind))
def test_every_kind_has_range_search(kind):
    assert mw.algorithms_for(kind).range_search is not None
