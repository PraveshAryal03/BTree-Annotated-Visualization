"""Small zoom toolbar that floats in the top-right corner of the tree view."""

from __future__ import annotations

from PySide6.QtCore import Signal
from PySide6.QtWidgets import QFrame, QHBoxLayout, QLabel, QPushButton, QWidget

BUTTON_WIDTH = 34


class ZoomBar(QFrame):
    zoom_in = Signal()
    zoom_out = Signal()
    fit = Signal()

    def __init__(self, parent: QWidget | None = None) -> None:
        super().__init__(parent)
        self.setFrameShape(QFrame.Shape.StyledPanel)
        self.setAutoFillBackground(True)
        self.zoom_out_btn = self._button("−", "Zoom out (Ctrl + −, or scroll down)")
        self.label = QLabel("100%")
        self.label.setMinimumWidth(44)
        self.zoom_in_btn = self._button("+", "Zoom in (Ctrl + +, or scroll up)")
        self.fit_btn = QPushButton("Fit")
        self.fit_btn.setToolTip("Fit the tree to the window again (Ctrl + 0). "
                                "A large tree stays readable and follows each step.")
        layout = QHBoxLayout(self)
        layout.setContentsMargins(4, 2, 4, 2)
        for widget in (self.zoom_out_btn, self.label, self.zoom_in_btn, self.fit_btn):
            layout.addWidget(widget)
        self.zoom_out_btn.clicked.connect(self.zoom_out)
        self.zoom_in_btn.clicked.connect(self.zoom_in)
        self.fit_btn.clicked.connect(self.fit)

    @staticmethod
    def _button(text: str, tip: str) -> QPushButton:
        button = QPushButton(text)
        button.setFixedWidth(BUTTON_WIDTH)
        button.setToolTip(tip)
        return button

    def show_scale(self, scale: float) -> None:
        self.label.setText(f"{round(scale * 100)}%")
