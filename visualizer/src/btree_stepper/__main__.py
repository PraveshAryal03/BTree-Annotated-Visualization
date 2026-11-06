"""Run with:  python -m btree_stepper"""

import sys

from PySide6.QtGui import QFont
from PySide6.QtWidgets import QApplication

from btree_stepper.ui.main_window import MainWindow


def main() -> int:
    app = QApplication(sys.argv)
    app.setStyle("Fusion")
    app.setFont(QFont("Segoe UI", 10))
    window = MainWindow()
    window.show()
    return app.exec()


if __name__ == "__main__":
    sys.exit(main())
