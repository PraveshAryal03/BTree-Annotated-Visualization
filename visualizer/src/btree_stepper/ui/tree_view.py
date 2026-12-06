"""Draws one Step: the tree snapshot plus its highlights and the arrow.

Also handles zoom and pan: see ``viewport.py`` for the rules.
"""

from __future__ import annotations

from PySide6.QtCore import QPointF, QRectF, Qt
from PySide6.QtGui import (
    QBrush,
    QColor,
    QKeySequence,
    QPainter,
    QPen,
    QPolygonF,
    QResizeEvent,
    QShortcut,
    QWheelEvent,
)
from PySide6.QtWidgets import QGraphicsScene, QGraphicsView

from btree_stepper.core import Node, Path, Rules, Step, node_at

from . import decor, theme
from .layout import CELL_H, CELL_W, LINKED_GAP, SIBLING_GAP, Box, layout_tree
from .viewport import Rect, auto_scale, fit_scale, focus_region, step_zoom
from .zoom_bar import ZoomBar

ARROW_GAP = 8
ARROW_SIZE = 22
BAR_GAP = 4       # space between a node and its occupancy bar
BAR_H = 5
LINK_HEAD = 7
NO_PEN = Qt.PenStyle.NoPen
SCENE_MARGIN = 30
BAR_MARGIN = 8       # zoom bar distance from the corner
Anchor = QGraphicsView.ViewportAnchor
ARROW_Z = 10        # the arrow and its label sit above edges and nodes
HIGHLIGHT_BORDER = 3


class TreeView(QGraphicsView):
    def __init__(self) -> None:
        super().__init__()
        self.setScene(QGraphicsScene(self))
        self.setRenderHint(QPainter.RenderHint.Antialiasing)
        self.setBackgroundBrush(QColor(theme.BACKGROUND))
        self.setMinimumHeight(260)
        self._key_font = theme.font(12, bold=True)
        self._label_font = theme.font(9, bold=True)
        self._rules = Rules(3)
        self._zoom: float | None = None     # None: automatic fit; else the user's scale
        self._boxes: dict[Path, Box] = {}
        self._step: Step | None = None
        self.setDragMode(QGraphicsView.DragMode.ScrollHandDrag)
        self.setTransformationAnchor(Anchor.AnchorUnderMouse)
        self.setResizeAnchor(Anchor.AnchorViewCenter)
        self.zoom_bar = ZoomBar(self)
        self.zoom_bar.zoom_in.connect(lambda: self.zoom_by(1))
        self.zoom_bar.zoom_out.connect(lambda: self.zoom_by(-1))
        self.zoom_bar.fit.connect(self.fit_to_window)
        self._add_shortcuts()
        self.show_step(None)

    def _add_shortcuts(self) -> None:
        for keys, action in ((QKeySequence.StandardKey.ZoomIn, lambda: self.zoom_by(1)),
                             (QKeySequence("Ctrl+="), lambda: self.zoom_by(1)),
                             (QKeySequence.StandardKey.ZoomOut, lambda: self.zoom_by(-1)),
                             (QKeySequence("Ctrl+0"), self.fit_to_window)):
            QShortcut(keys, self, action)

    def show_step(self, step: Step | None, rules: Rules | None = None) -> None:
        if rules is not None and rules != self._rules:
            self._zoom = None               # a new kind of tree starts at the automatic fit
        self._rules = rules or self._rules
        self._step = step
        self._boxes = {}
        scene = self.scene()
        scene.clear()
        if step is None or step.tree is None:
            message = "The tree is empty.\nType a number and press Insert."
            text = scene.addSimpleText(message, theme.font(13))
            text.setBrush(QColor(theme.MUTED_TEXT))
        else:
            self._draw_tree(step, step.tree)
        self._apply_view()

    def _draw_tree(self, step: Step, tree: Node) -> None:
        boxes = layout_tree(tree, LINKED_GAP if self._rules.uses_signposts else SIBLING_GAP)
        self._boxes = boxes
        bars = decor.occupancy(self._rules, tree, ()) is not None
        self._draw_edges(boxes, step, BAR_GAP + BAR_H if bars else 0)
        self._draw_leaf_links(boxes, step, tree)
        for path, box in boxes.items():
            self._draw_node(path, box, step, node_at(tree, path))
            self._draw_occupancy(box, decor.occupancy(self._rules, tree, path))
        if step.focus is not None and step.focus in boxes:
            self._draw_arrow(boxes[step.focus], step.focus in step.warn)

    # ---- drawing helpers -------------------------------------------------

    def _draw_edges(self, boxes: dict[Path, Box], step: Step, drop: float) -> None:
        for path, child in boxes.items():
            if not path:
                continue
            parent = boxes[path[:-1]]
            start = QPointF(parent.pointer_x(path[-1]), parent.bottom + drop)
            end = QPointF(child.center_x, child.y)
            active = path == step.edge_to
            pen = QPen(QColor(theme.FOCUS if active else theme.EDGE), 4 if active else 1.6)
            self.scene().addLine(start.x(), start.y(), end.x(), end.y(), pen)
            dot = 5
            self.scene().addEllipse(start.x() - dot / 2, start.y() - dot / 2, dot, dot,
                                    QPen(NO_PEN), QBrush(pen.color()))

    def _draw_leaf_links(self, boxes: dict[Path, Box], step: Step, tree: Node) -> None:
        for left_path, right_path in decor.leaf_links(self._rules, tree):
            left, right = boxes[left_path], boxes[right_path]
            active = step.link == (left_path, right_path)
            color = QColor(theme.FOCUS if active else theme.LINK)
            pen = QPen(color, 3.5 if active else 1.6,
                       Qt.PenStyle.SolidLine if active else Qt.PenStyle.DashLine)
            y = left.y + CELL_H / 2
            x1, x2 = left.x + left.width + 3, right.x - 3
            self.scene().addLine(x1, y, x2 - LINK_HEAD, y, pen)
            head = QPolygonF([QPointF(x2, y), QPointF(x2 - LINK_HEAD, y - LINK_HEAD / 2),
                              QPointF(x2 - LINK_HEAD, y + LINK_HEAD / 2)])
            self.scene().addPolygon(head, QPen(NO_PEN), QBrush(color))

    def _draw_node(self, path: Path, box: Box, step: Step, node: Node) -> None:
        marked = {i for p, i in step.marked if p == path}
        compare = step.compare_index if path == step.focus else None
        resting = theme.SIGNPOST if decor.is_signpost(self._rules, node) else theme.NODE_FILL
        for i, key in enumerate(box.keys):
            fill, pen = _cell_style(i == compare, i in marked, resting)
            rect = QRectF(box.cell_x(i), box.y, CELL_W, CELL_H)
            self.scene().addRect(rect, pen, QBrush(QColor(fill)))
            self._add_centered_text(str(key), rect)
        if not box.keys:
            rect = QRectF(box.x, box.y, CELL_W, CELL_H)
            self.scene().addRect(rect, QPen(QColor(theme.NODE_BORDER), 1, Qt.PenStyle.DashLine))
            self._add_centered_text("∅", rect)
        self._draw_outlines(path, box, step)

    def _draw_outlines(self, path: Path, box: Box, step: Step) -> None:
        outline = QRectF(box.x, box.y, box.width, CELL_H)
        if path in step.group:
            pen = QPen(QColor(theme.GROUP), 2.5, Qt.PenStyle.DashLine)
            self.scene().addRect(outline.adjusted(-7, -7, 7, 7), pen)
        if path in step.warn:
            # Two lines, not just a red one, so it reads without colour too.
            pen = QPen(QColor(theme.WARN), 2)
            self.scene().addRect(outline.adjusted(-3, -3, 3, 3), pen)
            self.scene().addRect(outline.adjusted(-7, -7, 7, 7), pen)
        elif path == step.focus:
            self.scene().addRect(outline.adjusted(-3, -3, 3, 3), QPen(QColor(theme.FOCUS), 3))

    def _draw_occupancy(self, box: Box, occ: decor.Occupancy | None) -> None:
        if occ is None:
            return
        y = box.bottom + BAR_GAP
        track = QRectF(box.x, y, box.width, BAR_H)
        self.scene().addRect(track, QPen(NO_PEN), QBrush(QColor(theme.OCCUPANCY_TRACK)))
        color = theme.OCCUPANCY_OK if occ.ok else theme.OCCUPANCY_LOW
        filled = QRectF(box.x, y, box.width * occ.fill, BAR_H)
        self.scene().addRect(filled, QPen(NO_PEN), QBrush(QColor(color)))
        if occ.minimum_mark is not None:
            x = box.x + box.width * occ.minimum_mark
            self.scene().addLine(x, y - 2, x, y + BAR_H + 2, QPen(QColor(theme.TEXT), 1.5))

    def _add_centered_text(self, text: str, rect: QRectF) -> None:
        item = self.scene().addSimpleText(text, self._key_font)
        item.setBrush(QColor(theme.TEXT))
        bounds = item.boundingRect()
        item.setPos(rect.center().x() - bounds.width() / 2,
                    rect.center().y() - bounds.height() / 2)

    def _draw_arrow(self, box: Box, warn: bool) -> None:
        color = QColor(theme.WARN if warn else theme.FOCUS)
        tip_y = box.y - ARROW_GAP
        cx = box.center_x
        half = ARROW_SIZE / 2
        triangle = QPolygonF([QPointF(cx, tip_y), QPointF(cx - half, tip_y - ARROW_SIZE),
                              QPointF(cx + half, tip_y - ARROW_SIZE)])
        arrow = self.scene().addPolygon(triangle, QPen(NO_PEN), QBrush(color))
        arrow.setZValue(ARROW_Z)
        label = self.scene().addSimpleText("working here", self._label_font)
        label.setZValue(ARROW_Z)
        label.setBrush(color)
        bounds = label.boundingRect()
        label.setPos(cx - bounds.width() / 2, tip_y - ARROW_SIZE - bounds.height() - 2)
        backdrop = self.scene().addRect(label.sceneBoundingRect().adjusted(-4, -1, 4, 1),
                                        QPen(NO_PEN), QBrush(QColor(theme.BACKGROUND)))
        backdrop.setZValue(label.zValue() - 1)

    # ---- zoom and pan ------------------------------------------------------

    @property
    def is_zoomed(self) -> bool:
        """True after the user zooms; False while the view fits itself."""
        return self._zoom is not None

    def zoom_by(self, steps: float, under_mouse: bool = False) -> None:
        current = self.transform().m11()
        self._zoom = step_zoom(current, steps)
        self.setTransformationAnchor(Anchor.AnchorUnderMouse if under_mouse
                                     else Anchor.AnchorViewCenter)
        self.scale(self._zoom / current, self._zoom / current)
        self.setTransformationAnchor(Anchor.AnchorUnderMouse)
        self.zoom_bar.show_scale(self._zoom)

    def fit_to_window(self) -> None:
        self._zoom = None
        self._apply_view()

    def wheelEvent(self, event: QWheelEvent) -> None:  # noqa: N802 (Qt naming)
        notches = event.angleDelta().y() / 120
        if notches:
            self.zoom_by(notches, under_mouse=True)
        event.accept()

    def _set_scale(self, scale: float) -> None:
        self.resetTransform()
        self.scale(scale, scale)
        self.zoom_bar.show_scale(scale)

    def _apply_view(self) -> None:
        bounds = self.scene().itemsBoundingRect().adjusted(
            -SCENE_MARGIN, -SCENE_MARGIN, SCENE_MARGIN, SCENE_MARGIN)
        self.setSceneRect(bounds)
        content = Rect(bounds.x(), bounds.y(), bounds.width(), bounds.height())
        port = self.viewport().rect()
        if content.width <= 0 or content.height <= 0:
            return
        if self._zoom is None:
            scale = auto_scale(content, port.width(), port.height())
            self._set_scale(scale)
            region = self._region(scale)
            whole_tree_fits = fit_scale(content, port.width(), port.height()) >= scale
            self.centerOn(*(content.center if whole_tree_fits or region is None
                            else region.center))
            return
        region = self._region(self._zoom)       # manual: keep the user's scale and pan
        if region is not None:
            self.ensureVisible(QRectF(region.x, region.y, region.width, region.height),
                               SCENE_MARGIN, SCENE_MARGIN)

    def _region(self, scale: float) -> Rect | None:
        if self._step is None:
            return None
        port = self.viewport().rect()
        return focus_region(self._boxes, self._step, port.width() / scale,
                            port.height() / scale)

    def resizeEvent(self, event: QResizeEvent) -> None:  # noqa: N802 (Qt naming)
        super().resizeEvent(event)
        self.zoom_bar.adjustSize()
        port = self.viewport().geometry()
        self.zoom_bar.move(port.right() - self.zoom_bar.width() - BAR_MARGIN,
                           port.top() + BAR_MARGIN)
        self._apply_view()


def _cell_style(compared: bool, marked: bool, resting: str) -> tuple[str, QPen]:
    """Fill and border for one key cell. Compared and moved cells differ by border
    style as well as colour."""
    if compared:
        return theme.COMPARE, QPen(QColor(theme.COMPARE_BORDER), HIGHLIGHT_BORDER)
    if marked:
        return theme.MARKED, QPen(QColor(theme.MARKED_BORDER), HIGHLIGHT_BORDER,
                                  Qt.PenStyle.DotLine)
    return resting, QPen(QColor(theme.NODE_BORDER), 1)
