"""History of operations and the list of steps in the current one."""

from __future__ import annotations

from PySide6.QtCore import Signal
from PySide6.QtWidgets import QLabel, QListWidget, QVBoxLayout, QWidget

from btree_stepper.core import Timeline


class Sidebar(QWidget):
    step_chosen = Signal(int, int)  # operation index, step index

    def __init__(self) -> None:
        super().__init__()
        self.history = QListWidget()
        self.steps = QListWidget()
        self.steps.setWordWrap(True)

        layout = QVBoxLayout(self)
        layout.setContentsMargins(0, 0, 0, 0)
        layout.addWidget(QLabel("<b>History</b> (click to revisit)"))
        layout.addWidget(self.history, 1)
        layout.addWidget(QLabel("<b>Steps in this operation</b>"))
        layout.addWidget(self.steps, 3)
        self.setMinimumWidth(260)

        self._shown_op = -2
        self._op_count = -1
        self.history.currentRowChanged.connect(self._on_history)
        self.steps.currentRowChanged.connect(self._on_step)

    def show_timeline(self, timeline: Timeline) -> None:
        self.history.blockSignals(True)
        self.steps.blockSignals(True)
        if len(timeline.operations) != self._op_count:
            self.history.clear()
            for i, op in enumerate(timeline.operations, start=1):
                self.history.addItem(f"{i}. {op.name}")
            self._op_count = len(timeline.operations)
        self.history.setCurrentRow(timeline.op_index)

        if timeline.op_index != self._shown_op:
            self.steps.clear()
            current = timeline.current_operation
            for i, step in enumerate(current.steps if current else (), start=1):
                self.steps.addItem(f"{i}. {step.title}")
            self._shown_op = timeline.op_index
        if timeline.current_operation:
            self.steps.setCurrentRow(timeline.step_index)
            self.steps.scrollToItem(self.steps.currentItem())
        self.history.blockSignals(False)
        self.steps.blockSignals(False)

    def reset(self) -> None:
        self._shown_op = -2
        self._op_count = -1

    def _on_history(self, row: int) -> None:
        if row >= 0:
            self.step_chosen.emit(row, 0)

    def _on_step(self, row: int) -> None:
        if row >= 0 and self.history.currentRow() >= 0:
            self.step_chosen.emit(self.history.currentRow(), row)
