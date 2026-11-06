"""Draws one Step: the tree snapshot plus its highlights and the arrow."""

from __future__ import annotations

from PySide6.QtCore import QPointF, QRectF, Qt
from PySide6.QtGui import QBrush, QColor, QFont, QPainter, QPen, QPolygonF
from PySide6.QtWidgets import QGraphicsScene, QGraphicsView

from btree_stepper.core import Node, Path, Rules, Step, node_at

from . import decor, theme
from .layout import CELL_H, CELL_W, LINKED_GAP, SIBLING_GAP, Box, layout_tree

ARROW_GAP = 8
ARROW_SIZE = 22
MAX_ZOOM = 1.4
BAR_GAP = 4       # space between a node and its occupancy bar
BAR_H = 5
LINK_HEAD = 7
NO_PEN = Qt.PenStyle.NoPen


class TreeView(QGraphicsView):
    def __init__(self) -> None:
        super().__init__()
        self.setScene(QGraphicsScene(self))
        self.setRenderHint(QPainter.RenderHint.Antialiasing)
        self.setBackgroundBrush(QColor(theme.BACKGROUND))
        self.setMinimumHeight(260)
        self._key_font = QFont("Segoe UI", 12, QFont.Weight.Bold)
        self._label_font = QFont("Segoe UI", 9, QFont.Weight.Bold)
        self._rules = Rules(3)
        self.show_step(None)

    def show_step(self, step: Step | None, rules: Rules | None = None) -> None:
        self._rules = rules or self._rules
        scene = self.scene()
        scene.clear()
        if step is None or step.tree is None:
            message = "The tree is empty.\nType a number and press Insert."
            text = scene.addSimpleText(message, QFont("Segoe UI", 13))
            text.setBrush(QColor(theme.MUTED_TEXT))
        else:
            self._draw_tree(step, step.tree)
        self._fit()

    def _draw_tree(self, step: Step, tree: Node) -> None:
        boxes = layout_tree(tree, LINKED_GAP if self._rules.uses_signposts else SIBLING_GAP)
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
            fill = theme.COMPARE if i == compare else \
                theme.MARKED if i in marked else resting
            rect = QRectF(box.cell_x(i), box.y, CELL_W, CELL_H)
            self.scene().addRect(rect, QPen(QColor(theme.NODE_BORDER), 1), QBrush(QColor(fill)))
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
            self.scene().addRect(outline.adjusted(-3, -3, 3, 3), QPen(QColor(theme.WARN), 3))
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
        self.scene().addPolygon(triangle, QPen(NO_PEN), QBrush(color))
        label = self.scene().addSimpleText("working here", self._label_font)
        label.setBrush(color)
        bounds = label.boundingRect()
        label.setPos(cx - bounds.width() / 2, tip_y - ARROW_SIZE - bounds.height() - 2)
        backdrop = self.scene().addRect(label.sceneBoundingRect().adjusted(-4, -1, 4, 1),
                                        QPen(NO_PEN), QBrush(QColor(theme.BACKGROUND)))
        backdrop.setZValue(label.zValue() - 1)

    def _fit(self) -> None:
        rect = self.scene().itemsBoundingRect().adjusted(-30, -30, 30, 30)
        self.setSceneRect(rect)
        self.resetTransform()
        if rect.width() <= 0 or rect.height() <= 0:
            return
        view = self.viewport().rect()
        factor = min(view.width() / rect.width(), view.height() / rect.height(), MAX_ZOOM)
        self.scale(factor, factor)
        self.centerOn(rect.center())

    def resizeEvent(self, event) -> None:  # noqa: N802 (Qt naming)
        super().resizeEvent(event)
        self._fit()
