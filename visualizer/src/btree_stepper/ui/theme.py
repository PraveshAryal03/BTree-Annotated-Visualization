"""Colors, fonts and the app palette, in one place.

The app always uses this light theme, even when the OS is in dark mode. The
tree and narration colours are tuned for a light background, so following
the system palette gave a dark toolbar next to a white tree.
"""

from PySide6.QtGui import QColor, QFont, QPalette
from PySide6.QtWidgets import QApplication

from btree_stepper.core import Phase

BACKGROUND = "#f7f8fa"
PANEL = "#ffffff"     # narration panel
NODE_FILL = "#ffffff"
NODE_BORDER = "#8a94a6"
TEXT = "#1f2733"
MUTED_TEXT = "#5b6575"
EDGE = "#a3abb9"

FOCUS = "#2563eb"     # current node and the arrow
COMPARE = "#fbbf24"   # key being compared
MARKED = "#86efac"    # key just added or moved
WARN = "#dc2626"      # node breaking a rule
SIGNPOST = "#dbe4ef"  # B+ / B* internal key: a copy that only points the way
GROUP = "#7c3aed"     # nodes taking part in a borrow, split, merge or redistribute
LINK = "#94a3b8"      # leaf-to-leaf link
OCCUPANCY_TRACK = "#e5e7eb"
OCCUPANCY_OK = "#16a34a"
OCCUPANCY_LOW = "#d97706"

COMPARE_BORDER = "#92400e"  # solid border on the compared cell
MARKED_BORDER = "#166534"   # dotted border on a moved cell, so it differs by shape too
FOCUS_FILL = "#dbeafe"      # legend swatches
WARN_FILL = "#fee2e2"
FOUND_FILL = "#f0fdf4"      # range search results strip
ERROR_TEXT = "#b91c1c"      # input errors

BASE_POINT_SIZE = 10

PHASE_COLORS = {
    Phase.START: "#64748b",
    Phase.COMPARE: "#b45309",
    Phase.MOVE: "#2563eb",
    Phase.INSERT: "#15803d",
    Phase.SPLIT: "#dc2626",
    Phase.REMOVE: "#9333ea",
    Phase.BORROW: "#0e7490",
    Phase.MERGE: "#c2410c",
    Phase.CHECK: "#475569",
    Phase.FOUND: "#15803d",
    Phase.NOT_FOUND: "#b91c1c",
    Phase.DONE: "#15803d",
    Phase.COPY_UP: "#0f766e",
    Phase.LEAF_HOP: "#4f46e5",
    Phase.COLLECT: "#15803d",
    Phase.REDISTRIBUTE: "#0369a1",
    Phase.SPLIT_2_TO_3: "#be123c",
    Phase.MERGE_3_TO_2: "#a16207",
}


def font(point_size: int, bold: bool = False) -> QFont:
    """The system UI font at a given size. No family name: what exists differs per OS."""
    result = QFont(QApplication.font())
    result.setPointSize(point_size)
    result.setBold(bold)
    return result


def apply(app: QApplication) -> None:
    """Fusion style, the system font and one light palette for every widget."""
    app.setStyle("Fusion")
    app.setFont(font(BASE_POINT_SIZE))
    app.setPalette(_light_palette())


def _light_palette() -> QPalette:
    roles = QPalette.ColorRole
    colors = {
        roles.Window: BACKGROUND, roles.Base: PANEL, roles.AlternateBase: BACKGROUND,
        roles.Button: "#eef0f4", roles.Text: TEXT, roles.WindowText: TEXT,
        roles.ButtonText: TEXT, roles.ToolTipBase: PANEL, roles.ToolTipText: TEXT,
        roles.PlaceholderText: MUTED_TEXT, roles.Highlight: FOCUS,
        roles.HighlightedText: "#ffffff", roles.BrightText: "#ffffff",
    }
    palette = QPalette()
    for role, color in colors.items():
        palette.setColor(role, QColor(color))
    disabled = QPalette.ColorGroup.Disabled
    for role in (roles.Text, roles.WindowText, roles.ButtonText):
        palette.setColor(disabled, role, QColor("#9aa3b2"))
    return palette
