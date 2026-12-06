"""Smoke tests for the Qt window, run without showing a real window."""
import os
from itertools import pairwise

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
    for a, b in pairwise(kids):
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


def _dark_palette():
    """What macOS dark mode hands a Qt app: light text on dark windows."""
    from PySide6.QtGui import QColor, QPalette
    palette = QPalette()
    for role in (QPalette.ColorRole.WindowText, QPalette.ColorRole.Text):
        palette.setColor(role, QColor("#ffffff"))
    for role in (QPalette.ColorRole.Window, QPalette.ColorRole.Base):
        palette.setColor(role, QColor("#1e1e1e"))
    return palette


def _dark_pixels(panel, label) -> int:
    """Dark pixels inside ``label``'s area of the panel as actually drawn."""
    image = panel.grab().toImage()
    area = label.geometry()
    return sum(1 for x in range(area.left(), area.right())
               for y in range(area.top(), area.bottom())
               if image.pixelColor(x, y).lightness() < 100)


@pytest.mark.parametrize("step", [None, "real"])
def test_narration_text_is_readable_in_dark_mode(app, step):
    """Regression: in macOS dark mode the title and detail were white on white."""
    from btree_stepper.core import Phase, Step
    from btree_stepper.ui.narration_panel import NarrationPanel
    old_palette, old_style = app.palette(), app.style().name()
    app.setStyle("Fusion")                    # as in __main__.py
    app.setPalette(_dark_palette())
    panel = NarrationPanel()
    panel.resize(900, 220)
    if step:
        step = Step(tree=Node((1,)), phase=Phase.INSERT, title="Put 1 into the leaf",
                    detail="New keys are always added to a leaf.")
    panel.show_step(step, "Operation 1 of 1")
    panel.show()
    app.processEvents()
    try:
        assert _dark_pixels(panel, panel._title) > 0, "title text is invisible on the white panel"
        assert _dark_pixels(panel, panel._detail) > 0, "detail text is invisible on the white panel"
    finally:
        panel.close()
        app.setPalette(old_palette)
        app.setStyle(old_style)


def test_skip_to_end_jumps_to_the_last_step_of_the_last_operation(window):
    """Regression: with several keys, Skip only finished the current operation."""
    window.run_operation("insert", "10 20 30")
    window.nav.end_btn.click()
    t = window.timeline
    assert t.op_index == 2
    assert t.step_index == len(t.operations[2].steps) - 1
    assert not t.can_go_forward
    assert t.current_step.tree == t.latest_tree


def test_skip_to_end_works_after_revisiting_an_old_operation(window):
    window.run_operation("insert", "10 20 30")
    window.sidebar.step_chosen.emit(0, 0)
    window.nav.end_btn.click()
    assert window.timeline.op_index == 2 and not window.timeline.can_go_forward


def test_skip_to_end_is_disabled_once_at_the_last_step(window):
    window.run_operation("insert", "10 20")
    assert window.nav.end_btn.isEnabled()
    window.nav.end_btn.click()
    assert not window.nav.end_btn.isEnabled()
    window.nav.back_btn.click()
    assert window.nav.end_btn.isEnabled()


def test_restart_jumps_to_the_first_step_of_the_first_operation(window):
    """Regression: Restart only went back to the start of the current operation."""
    window.run_operation("insert", "10 20 30")
    window.nav.end_btn.click()
    window.nav.restart_btn.click()
    t = window.timeline
    assert (t.op_index, t.step_index) == (0, 0)
    assert not t.can_go_back
    assert len(t.operations) == 3, "Restart replays; it must not erase the history"
    assert t.latest_tree == t.operations[2].after


def test_restart_is_disabled_at_the_first_step_and_empty_tree(window):
    assert not window.nav.restart_btn.isEnabled()
    window.run_operation("insert", "10 20")
    assert not window.nav.restart_btn.isEnabled()
    window.nav.next_btn.click()
    assert window.nav.restart_btn.isEnabled()
    window.nav.restart_btn.click()
    assert not window.nav.restart_btn.isEnabled()
