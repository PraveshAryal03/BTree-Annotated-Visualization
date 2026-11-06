"""The narrator: what is happening in this step, and why."""

from __future__ import annotations

from PySide6.QtCore import Qt
from PySide6.QtGui import QFont
from PySide6.QtWidgets import QFrame, QHBoxLayout, QLabel, QVBoxLayout, QWidget

from btree_stepper.core import Rules, Step

from . import theme


def _swatch(color: str, text: str) -> QWidget:
    box = QLabel(text)
    box.setStyleSheet(f"background:{color}; color:{theme.TEXT}; padding:2px 8px;"
                      "border-radius:4px;")
    return box


class NarrationPanel(QFrame):
    def __init__(self) -> None:
        super().__init__()
        self.setFrameShape(QFrame.StyledPanel)
        self.setStyleSheet("NarrationPanel { background:#ffffff; }")

        self._badge = QLabel()
        self._badge.setAlignment(Qt.AlignCenter)
        self._counter = QLabel()
        self._counter.setStyleSheet(f"color:{theme.MUTED_TEXT};")

        self._title = QLabel()
        self._title.setFont(QFont("Segoe UI", 15, QFont.Bold))
        self._title.setWordWrap(True)

        self._detail = QLabel()
        self._detail.setFont(QFont("Segoe UI", 12))
        self._detail.setWordWrap(True)
        self._detail.setTextFormat(Qt.PlainText)

        self._rules = QLabel()
        self._rules.setWordWrap(True)
        self._rules.setStyleSheet(f"color:{theme.MUTED_TEXT}; font-size:11px;")

        header = QHBoxLayout()
        header.addWidget(self._badge)
        header.addWidget(self._counter, 1)

        legend = QHBoxLayout()
        legend.addWidget(_swatch(theme.COMPARE, "being compared"))
        legend.addWidget(_swatch(theme.MARKED, "just added / moved"))
        legend.addWidget(_swatch("#dbeafe", "▼ current node"))
        legend.addWidget(_swatch("#fee2e2", "breaks a rule"))
        legend.addStretch(1)

        layout = QVBoxLayout(self)
        layout.addLayout(header)
        layout.addWidget(self._title)
        layout.addWidget(self._detail)
        layout.addLayout(legend)
        layout.addWidget(self._rules)

    def set_rules(self, rules: Rules) -> None:
        self._rules.setText(rules.summary())

    def show_step(self, step: Step | None, counter: str) -> None:
        self._counter.setText(counter)
        if step is None:
            self._badge.hide()
            self._title.setText("Welcome! Let's build a B-tree one step at a time.")
            self._detail.setText(
                "Type a number (or several, like 10 20 30) and press Insert. "
                "Then press Next ▶ to watch every comparison, move and split.")
            return
        color = theme.PHASE_COLORS[step.phase]
        self._badge.setText(step.phase.value.upper())
        self._badge.setStyleSheet(f"background:{color}; color:white; padding:3px 10px;"
                                  "border-radius:4px; font-weight:bold;")
        self._badge.show()
        self._title.setText(step.title)
        self._detail.setText(step.detail)
