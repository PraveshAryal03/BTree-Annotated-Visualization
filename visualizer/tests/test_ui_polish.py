"""UI polish and accessibility (#61): one theme, one font, keyboard shortcuts,
highlights that don't rely on colour alone, and WCAG AA text contrast."""

import os
from pathlib import Path

import pytest

os.environ.setdefault("QT_QPA_PLATFORM", "offscreen")

from PySide6.QtCore import Qt  # noqa: E402
from PySide6.QtGui import QColor, QPalette  # noqa: E402
from PySide6.QtTest import QTest  # noqa: E402
from PySide6.QtWidgets import QApplication, QGraphicsRectItem  # noqa: E402

from btree_stepper.core import Node, Phase, Rules, Step  # noqa: E402
from btree_stepper.ui import theme  # noqa: E402
from btree_stepper.ui.main_window import MainWindow  # noqa: E402
from btree_stepper.ui.tree_view import TreeView  # noqa: E402

UI_SRC = Path(__file__).parents[1] / "src" / "btree_stepper"
WCAG_AA = 4.5


@pytest.fixture(scope="module")
def app():
    return QApplication.instance() or QApplication([])


@pytest.fixture
def window(app):
    w = MainWindow()
    w.show()
    QTest.qWaitForWindowExposed(w)
    w.activateWindow()
    yield w
    w.close()


def _contrast(fg: str, bg: str) -> float:
    def luminance(hex_color: str) -> float:
        c = QColor(hex_color)
        channels = [v / 255 for v in (c.red(), c.green(), c.blue())]
        lin = [v / 12.92 if v <= 0.03928 else ((v + 0.055) / 1.055) ** 2.4 for v in channels]
        return 0.2126 * lin[0] + 0.7152 * lin[1] + 0.0722 * lin[2]
    hi, lo = sorted((luminance(fg), luminance(bg)), reverse=True)
    return (hi + 0.05) / (lo + 0.05)


# ---- font and theme ---------------------------------------------------------

def test_no_hardcoded_windows_only_font():
    hits = [p.name for p in UI_SRC.rglob("*.py") if "Segoe" in p.read_text(encoding="utf-8")]
    assert hits == []


def test_theme_font_keeps_size_and_weight(app):
    font = theme.font(15, bold=True)
    assert font.pointSize() == 15 and font.bold()
    assert not theme.font(12).bold()


def test_app_uses_one_light_palette_even_in_dark_mode(app):
    theme.apply(app)
    palette = app.palette()
    assert palette.color(QPalette.ColorRole.Window).lightness() > 200
    assert palette.color(QPalette.ColorRole.Base).lightness() > 200
    assert palette.color(QPalette.ColorRole.WindowText).lightness() < 80


# ---- contrast ---------------------------------------------------------------

@pytest.mark.parametrize("phase", list(Phase))
def test_badge_text_meets_wcag_aa(phase):
    assert _contrast("#ffffff", theme.PHASE_COLORS[phase]) >= WCAG_AA


@pytest.mark.parametrize("fill", [theme.NODE_FILL, theme.SIGNPOST, theme.COMPARE,
                                  theme.MARKED, theme.PANEL, theme.BACKGROUND,
                                  theme.FOCUS_FILL, theme.WARN_FILL, theme.FOUND_FILL])
def test_key_text_meets_wcag_aa(fill):
    assert _contrast(theme.TEXT, fill) >= WCAG_AA


@pytest.mark.parametrize("color", [theme.MUTED_TEXT, theme.ERROR_TEXT, theme.FOCUS,
                                   theme.WARN])
def test_coloured_text_meets_wcag_aa(color):
    for bg in (theme.BACKGROUND, theme.PANEL):
        assert _contrast(color, bg) >= WCAG_AA


# ---- not colour alone -------------------------------------------------------

def _rects_with(view, color: str) -> list:
    return [i for i in view.scene().items()
            if isinstance(i, QGraphicsRectItem) and i.pen().color() == QColor(color)]


def test_broken_node_has_a_double_outline_not_just_a_red_one(app):
    view = TreeView()
    tree = Node((20,), (Node((10,)), Node((30,))))
    view.show_step(Step(tree=tree, phase=Phase.CHECK, title="t", detail="d",
                        warn=((1,),)), Rules(3))
    assert len(_rects_with(view, theme.WARN)) == 2


def test_compared_and_marked_cells_have_different_border_styles(app):
    view = TreeView()
    view.show_step(Step(tree=Node((10, 20)), phase=Phase.CHECK, title="t", detail="d",
                        focus=(), compare_index=0, marked=(((), 1),)), Rules(3))
    compare = _rects_with(view, theme.COMPARE_BORDER)
    marked = _rects_with(view, theme.MARKED_BORDER)
    assert compare and marked
    assert compare[0].pen().style() != marked[0].pen().style()


def test_arrow_label_sits_above_tree_lines(app):
    view = TreeView()
    tree = Node((20,), (Node((10,)), Node((30,))))
    view.show_step(Step(tree=tree, phase=Phase.MOVE, title="t", detail="d",
                        focus=(1,), edge_to=(1,)), Rules(3))
    items = view.scene().items()
    label = next(i for i in items if getattr(i, "text", lambda: "")() == "working here")
    lines = [i for i in items if i.type() == 6]   # QGraphicsLineItem
    assert lines and all(label.zValue() > line.zValue() for line in lines)


# ---- done step --------------------------------------------------------------

def test_done_step_shows_the_rules_summary_once(window):
    window.run_operation("insert", "10")
    window.nav.end_btn.click()
    assert window.timeline.current_step.phase is Phase.DONE
    assert not window.narration._rules.isVisible()
    window.nav.restart_btn.click()
    assert window.narration._rules.isVisible()


# ---- keyboard ---------------------------------------------------------------

def test_home_and_end_jump_to_the_start_and_end(window):
    window.run_operation("insert", "10 20 30")
    window.tree_view.setFocus()
    QTest.keyClick(window.tree_view, Qt.Key.Key_End)
    assert not window.timeline.can_go_forward
    QTest.keyClick(window.tree_view, Qt.Key.Key_Home)
    assert not window.timeline.can_go_back


def test_space_toggles_auto_play(window):
    window.run_operation("insert", "10 20")
    window.tree_view.setFocus()
    QTest.keyClick(window.tree_view, Qt.Key.Key_Space)
    assert window.nav.play_btn.isChecked()
    QTest.keyClick(window.tree_view, Qt.Key.Key_Space)
    assert not window.nav.play_btn.isChecked()


def test_shortcuts_do_not_fire_while_typing(window):
    window.run_operation("insert", "10 20 30")
    window.nav.end_btn.click()
    edit = window.input_bar.value_edit
    edit.setFocus()
    QTest.keyClicks(edit, "4 5")
    QTest.keyClick(edit, Qt.Key.Key_Home)
    assert not window.timeline.can_go_forward          # Home moved the cursor only
    assert edit.text() == "4 5" and edit.cursorPosition() == 0
    assert not window.nav.play_btn.isChecked()         # the space was typed


def test_space_still_presses_a_focused_button(window):
    window.run_operation("insert", "10 20 30")
    window.nav.back_btn.setEnabled(True)
    window.nav.end_btn.click()
    window.nav.back_btn.setFocus()
    QTest.keyClick(window.nav.back_btn, Qt.Key.Key_Space)
    QTest.qWait(300)                                     # let the button click finish
    assert window.timeline.can_go_forward               # went back one step
    assert not window.nav.play_btn.isChecked()


def test_space_opens_a_focused_drop_down(window):
    box = window.input_bar.kind_box
    box.setFocus()
    QTest.keyClick(box, Qt.Key.Key_Space)
    assert box.view().isVisible()
    box.hidePopup()
    assert not window.nav.play_btn.isChecked()


def test_buttons_list_their_shortcut_in_the_tooltip(window):
    nav = window.nav
    for button, key in ((nav.next_btn, "→"), (nav.back_btn, "←"),
                        (nav.restart_btn, "Home"), (nav.end_btn, "End"),
                        (nav.play_btn, "Space")):
        assert key in button.toolTip()
