"""Smoke tests for the Qt window, run without showing a real window."""

import os

import pytest

os.environ.setdefault("QT_QPA_PLATFORM", "offscreen")

from PySide6.QtWidgets import QApplication  # noqa: E402

from btree_stepper.core import Node  # noqa: E402
from btree_stepper.ui.layout import CELL_W, SIBLING_GAP, layout_tree  # noqa: E402
from btree_stepper.ui.main_window import MainWindow  # noqa: E402


@pytest.fixture(scope="module")
def app():
    return QApplication.instance() or QApplication([])


@pytest.fixture
def window(app):
    w = MainWindow()
    yield w
    w.close()


def test_layout_children_do_not_overlap():
    tree = Node((20, 40), (Node((10,)), Node((30,)), Node((50, 60))))
    boxes = layout_tree(tree)
    kids = [boxes[(i,)] for i in range(3)]
    for a, b in zip(kids, kids[1:]):
        assert a.x + a.width + SIBLING_GAP <= b.x + 0.001
    assert boxes[()].width == 2 * CELL_W
    assert layout_tree(None) == {}


def test_insert_then_step_through(window):
    window.run_operation("insert", "10 20 30")
    t = window.timeline
    assert len(t.operations) == 3
    assert (t.op_index, t.step_index) == (0, 0)
    while window.nav.next_btn.isEnabled():
        window.nav.next_btn.click()
    assert window.timeline.latest_tree.keys == (20,)
    assert not window.nav.next_btn.isEnabled()


def test_insert_after_going_back_works(window):
    """Regression for the old GUI: go back to step 1, then insert."""
    window.run_operation("insert", "10 20 30")
    window._move(window.timeline.goto(0, 0))
    window.run_operation("insert", "40")
    t = window.timeline
    assert len(t.operations) == 4 and t.op_index == 3
    assert t.current_operation.before == t.operations[2].after


def test_bad_input_shows_error(window):
    window.run_operation("insert", "abc")
    assert "not a whole number" in window.input_bar.error_label.text()
    assert window.timeline.operations == ()


def test_order_change_on_empty_tree(window):
    window.input_bar.order_box.setCurrentIndex(2)  # order 5
    assert window.timeline.rules.order == 5


def test_sidebar_click_jumps(window):
    window.run_operation("insert", "5 6")
    window.sidebar.history.setCurrentRow(1)
    assert window.timeline.op_index == 1
    window.sidebar.steps.setCurrentRow(1)
    assert window.timeline.step_index == 1


def test_every_phase_has_a_badge_colour():
    from btree_stepper.core import Phase
    from btree_stepper.ui.theme import PHASE_COLORS
    assert set(PHASE_COLORS) == set(Phase)


def test_autoplay_stops_at_end(window):
    window.run_operation("insert", "1")
    window.nav.play_btn.setChecked(True)
    for _ in range(20):
        window._auto_step()
    assert not window.nav.play_btn.isChecked()
