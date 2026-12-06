"""The narrator: what is happening in this step, and why."""

from __future__ import annotations

from PySide6.QtCore import Qt
from PySide6.QtWidgets import QFrame, QHBoxLayout, QLabel, QVBoxLayout

from btree_stepper.core import Rules, Step, TreeKind

from . import theme


def _swatch(color: str, text: str, border: str = "") -> QLabel:
    """``border`` is a CSS border, e.g. ``"3px double red"``. Shapes match the tree."""
    box = QLabel(text)
    edge = f"border:{border};" if border else ""
    box.setStyleSheet(f"background:{color}; color:{theme.TEXT}; padding:2px 8px;"
                      f"border-radius:4px; {edge}")
    return box


class NarrationPanel(QFrame):
    def __init__(self) -> None:
        super().__init__()
        self.setFrameShape(QFrame.Shape.StyledPanel)
        # The panel is always white, so its text must not follow the system
        # palette: in dark mode that is white too. Labels that set their own
        # colour (badge, counter, swatches) keep it.
        self.setStyleSheet(f"NarrationPanel {{ background:{theme.PANEL}; }} "
                           f"NarrationPanel QLabel {{ color:{theme.TEXT}; }}")
        self._kind = TreeKind.BTREE

        self._badge = QLabel()
        self._badge.setAlignment(Qt.AlignmentFlag.AlignCenter)
        self._counter = QLabel()
        self._counter.setStyleSheet(f"color:{theme.MUTED_TEXT};")

        self._title = QLabel()
        self._title.setFont(theme.font(15, bold=True))
        self._title.setWordWrap(True)

        self._detail = QLabel()
        self._detail.setFont(theme.font(12))
        self._detail.setWordWrap(True)
        self._detail.setTextFormat(Qt.TextFormat.PlainText)

        self.found_label = QLabel()
        self.found_label.setStyleSheet(
            f"background:{theme.FOUND_FILL}; color:{theme.TEXT}; "
            "padding:3px 8px; border-radius:4px;")
        self.found_label.hide()

        self._rules = QLabel()
        self._rules.setWordWrap(True)
        self._rules.setStyleSheet(f"color:{theme.MUTED_TEXT}; font-size:11px;")

        header = QHBoxLayout()
        header.addWidget(self._badge)
        header.addWidget(self._counter, 1)

        layout = QVBoxLayout(self)
        layout.addLayout(header)
        layout.addWidget(self._title)
        layout.addWidget(self._detail)
        layout.addWidget(self.found_label)
        layout.addLayout(self._legend())
        layout.addWidget(self._rules)

    def _legend(self) -> QHBoxLayout:
        self.signpost_swatch = _swatch(theme.SIGNPOST,
                                       "signpost (copy) – the real key is in a leaf")
        self.group_swatch = _swatch(theme.PANEL, "taking part in this step",
                                    f"2px dashed {theme.GROUP}")
        legend = QHBoxLayout()
        legend.addWidget(_swatch(theme.COMPARE, "being compared",
                                 f"2px solid {theme.COMPARE_BORDER}"))
        legend.addWidget(_swatch(theme.MARKED, "just added / moved",
                                 f"2px dotted {theme.MARKED_BORDER}"))
        legend.addWidget(_swatch(theme.FOCUS_FILL, "▼ current node",
                                 f"2px solid {theme.FOCUS}"))
        legend.addWidget(_swatch(theme.WARN_FILL, "breaks a rule",
                                 f"3px double {theme.WARN}"))
        legend.addWidget(self.group_swatch)
        legend.addWidget(self.signpost_swatch)
        legend.addStretch(1)
        return legend

    def set_rules(self, rules: Rules) -> None:
        self._kind = rules.kind
        self._rules.setText(rules.summary())
        self.signpost_swatch.setVisible(rules.uses_signposts)

    def show_step(self, step: Step | None, counter: str) -> None:
        self._counter.setText(counter)
        self._show_found(step)
        # The Done step already ends with the rules summary; don't repeat it below.
        self._rules.setVisible(step is None or self._rules.text() not in step.detail)
        if step is None:
            self._badge.hide()
            self.group_swatch.hide()
            self._title.setText(f"Welcome! Let's build a {self._kind.value} one step at a time.")
            self._detail.setText(
                "Type a number (or several, like 10 20 30) and press Insert. "
                "Then press Next ▶ to watch every comparison, move and split.")
            return
        color = theme.PHASE_COLORS[step.phase]
        self._badge.setText(step.phase.value.upper())
        self._badge.setStyleSheet(f"background:{color}; color:white; padding:3px 10px;"
                                  "border-radius:4px; font-weight:bold;")
        self._badge.show()
        self.group_swatch.setVisible(bool(step.group))
        self._title.setText(step.title)
        self._detail.setText(step.detail)

    def _show_found(self, step: Step | None) -> None:
        if step is None or not step.found:
            self.found_label.hide()
            return
        keys = ", ".join(str(k) for k in step.found)
        self.found_label.setText(f"Found so far ({len(step.found)}): {keys}")
        self.found_label.show()
