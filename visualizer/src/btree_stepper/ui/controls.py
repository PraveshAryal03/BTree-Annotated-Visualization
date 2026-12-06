"""Input bar (tree type, order, value, operations) and step navigation bar."""

from __future__ import annotations

from PySide6.QtCore import Qt, Signal
from PySide6.QtWidgets import (QComboBox, QHBoxLayout, QLabel, QLineEdit,
                               QPushButton, QSlider, QVBoxLayout, QWidget)

from btree_stepper.core import MAX_ORDER, MIN_ORDER, Rules, TreeKind

from . import theme

DEFAULT_ORDER = 3
DEFAULT_KIND = TreeKind.BTREE
RANGE_OFF_TIP = "Range search is not available for this tree type yet."
RANGE_ON_TIP = "Find every key between two numbers, e.g. 10 40."


class InputBar(QWidget):
    operation_requested = Signal(str, str)  # kind, raw text
    range_requested = Signal(str)           # raw text, e.g. "10 40"
    order_changed = Signal(int)
    kind_changed = Signal(object)           # TreeKind
    clear_requested = Signal()

    def __init__(self) -> None:
        super().__init__()
        self._build_widgets()
        layout = QVBoxLayout(self)
        layout.setContentsMargins(0, 0, 0, 0)
        layout.addLayout(self._top_row())
        layout.addLayout(self._range_row())
        self.value_edit.returnPressed.connect(lambda: self._request("insert"))
        self.range_edit.returnPressed.connect(self._request_range)
        self.order_box.currentIndexChanged.connect(
            lambda _: self.order_changed.emit(self.order_box.currentData()))
        self.kind_box.currentIndexChanged.connect(
            lambda _: self.kind_changed.emit(self.kind_box.currentData()))
        self.show_order_hint(Rules(DEFAULT_ORDER, DEFAULT_KIND))
        self.set_range_enabled(False)

    def _build_widgets(self) -> None:
        self.kind_box = QComboBox()
        for kind in TreeKind:
            self.kind_box.addItem(kind.value, kind)
        self.kind_box.setToolTip("Which kind of tree to build. Changing it starts a new tree.")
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
        self.range_edit = QLineEdit()
        self.range_edit.setPlaceholderText("e.g. 10 40")
        self.range_edit.setMaximumWidth(120)
        self.range_btn = QPushButton("Search range")
        self.range_btn.clicked.connect(self._request_range)
        self.error_label = QLabel()
        self.error_label.setStyleSheet(f"color:{theme.ERROR_TEXT}; font-weight:bold;")

    def _top_row(self) -> QHBoxLayout:
        row = QHBoxLayout()
        row.addWidget(QLabel("Tree:"))
        row.addWidget(self.kind_box)
        row.addSpacing(12)
        row.addWidget(QLabel("Order:"))
        row.addWidget(self.order_box)
        row.addWidget(self._order_hint)
        row.addSpacing(16)
        row.addWidget(QLabel("Value:"))
        row.addWidget(self.value_edit)
        for kind in ("insert", "delete", "search"):
            button = QPushButton(kind.capitalize())
            button.clicked.connect(lambda _=False, k=kind: self._request(k))
            row.addWidget(button)
        clear = QPushButton("Clear tree")
        clear.clicked.connect(self.clear_requested)
        row.addWidget(clear)
        row.addStretch(1)
        return row

    def _range_row(self) -> QHBoxLayout:
        row = QHBoxLayout()
        row.addWidget(QLabel("Range:"))
        row.addWidget(self.range_edit)
        row.addWidget(self.range_btn)
        row.addSpacing(16)
        row.addWidget(self.error_label, 1)
        return row

    def _request(self, kind: str) -> None:
        self.operation_requested.emit(kind, self.value_edit.text())

    def _request_range(self) -> None:
        if self.range_btn.isEnabled():
            self.range_requested.emit(self.range_edit.text())

    def show_order_hint(self, rules: Rules) -> None:
        text = f"(max {rules.max_keys} keys per node"
        if rules.root_max_keys != rules.max_keys:
            text += f", root up to {rules.root_max_keys}"
        self._order_hint.setText(text + ")")

    def set_range_enabled(self, enabled: bool) -> None:
        for widget in (self.range_edit, self.range_btn):
            widget.setEnabled(enabled)
            widget.setToolTip(RANGE_ON_TIP if enabled else RANGE_OFF_TIP)

    def set_order_silently(self, order: int) -> None:
        self.order_box.blockSignals(True)
        self.order_box.setCurrentIndex(order - MIN_ORDER)
        self.order_box.blockSignals(False)

    def set_kind_silently(self, kind: TreeKind) -> None:
        self.kind_box.blockSignals(True)
        self.kind_box.setCurrentIndex(self.kind_box.findData(kind))
        self.kind_box.blockSignals(False)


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

        self.speed = QSlider(Qt.Orientation.Horizontal)
        self.speed.setRange(300, 3000)
        self.speed.setValue(1200)
        self.speed.setInvertedAppearance(True)
        self.speed.setFixedWidth(120)
        self.speed.setToolTip("Auto-play speed")
        for button, tip in ((self.restart_btn, "Go to the very first step (Home)"),
                            (self.back_btn, "Go back one step (←)"),
                            (self.next_btn, "Go forward one step (→)"),
                            (self.end_btn, "Go to the very last step (End)"),
                            (self.play_btn, "Step forward on a timer (Space)")):
            button.setToolTip(tip)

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

    def set_enabled(self, can_back: bool, can_forward: bool) -> None:
        self.restart_btn.setEnabled(can_back)
        self.back_btn.setEnabled(can_back)
        self.next_btn.setEnabled(can_forward)
        self.end_btn.setEnabled(can_forward)
        self.play_btn.setEnabled(can_forward or self.play_btn.isChecked())
