"""Main window: wires the controls to the Timeline and redraws on each step."""

from __future__ import annotations

from PySide6.QtCore import Qt, QTimer
from PySide6.QtGui import QKeySequence, QShortcut
from PySide6.QtWidgets import (QMainWindow, QMessageBox, QSplitter, QVBoxLayout,
                               QWidget)

from btree_stepper.core import Rules, Timeline, delete, insert, search
from btree_stepper.core.parsing import parse_keys

from .controls import DEFAULT_ORDER, InputBar, NavBar
from .narration_panel import NarrationPanel
from .sidebar import Sidebar
from .tree_view import TreeView

OPERATIONS = {
    "insert": lambda tree, key, rules: insert(tree, key, rules),
    "delete": lambda tree, key, rules: delete(tree, key, rules),
    "search": lambda tree, key, rules: search(tree, key),
}


class MainWindow(QMainWindow):
    def __init__(self) -> None:
        super().__init__()
        self.setWindowTitle("B-Tree Step-by-Step Visualizer")
        self.resize(1250, 800)
        self.timeline = Timeline(Rules(DEFAULT_ORDER))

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
        splitter = QSplitter(Qt.Horizontal)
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
        self.input_bar.order_changed.connect(self.change_order)
        self.input_bar.clear_requested.connect(self.clear_tree)
        self.nav.forward.connect(lambda: self._move(self.timeline.forward()))
        self.nav.back.connect(lambda: self._move(self.timeline.back()))
        self.nav.restart.connect(lambda: self._move(self.timeline.to_operation_start()))
        self.nav.to_end.connect(lambda: self._move(self.timeline.to_operation_end()))
        self.nav.play_toggled.connect(self._toggle_play)
        self.nav.speed_changed.connect(lambda ms: self._timer.setInterval(ms))
        self.sidebar.step_chosen.connect(lambda o, s: self._move(self.timeline.goto(o, s)))
        QShortcut(QKeySequence(Qt.Key_Right), self, self.nav.next_btn.click)
        QShortcut(QKeySequence(Qt.Key_Left), self, self.nav.back_btn.click)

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
        for key in keys:
            operation = OPERATIONS[kind](timeline.latest_tree, key, timeline.rules)
            timeline = timeline.add(operation)
        self._move(timeline.goto(first_new, 0))

    def change_order(self, order: int) -> None:
        if self.timeline.operations and not self._confirm(
                "Changing the order starts a new, empty tree. Continue?"):
            self.input_bar.set_order_silently(self.timeline.rules.order)
            return
        self._reset(Rules(order))

    def clear_tree(self) -> None:
        if self.timeline.operations and self._confirm("Remove every key and the history?"):
            self._reset(self.timeline.rules)

    def _reset(self, rules: Rules) -> None:
        self.nav.stop_playing()
        self.timeline = Timeline(rules)
        self.sidebar.reset()
        self.input_bar.show_order_hint(rules.order)
        self.narration.set_rules(rules)
        self.refresh()

    def _confirm(self, question: str) -> bool:
        answer = QMessageBox.question(self, "Please confirm", question)
        return answer == QMessageBox.Yes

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
        self.tree_view.show_step(step)
        self.narration.show_step(step, counter)
        self.sidebar.show_timeline(t)
        self.nav.set_enabled(t.can_go_back, t.can_go_forward, op is not None)
