"""Draws one Step: the tree snapshot plus its highlights and the arrow."""

from __future__ import annotations

from PySide6.QtCore import QPointF, QRectF, Qt
from PySide6.QtGui import QBrush, QColor, QFont, QPainter, QPen, QPolygonF
from PySide6.QtWidgets import QGraphicsScene, QGraphicsView

from btree_stepper.core import Path, Step

from . import theme
from .layout import CELL_H, CELL_W, Box, layout_tree

ARROW_GAP = 8
ARROW_SIZE = 22
MAX_ZOOM = 1.4


class TreeView(QGraphicsView):
    def __init__(self) -> None:
        super().__init__()
        self.setScene(QGraphicsScene(self))
        self.setRenderHint(QPainter.Antialiasing)
        self.setBackgroundBrush(QColor(theme.BACKGROUND))
        self.setMinimumHeight(260)
        self._key_font = QFont("Segoe UI", 12, QFont.Bold)
        self._label_font = QFont("Segoe UI", 9, QFont.Bold)
        self.show_step(None)

    def show_step(self, step: Step | None) -> None:
        scene = self.scene()
        scene.clear()
        if step is None or step.tree is None:
            message = "The tree is empty.\nType a number and press Insert."
            text = scene.addSimpleText(message, QFont("Segoe UI", 13))
            text.setBrush(QColor(theme.MUTED_TEXT))
        else:
            boxes = layout_tree(step.tree)
            self._draw_edges(boxes, step)
            for path, box in boxes.items():
                self._draw_node(path, box, step)
            if step.focus is not None and step.focus in boxes:
                warn = step.focus in step.warn
                self._draw_arrow(boxes[step.focus], warn)
        self._fit()

    # ---- drawing helpers -------------------------------------------------

    def _draw_edges(self, boxes: dict[Path, Box], step: Step) -> None:
        for path, child in boxes.items():
            if not path:
                continue
            parent = boxes[path[:-1]]
            start = QPointF(parent.pointer_x(path[-1]), parent.bottom)
            end = QPointF(child.center_x, child.y)
            active = path == step.edge_to
            pen = QPen(QColor(theme.FOCUS if active else theme.EDGE), 4 if active else 1.6)
            self.scene().addLine(start.x(), start.y(), end.x(), end.y(), pen)
            dot = 5
            self.scene().addEllipse(start.x() - dot / 2, start.y() - dot / 2, dot, dot,
                                    QPen(Qt.NoPen), QBrush(pen.color()))

    def _draw_node(self, path: Path, box: Box, step: Step) -> None:
        marked = {i for p, i in step.marked if p == path}
        compare = step.compare_index if path == step.focus else None
        for i, key in enumerate(box.keys):
            fill = theme.COMPARE if i == compare else \
                theme.MARKED if i in marked else theme.NODE_FILL
            rect = QRectF(box.cell_x(i), box.y, CELL_W, CELL_H)
            self.scene().addRect(rect, QPen(QColor(theme.NODE_BORDER), 1), QBrush(QColor(fill)))
            self._add_centered_text(str(key), rect)
        if not box.keys:
            rect = QRectF(box.x, box.y, CELL_W, CELL_H)
            self.scene().addRect(rect, QPen(QColor(theme.NODE_BORDER), 1, Qt.DashLine))
            self._add_centered_text("∅", rect)

        outline = QRectF(box.x, box.y, box.width, CELL_H)
        if path in step.warn:
            self.scene().addRect(outline.adjusted(-3, -3, 3, 3), QPen(QColor(theme.WARN), 3))
        elif path == step.focus:
            self.scene().addRect(outline.adjusted(-3, -3, 3, 3), QPen(QColor(theme.FOCUS), 3))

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
        self.scene().addPolygon(triangle, QPen(Qt.NoPen), QBrush(color))
        label = self.scene().addSimpleText("working here", self._label_font)
        label.setBrush(color)
        bounds = label.boundingRect()
        label.setPos(cx - bounds.width() / 2, tip_y - ARROW_SIZE - bounds.height() - 2)
        backdrop = self.scene().addRect(label.sceneBoundingRect().adjusted(-4, -1, 4, 1),
                                        QPen(Qt.NoPen), QBrush(QColor(theme.BACKGROUND)))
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
