# Qt in 5 minutes (for this project)

## What Qt is

**Qt is not a programming language.** It is a large, free, cross-platform
library for building desktop apps with windows, buttons and drawing. It is
written in C++, but you can use it from **Python** through **PySide6** (the
official binding from The Qt Company). The same code runs on Windows, macOS
and Linux.

Compared with the old C# WinForms GUI:

| WinForms (old)               | Qt / PySide6 (new)                       |
|------------------------------|------------------------------------------|
| Windows only                 | Windows, macOS, Linux                    |
| Form designer + Designer.cs  | Plain Python code (or Qt Designer .ui)   |
| `Panel` + manual `Paint`     | `QGraphicsScene` / `QGraphicsView`       |
| Events (`button.Click +=`)   | Signals and slots (`button.clicked.connect`) |

## The four ideas you need

**1. Widgets** are the building blocks: `QPushButton`, `QLabel`,
`QLineEdit`, `QComboBox`, `QListWidget`. A window is a widget that holds
other widgets.

**2. Layouts** arrange widgets automatically so the window resizes nicely:
`QHBoxLayout` (left to right) and `QVBoxLayout` (top to bottom).

```python
row = QHBoxLayout()
row.addWidget(QLabel("Value:"))
row.addWidget(QLineEdit())
```

**3. Signals and slots** are how Qt reports events. A widget *emits* a
signal; you *connect* it to any Python function.

```python
button = QPushButton("Next step")
button.clicked.connect(self.go_forward)   # call go_forward() on click
```

Our own widgets declare custom signals too, e.g. in `ui/controls.py`:

```python
class NavBar(QWidget):
    forward = Signal()        # emitted when Next is pressed
```

**4. QGraphicsScene / QGraphicsView** is Qt's 2-D drawing canvas. You add
shapes (`addRect`, `addLine`, `addPolygon`, `addSimpleText`) to a *scene*;
the *view* shows it and can zoom to fit. `ui/tree_view.py` redraws the scene
for every step.

## How this app fits together

```
 typed text ─► InputBar ──signal──► MainWindow.run_operation
                                        │ calls core.insert/delete/search
                                        ▼
                              Operation (list of Steps)
                                        │ added to Timeline
 Next / Previous ─► NavBar ──signal──► MainWindow._move(timeline.forward())
                                        │
                                        ▼ refresh()
                 TreeView.show_step(step)   NarrationPanel.show_step(step)
```

The key design rule: **the core never touches Qt, and the UI never changes
the tree.** The core produces a list of frozen snapshots; the UI only picks
which one to display. That is why Previous/Next can never get out of sync
with the drawing.

## Running the app

```bash
python -m btree_stepper
```

## Useful links

- Qt for Python docs: https://doc.qt.io/qtforpython-6/
- Widgets tutorial: https://doc.qt.io/qtforpython-6/tutorials/basictutorial/widgets.html
- Signals and slots: https://doc.qt.io/qtforpython-6/tutorials/basictutorial/signals_and_slots.html
