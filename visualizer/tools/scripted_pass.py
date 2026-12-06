"""Scripted part of docs/MANUAL_TEST_CHECKLIST.md, in a real window.

Run from visualizer/ with the venv active, on the OS you are testing:

    python tools/scripted_pass.py screenshots

It opens the app (do not set QT_QPA_PLATFORM=offscreen), drives sections 1 to
5 of the checklist in light and in dark colour scheme, answers No in the
confirm dialogs, prints one line per check, and saves screenshots to look at.
It does not replace looking at the app yourself: it cannot tell whether text is
readable, only whether widgets are cut off.
"""
import random
import sys
from pathlib import Path

from PySide6.QtCore import Qt, QTimer
from PySide6.QtWidgets import QAbstractButton, QApplication, QLabel, QMessageBox

from btree_stepper.core import Rules, TreeKind
from btree_stepper.ui import theme
from btree_stepper.ui.main_window import MainWindow

OUT = Path(sys.argv[1] if len(sys.argv) > 1 else "screenshots")
OUT.mkdir(exist_ok=True)
problems: list[str] = []
log: list[str] = []


def check(ok, what):
    (log if ok else problems).append(("ok   " if ok else "FAIL ") + what)


def pump():
    for _ in range(3):
        QApplication.processEvents()


def answer_no_later():
    def click():
        box = QApplication.activeModalWidget()
        if isinstance(box, QMessageBox):
            box.button(QMessageBox.StandardButton.No).click()
        else:
            QTimer.singleShot(50, click)
    QTimer.singleShot(150, click)


def cut_off_widgets(w):
    bad = []
    for child in w.findChildren(QAbstractButton) + w.findChildren(QLabel):
        if not child.isVisible() or not child.text():
            continue
        if child.width() + 1 < child.minimumSizeHint().width() and child.text() not in ('−', '+'):
            bad.append(f"{type(child).__name__} '{child.text()[:30]}' "
                       f"{child.width()}<{child.minimumSizeHint().width()}")
    return bad


def run_combo(w, kind, order, tag):
    w.input_bar.set_kind_silently(kind)
    w.input_bar.set_order_silently(order)
    w._reset(Rules(order, kind))
    w.run_operation("insert", "10 20 30 40 50 60 70 80 90 100")
    w.nav.end_btn.click(); pump()
    t = w.timeline
    check(t.op_index == len(t.operations) - 1 and not t.can_go_forward,
          f"{tag}: Skip to end lands on last step")
    for key in ("50", "10"):
        w.run_operation("delete", key)
    w.run_operation("search", "70")
    found = w.timeline.operations[-1].steps[-1]
    w.run_operation("search", "55")
    missing = w.timeline.operations[-1].steps[-1]
    check("70" in found.title and "55" in missing.title, f"{tag}: search found/missing")
    w.run_range("20 60")
    res = w.timeline.operations[-1].steps[-1].found
    check(res == (20, 30, 40, 60), f"{tag}: range 20 60 -> {res}")
    n = len(w.timeline.operations)
    w.run_range("60 20")
    check(len(w.timeline.operations) == n and "smaller number first"
          in w.input_bar.error_label.text(), f"{tag}: backwards range refused")
    w.nav.restart_btn.click(); pump()
    check(w.timeline.op_index == 0 and w.timeline.step_index == 0, f"{tag}: Restart")
    w.nav.next_btn.click(); w.nav.next_btn.click(); w.nav.back_btn.click(); pump()
    check(w.timeline.step_index == 1, f"{tag}: Next/Previous")
    w.sidebar.step_chosen.emit(2, 0); pump()
    check(w.timeline.op_index == 2, f"{tag}: History jump")
    for s in (st for op in w.timeline.operations for st in op.steps):
        if "(s)" in s.title + s.detail:
            problems.append(f"FAIL {tag}: lazy plural in '{s.title}'")
            break


def confirm_no(w, tag):
    before = (w.timeline, w.input_bar.order_box.currentIndex(),
              w.input_bar.kind_box.currentIndex())
    answer_no_later()
    w.input_bar.order_box.setCurrentIndex((before[1] + 1) % w.input_bar.order_box.count())
    pump()
    answer_no_later()
    w.input_bar.kind_box.setCurrentIndex((before[2] + 1) % w.input_bar.kind_box.count())
    pump()
    after = (w.timeline, w.input_bar.order_box.currentIndex(),
             w.input_bar.kind_box.currentIndex())
    check(after == before, f"{tag}: answering No keeps tree, order and type")


def main():
    app = QApplication(sys.argv)
    theme.apply(app)
    w = MainWindow()
    w.show(); pump()
    for scheme in (Qt.ColorScheme.Light, Qt.ColorScheme.Dark):
        app.styleHints().setColorScheme(scheme)
        pump()
        name = scheme.name.lower()
        for kind in TreeKind:
            for order in (3, 4, 7):
                run_combo(w, kind, order, f"{name} {kind.name} m={order}")
            w.resize(1250, 800); pump()
            w.grab().save(str(OUT / f"{name}-{kind.name}-m7.png"))
        confirm_no(w, name)
        # big tree, small and large window
        w._reset(Rules(3, TreeKind.BPLUS))
        w.input_bar.set_kind_silently(TreeKind.BPLUS); w.input_bar.set_order_silently(3)
        big = random.Random(1).sample(range(1, 999), 60)
        w.run_operation("insert", " ".join(map(str, big[:30])))
        w.run_operation("insert", " ".join(map(str, big[30:])))
        check(len(w.timeline.operations) == 60, f"{name}: 60 keys inserted in two batches")
        w.nav.end_btn.click(); pump()
        check(w.tree_view.transform().m11() >= 0.69, f"{name}: big tree not shrunk below 70%")
        w.showNormal(); w.resize(w.minimumSizeHint()); pump()
        bad = cut_off_widgets(w)
        check(not bad, f"{name}: nothing cut off at minimum size {w.width()}x{w.height()} {bad}")
        w.grab().save(str(OUT / f"{name}-minimum.png"))
        w.showMaximized(); pump()
        w.grab().save(str(OUT / f"{name}-maximized.png"))
        w.showNormal(); w.resize(1250, 800); pump()
    print("\n".join(log))
    print(f"\n{len(log)} passed, {len(problems)} problems")
    print("\n".join(problems))
    return 0


if __name__ == "__main__":
    sys.exit(main())
