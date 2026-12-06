"""Main window: wires the controls to the Timeline and redraws on each step."""

from __future__ import annotations

from PySide6.QtCore import Qt, QTimer
from PySide6.QtGui import QKeySequence, QShortcut
from PySide6.QtWidgets import (
    QAbstractButton,
    QApplication,
    QComboBox,
    QMainWindow,
    QMessageBox,
    QSplitter,
    QVBoxLayout,
    QWidget,
)

from btree_stepper.core import Rules, Timeline, TreeKind, algorithms_for
from btree_stepper.core.parsing import parse_keys, parse_range

from .controls import DEFAULT_KIND, DEFAULT_ORDER, InputBar, NavBar
from .narration_panel import NarrationPanel
from .sidebar import Sidebar
from .tree_view import TreeView


def window_title(kind: TreeKind) -> str:
    return f"{kind.value} Step-by-Step Visualizer"


class MainWindow(QMainWindow):
    def __init__(self) -> None:
        super().__init__()
        self.resize(1250, 800)
        self.timeline = Timeline(Rules(DEFAULT_ORDER, DEFAULT_KIND))
        self.setWindowTitle(window_title(DEFAULT_KIND))

        self.input_bar = InputBar()
        self.tree_view = TreeView()
        self.sidebar = Sidebar()
        self.narration = NarrationPanel()
        self.nav = NavBar()
        self._build_layout()
        self._connect()
        self._timer = QTimer(self)
        self._timer.setInterval(self.nav.speed.value())
        self._timer.timeout.connect(self._auto_step)
        self.refresh()

    def _build_layout(self) -> None:
        splitter = QSplitter(Qt.Orientation.Horizontal)
        splitter.addWidget(self.tree_view)
        splitter.addWidget(self.sidebar)
        splitter.setStretchFactor(0, 4)
        splitter.setStretchFactor(1, 1)

        central = QWidget()
        layout = QVBoxLayout(central)
        layout.addWidget(self.input_bar)
        layout.addWidget(splitter, 1)
        layout.addWidget(self.narration)
        layout.addWidget(self.nav)
        self.setCentralWidget(central)
        self.narration.set_rules(self.timeline.rules)

    def _connect(self) -> None:
        self.input_bar.operation_requested.connect(self.run_operation)
        self.input_bar.range_requested.connect(self.run_range)
        self.input_bar.order_changed.connect(self.change_order)
        self.input_bar.kind_changed.connect(self.change_kind)
        self.input_bar.clear_requested.connect(self.clear_tree)
        self.nav.forward.connect(lambda: self._move(self.timeline.forward()))
        self.nav.back.connect(lambda: self._move(self.timeline.back()))
        self.nav.restart.connect(lambda: self._move(self.timeline.to_start()))
        self.nav.to_end.connect(lambda: self._move(self.timeline.to_end()))
        self.nav.play_toggled.connect(self._toggle_play)
        self.nav.speed_changed.connect(lambda ms: self._timer.setInterval(ms))
        self.sidebar.step_chosen.connect(lambda o, s: self._move(self.timeline.goto(o, s)))
        self._add_shortcuts()

    def _add_shortcuts(self) -> None:
        """Arrow keys, Home, End and Space. A text box that has focus keeps
        these keys for itself, so typing is never interrupted."""
        nav = self.nav
        for key, action in ((Qt.Key.Key_Right, nav.next_btn.click),
                            (Qt.Key.Key_Left, nav.back_btn.click),
                            (Qt.Key.Key_Home, nav.restart_btn.click),
                            (Qt.Key.Key_End, nav.end_btn.click),
                            (Qt.Key.Key_Space, self._space_pressed)):
            QShortcut(QKeySequence(key), self, action)

    def _space_pressed(self) -> None:
        """Space plays or pauses, unless a button or drop-down has focus: then Space
        does what it normally does there, so keyboard users can still press it."""
        focused = QApplication.focusWidget()
        if isinstance(focused, QAbstractButton):
            focused.animateClick()
        elif isinstance(focused, QComboBox):
            focused.showPopup()
        elif self.nav.play_btn.isEnabled():
            self.nav.play_btn.toggle()

    # ---- actions ---------------------------------------------------------

    def run_operation(self, kind: str, text: str) -> None:
        try:
            keys = parse_keys(text)
        except ValueError as error:
            self.input_bar.error_label.setText(str(error))
            return
        self.input_bar.error_label.clear()
        self.input_bar.value_edit.clear()
        self.nav.stop_playing()
        first_new = len(self.timeline.operations)
        timeline = self.timeline
        run = getattr(algorithms_for(timeline.rules.kind), kind)
        for key in keys:
            operation = run(timeline.latest_tree, key, timeline.rules)
            timeline = timeline.add(operation)
        self._move(timeline.goto(first_new, 0))

    def run_range(self, text: str) -> None:
        range_search = algorithms_for(self.timeline.rules.kind).range_search
        if range_search is None:
            return
        try:
            low, high = parse_range(text)
        except ValueError as error:
            self.input_bar.error_label.setText(str(error))
            return
        self.input_bar.error_label.clear()
        self.nav.stop_playing()
        t = self.timeline
        operation = range_search(t.latest_tree, low, high, t.rules)
        self._move(t.add(operation))

    def change_order(self, order: int) -> None:
        if self.timeline.operations and not self._confirm(
                "Changing the order starts a new, empty tree. Continue?"):
            self.input_bar.set_order_silently(self.timeline.rules.order)
            return
        self._reset(Rules(order, self.timeline.rules.kind))

    def change_kind(self, kind: TreeKind) -> None:
        if self.timeline.operations and not self._confirm(
                f"Switching to a {kind.value} starts a new, empty tree. Continue?"):
            self.input_bar.set_kind_silently(self.timeline.rules.kind)
            return
        self._reset(Rules(self.timeline.rules.order, kind))

    def clear_tree(self) -> None:
        if self.timeline.operations and self._confirm("Remove every key and the history?"):
            self._reset(self.timeline.rules)

    def _reset(self, rules: Rules) -> None:
        self.nav.stop_playing()
        self.timeline = Timeline(rules)
        self.sidebar.reset()
        self.input_bar.show_order_hint(rules)
        self.narration.set_rules(rules)
        self.setWindowTitle(window_title(rules.kind))
        self.refresh()

    def _confirm(self, question: str) -> bool:
        answer = QMessageBox.question(self, "Please confirm", question)
        return answer == QMessageBox.StandardButton.Yes

    def _toggle_play(self, playing: bool) -> None:
        if playing:
            self._timer.start()
        else:
            self._timer.stop()

    def _auto_step(self) -> None:
        if self.timeline.can_go_forward:
            self._move(self.timeline.forward())
        else:
            self.nav.stop_playing()

    def _move(self, timeline: Timeline) -> None:
        self.timeline = timeline
        self.refresh()

    # ---- redraw ----------------------------------------------------------

    def refresh(self) -> None:
        t = self.timeline
        step = t.current_step
        op = t.current_operation
        counter = (f"Operation {t.op_index + 1} of {len(t.operations)}: {op.name}   ·   "
                   f"Step {t.step_index + 1} of {len(op.steps)}") if op else ""
        self.tree_view.show_step(step, t.rules)
        self.narration.show_step(step, counter)
        self.sidebar.show_timeline(t)
        self.nav.set_enabled(t.can_go_back, t.can_go_forward)
        has_range = algorithms_for(t.rules.kind).range_search is not None
        self.input_bar.set_range_enabled(has_range and t.latest_tree is not None)
