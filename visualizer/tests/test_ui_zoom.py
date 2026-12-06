"""Zoom and pan in the tree view (issue #60), tested offscreen."""

import os

import pytest

os.environ.setdefault("QT_QPA_PLATFORM", "offscreen")

from PySide6.QtCore import QPoint, QPointF, QRectF, Qt  # noqa: E402
from PySide6.QtGui import QWheelEvent  # noqa: E402
from PySide6.QtWidgets import QApplication  # noqa: E402

from btree_stepper.core import Node, Phase, Rules, Step, TreeKind  # noqa: E402
from btree_stepper.ui import main_window as mw  # noqa: E402
from btree_stepper.ui.layout import CELL_H, LINKED_GAP, SIBLING_GAP, layout_tree  # noqa: E402
from btree_stepper.ui.tree_view import TreeView  # noqa: E402
from btree_stepper.ui.viewport import MAX_FIT_SCALE, MIN_READABLE_SCALE  # noqa: E402

SMALL = Node((20, 40), (Node((10,)), Node((30,)), Node((50, 60))))


@pytest.fixture(scope="module")
def app():
    return QApplication.instance() or QApplication([])


@pytest.fixture
def view(app):
    v = TreeView()
    v.resize(900, 500)
    v.show()
    app.processEvents()
    yield v
    v.close()


def wide_tree(leaves: int = 80) -> Node:
    """A two-level tree far too wide to fit the window at a readable scale."""
    kids = tuple(Node((i * 10, i * 10 + 1)) for i in range(leaves))
    return Node(tuple(i * 10 for i in range(1, leaves)), kids)


def scale_of(view: TreeView) -> float:
    return view.transform().m11()


def visible(view: TreeView) -> QRectF:
    return view.mapToScene(view.viewport().rect()).boundingRect()


def node_rect(tree: Node, path, gap: float) -> QRectF:
    box = layout_tree(tree, gap)[path]
    return QRectF(box.x, box.y, box.width, CELL_H)


def show(view: TreeView, tree: Node, rules: Rules | None = None, **kwargs) -> None:
    view.show_step(Step(tree=tree, phase=Phase.CHECK, title="t", detail="d", **kwargs),
                   rules or Rules(3))


# ---- automatic fit -----------------------------------------------------------

def test_small_tree_fits_the_window_as_before(view):
    show(view, SMALL, focus=(1,))
    rect, port = view.sceneRect(), view.viewport().rect()
    expected = min(port.width() / rect.width(), port.height() / rect.height(), MAX_FIT_SCALE)
    assert scale_of(view) == pytest.approx(expected)
    assert visible(view).contains(view.scene().itemsBoundingRect())


def test_large_tree_stays_readable(view):
    show(view, wide_tree(), focus=(0,))
    assert scale_of(view) == pytest.approx(MIN_READABLE_SCALE)


@pytest.mark.parametrize("path", [(0,), (40,), (79,)])
def test_large_tree_follows_the_focused_node(view, path):
    tree = wide_tree()
    show(view, tree, focus=path)
    assert visible(view).contains(node_rect(tree, path, SIBLING_GAP))


def test_group_nodes_are_kept_in_view_with_the_focus(view):
    tree = wide_tree()
    show(view, tree, focus=(50,), group=((49,), (50,), (51,)))
    for path in ((49,), (50,), (51,)):
        assert visible(view).contains(node_rect(tree, path, SIBLING_GAP))


def test_large_tree_scrolls(view):
    show(view, wide_tree(), focus=(0,))
    assert view.horizontalScrollBar().maximum() > 0


# ---- manual zoom ---------------------------------------------------------------

def test_zoom_buttons_change_the_scale(view):
    show(view, SMALL)
    start = scale_of(view)
    view.zoom_bar.zoom_in_btn.click()
    assert scale_of(view) > start
    view.zoom_bar.zoom_out_btn.click()
    view.zoom_bar.zoom_out_btn.click()
    assert scale_of(view) < start


def test_zoom_label_shows_the_percentage(view):
    show(view, SMALL)
    assert view.zoom_bar.label.text() == f"{round(scale_of(view) * 100)}%"


def test_zoom_out_can_show_a_whole_large_tree(view):
    show(view, wide_tree(), focus=(0,))
    for _ in range(15):
        view.zoom_bar.zoom_out_btn.click()
    assert visible(view).contains(view.scene().itemsBoundingRect())


def test_manual_zoom_is_kept_across_steps_and_follows_the_focus(view):
    tree = wide_tree()
    show(view, tree, focus=(0,))
    view.zoom_bar.zoom_in_btn.click()
    zoomed = scale_of(view)
    show(view, tree, focus=(79,))
    assert scale_of(view) == pytest.approx(zoomed)
    assert visible(view).contains(node_rect(tree, (79,), SIBLING_GAP))


def test_fit_returns_to_automatic(view):
    show(view, SMALL)
    automatic = scale_of(view)
    view.zoom_bar.zoom_in_btn.click()
    view.zoom_bar.fit_btn.click()
    assert scale_of(view) == pytest.approx(automatic)
    assert not view.is_zoomed


def test_mouse_wheel_zooms(view, app):
    show(view, SMALL)
    start = scale_of(view)
    centre = QPointF(view.viewport().rect().center())
    event = QWheelEvent(centre, view.mapToGlobal(centre), QPoint(0, 0), QPoint(0, 120),
                        Qt.MouseButton.NoButton, Qt.KeyboardModifier.NoModifier,
                        Qt.ScrollPhase.NoScrollPhase, False)
    view.wheelEvent(event)
    assert scale_of(view) > start
    assert view.is_zoomed


def test_drag_pans_the_view(view):
    assert view.dragMode() == TreeView.DragMode.ScrollHandDrag


def test_changing_the_rules_returns_to_automatic(view):
    show(view, SMALL, Rules(3))
    view.zoom_bar.zoom_in_btn.click()
    show(view, SMALL, Rules(4))
    assert not view.is_zoomed


def test_zoom_on_an_empty_view_does_not_fail(view):
    view.show_step(None)
    view.zoom_bar.zoom_in_btn.click()
    view.zoom_bar.fit_btn.click()


# ---- the case from the issue -------------------------------------------------

def test_120_keys_at_order_3_stay_readable_at_every_step(app):
    """B+ tree, order 3, keys 1..120, then step through the last insert."""
    window = mw.MainWindow()
    window.show()
    app.processEvents()
    try:
        window.input_bar.kind_box.setCurrentIndex(list(TreeKind).index(TreeKind.BPLUS))
        for start in range(1, 121, 30):
            window.run_operation("insert", " ".join(map(str, range(start, start + 30))))
        view = window.tree_view
        window._move(window.timeline.goto(len(window.timeline.operations) - 1, 0))
        while True:
            step = window.timeline.current_step
            assert scale_of(view) >= MIN_READABLE_SCALE - 1e-9
            if step.focus is not None:
                assert visible(view).contains(node_rect(step.tree, step.focus, LINKED_GAP))
            if not window.timeline.can_go_forward:
                break
            window._move(window.timeline.forward())
    finally:
        window.close()
