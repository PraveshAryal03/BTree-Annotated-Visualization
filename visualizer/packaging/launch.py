"""Entry point that PyInstaller freezes into the standalone app.

`--smoke-test` builds the real main window, runs one insert, prints a line and
quits. CI runs the frozen app this way to prove it starts on a machine with no
Python installed.
"""

import sys

from PySide6.QtCore import QTimer
from PySide6.QtWidgets import QApplication

from btree_stepper import __version__
from btree_stepper.ui import theme
from btree_stepper.ui.main_window import MainWindow


def _smoke_test(app: QApplication, window: MainWindow) -> None:
    window.run_operation("insert", "10 20 30 40")
    steps = len(window.timeline.operations)
    print(f"BTree Step Visualizer {__version__}: started, ran {steps} inserts")
    app.exit(0 if steps == 4 else 1)


def main() -> int:
    app = QApplication(sys.argv)
    theme.apply(app)
    window = MainWindow()
    window.show()
    if "--smoke-test" in sys.argv:
        QTimer.singleShot(0, lambda: _smoke_test(app, window))
    return app.exec()


if __name__ == "__main__":
    sys.exit(main())
