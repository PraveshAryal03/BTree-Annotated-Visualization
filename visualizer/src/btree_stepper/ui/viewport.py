"""How far to zoom, and which nodes to keep on screen. Pure math, no Qt.

A small tree is shrunk or grown to fit the window, as before. A large tree
is never shrunk below ``MIN_READABLE_SCALE``. Instead the view scrolls, and
each step keeps its focused node, plus its ``group`` nodes if they fit, in
view.
"""

from __future__ import annotations

from dataclasses import dataclass

from btree_stepper.core import Path, Step

from .layout import CELL_H, Box

MIN_READABLE_SCALE = 0.7   # automatic fit stops here; key text is still readable
MAX_FIT_SCALE = 1.4        # automatic fit never blows a small tree up past this
MIN_ZOOM = 0.05            # manual zoom limits
MAX_ZOOM = 3.0
ZOOM_STEP = 1.25           # one click or one wheel notch
ARROW_ROOM = 60            # the "working here" arrow and label above a node


@dataclass(frozen=True)
class Rect:
    x: float
    y: float
    width: float
    height: float

    @property
    def right(self) -> float:
        return self.x + self.width

    @property
    def bottom(self) -> float:
        return self.y + self.height

    @property
    def center(self) -> tuple[float, float]:
        return (self.x + self.width / 2, self.y + self.height / 2)

    def union(self, other: Rect) -> Rect:
        x, y = min(self.x, other.x), min(self.y, other.y)
        return Rect(x, y, max(self.right, other.right) - x,
                    max(self.bottom, other.bottom) - y)


def fit_scale(content: Rect, view_width: float, view_height: float) -> float:
    """The scale that shows all of ``content``, never above ``MAX_FIT_SCALE``."""
    if content.width <= 0 or content.height <= 0:
        return 1.0
    return min(view_width / content.width, view_height / content.height, MAX_FIT_SCALE)


def auto_scale(content: Rect, view_width: float, view_height: float) -> float:
    """Fit to the window, but never below ``MIN_READABLE_SCALE``."""
    return max(fit_scale(content, view_width, view_height), MIN_READABLE_SCALE)


def step_zoom(scale: float, steps: float) -> float:
    """Zoom in (positive) or out (negative) by whole or partial steps."""
    return float(min(max(scale * ZOOM_STEP ** steps, MIN_ZOOM), MAX_ZOOM))


def _box_rect(box: Box) -> Rect:
    return Rect(box.x, box.y, box.width, CELL_H)


def focus_region(boxes: dict[Path, Box], step: Step, max_width: float,
                 max_height: float, arrow_room: float = ARROW_ROOM) -> Rect | None:
    """Scene area to keep in view: the focus, plus the group if it all fits.

    ``max_width`` and ``max_height`` are the visible area in scene units.
    Returns None when the step points at nothing.
    """
    focus = None
    if step.focus is not None and step.focus in boxes:
        box = _box_rect(boxes[step.focus])
        focus = Rect(box.x, box.y - arrow_room, box.width, box.height + arrow_room)
    group = [_box_rect(boxes[p]) for p in step.group if p in boxes]
    if not group:
        return focus
    region = focus or group[0]
    for rect in group:
        region = region.union(rect)
    if focus is not None and (region.width > max_width or region.height > max_height):
        return focus
    return region
