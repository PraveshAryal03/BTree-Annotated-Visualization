"""Input bar (order, value, operation buttons) and step navigation bar."""

from __future__ import annotations

from PySide6.QtCore import Qt, Signal
from PySide6.QtWidgets import (QComboBox, QHBoxLayout, QLabel, QLineEdit,
                               QPushButton, QSlider, QWidget)

from btree_stepper.core import MAX_ORDER, MIN_ORDER, Rules

DEFAULT_ORDER = 3


class InputBar(QWidget):
    operation_requested = Signal(str, str)  # kind, raw text
    order_changed = Signal(int)
    clear_requested = Signal()

    def __init__(self) -> None:
        super().__init__()
        self.order_box = QComboBox()
        for order in range(MIN_ORDER, MAX_ORDER + 1):
            self.order_box.addItem(str(order), order)
        self.order_box.setCurrentIndex(DEFAULT_ORDER - MIN_ORDER)
        self.order_box.setToolTip("Order m = the maximum number of children a node may have.")
        self._order_hint = QLabel()

        self.value_edit = QLineEdit()
        self.value_edit.setPlaceholderText("e.g. 50  or  10 20 30")
        self.value_edit.setClearButtonEnabled(True)
        self.value_edit.setMinimumWidth(170)
        self.error_label = QLabel()
        self.error_label.setStyleSheet("color:#b91c1c;")

        layout = QHBoxLayout(self)
        layout.addWidget(QLabel("Order:"))
        layout.addWidget(self.order_box)
        layout.addWidget(self._order_hint)
        layout.addSpacing(16)
        layout.addWidget(QLabel("Value:"))
        layout.addWidget(self.value_edit)
        for kind in ("insert", "delete", "search"):
            button = QPushButton(kind.capitalize())
            button.clicked.connect(lambda _=False, k=kind: self._request(k))
            layout.addWidget(button)
        clear = QPushButton("Clear tree")
        clear.clicked.connect(self.clear_requested)
        layout.addWidget(clear)
        layout.addWidget(self.error_label, 1)

        self.value_edit.returnPressed.connect(lambda: self._request("insert"))
        self.order_box.currentIndexChanged.connect(
            lambda _: self.order_changed.emit(self.order_box.currentData()))
        self.show_order_hint(DEFAULT_ORDER)

    def _request(self, kind: str) -> None:
        self.operation_requested.emit(kind, self.value_edit.text())

    def show_order_hint(self, order: int) -> None:
        rules = Rules(order)
        self._order_hint.setText(f"(max {rules.max_keys} keys per node)")

    def set_order_silently(self, order: int) -> None:
        self.order_box.blockSignals(True)
        self.order_box.setCurrentIndex(order - MIN_ORDER)
        self.order_box.blockSignals(False)


class NavBar(QWidget):
    restart = Signal()
    back = Signal()
    forward = Signal()
    to_end = Signal()
    play_toggled = Signal(bool)
    speed_changed = Signal(int)  # milliseconds per step

    def __init__(self) -> None:
        super().__init__()
        self.restart_btn = QPushButton("⏮ Restart")
        self.back_btn = QPushButton("◀ Previous")
        self.next_btn = QPushButton("Next step ▶")
        self.next_btn.setStyleSheet("font-weight:bold; padding:6px 18px;")
        self.end_btn = QPushButton("Skip to end ⏭")
        self.play_btn = QPushButton("▶ Auto-play")
        self.play_btn.setCheckable(True)

        self.speed = QSlider(Qt.Horizontal)
        self.speed.setRange(300, 3000)
        self.speed.setValue(1200)
        self.speed.setInvertedAppearance(True)
        self.speed.setFixedWidth(120)
        self.speed.setToolTip("Auto-play speed")

        layout = QHBoxLayout(self)
        for w in (self.restart_btn, self.back_btn, self.next_btn, self.end_btn):
            layout.addWidget(w)
        layout.addStretch(1)
        layout.addWidget(self.play_btn)
        layout.addWidget(QLabel("slow"))
        layout.addWidget(self.speed)
        layout.addWidget(QLabel("fast"))

        self.restart_btn.clicked.connect(self.restart)
        self.back_btn.clicked.connect(self.back)
        self.next_btn.clicked.connect(self.forward)
        self.end_btn.clicked.connect(self.to_end)
        self.play_btn.toggled.connect(self._on_play)
        self.speed.valueChanged.connect(self.speed_changed)

    def _on_play(self, playing: bool) -> None:
        self.play_btn.setText("⏸ Pause" if playing else "▶ Auto-play")
        self.play_toggled.emit(playing)

    def stop_playing(self) -> None:
        if self.play_btn.isChecked():
            self.play_btn.setChecked(False)

    def set_enabled(self, can_back: bool, can_forward: bool, has_op: bool) -> None:
        self.restart_btn.setEnabled(has_op)
        self.back_btn.setEnabled(can_back)
        self.next_btn.setEnabled(can_forward)
        self.end_btn.setEnabled(has_op)
        self.play_btn.setEnabled(can_forward or self.play_btn.isChecked())
