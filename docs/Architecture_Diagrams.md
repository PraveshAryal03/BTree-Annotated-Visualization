# Architecture Diagrams

How the Python + Qt visualizer is put together. All paths are under
`visualizer/src/btree_stepper/`.

The diagrams are Mermaid, so they render on GitHub and diff like code. The
full UML set (use cases, a class diagram with the UI, and the B+ and B\*
algorithm flows) is in [`Diagrams/README.md`](../Diagrams/README.md). The older
PDFs in `Diagrams/archive-csharp/` describe the removed C# version and are kept
only as history.

---

## 1. Packages

`core/` is plain Python with no Qt. It builds trees and records steps.
`ui/` only draws what a step says. Nothing in `core/` imports `ui/`.

```mermaid
flowchart TB
    subgraph UI["ui/ (PySide6)"]
        MW[main_window.py] --> CT[controls.py]
        MW --> TV[tree_view.py]
        MW --> NP[narration_panel.py]
        MW --> SB[sidebar.py]
        TV --> LY[layout.py]
        TV --> DC[decor.py]
        TV --> VP[viewport.py]
        TV --> ZB[zoom_bar.py]
        TH[theme.py]
    end
    subgraph CORE["core/ (no Qt)"]
        RG[registry.py] --> BT[btree/]
        RG --> BP[bplus/]
        RG --> BS[bstar/]
        BT & BP & BS --> DS[descend.py]
        BT & BP & BS --> ST[steps.py]
        BT & BP & BS --> ND[node.py]
        TL[timeline.py]
        PR[parsing.py]
    end
    MW --> RG
    MW --> TL
    MW --> PR
```

`layout.py`, `decor.py` and `viewport.py` are pure math too, so they are
tested without a window.

---

## 2. Core types

Everything here is a frozen dataclass or a tuple. An algorithm never changes a
node; it builds new ones with `replace_at`, so every step can keep its own
snapshot of the tree.

```mermaid
classDiagram
    class Node {
        +tuple keys
        +tuple children
        +is_leaf
        +label()
    }
    class Rules {
        +int order
        +TreeKind kind
        +max_keys
        +min_keys
        +root_max_keys
        +uses_signposts
        +summary()
    }
    class Step {
        +Node tree
        +Phase phase
        +str title
        +str detail
        +focus
        +marked
        +warn
        +group
        +link
        +found
    }
    class Operation {
        +str kind
        +tuple keys
        +Node before
        +Node after
        +tuple steps
    }
    class Recorder {
        +add(step)
        +freeze()
    }
    class TreeAlgorithms {
        +insert
        +delete
        +search
        +range_search
        +validate
        +stored_keys
    }
    class Timeline {
        +add(operation)
        +forward()
        +back()
        +goto(op, step)
        +to_start()
        +to_end()
    }
    Operation "1" *-- "many" Step
    Step --> Node : snapshot
    Recorder ..> Step : collects
    TreeAlgorithms ..> Operation : returns
    Timeline "1" *-- "many" Operation
```

- `steps.py` holds `TreeKind`, `Rules`, `Phase`, `Step`, `Operation`,
  `Recorder` and `finish`. It is the shared contract.
- `registry.py` maps each `TreeKind` to a `TreeAlgorithms`. The UI looks
  algorithms up here, so it never imports a tree folder directly.
  `range_search` is `None` when a tree has none, and the UI disables the button.
- `descend.py` is the root-to-leaf walk every tree uses, with one compare step
  per key and one move step per level.
- `timeline.py` is the history: a list of operations and where the learner is
  inside them. `forward()` and `back()` return a new `Timeline`.

---

## 3. One insert, then one click of Next

The whole operation runs up front. Clicking **Next** only moves through steps
that already exist, so going back is free and nothing has to be undone.

```mermaid
sequenceDiagram
    actor Learner
    participant UI as MainWindow
    participant Reg as registry
    participant Alg as btree / bplus / bstar
    participant Rec as Recorder
    participant TL as Timeline
    participant View as TreeView + NarrationPanel

    Learner->>UI: type 25, press Insert
    UI->>Reg: algorithms_for(kind).insert
    UI->>Alg: insert(tree, 25, rules)
    loop every compare, move, split...
        Alg->>Rec: add(Step(snapshot, phase, title, detail, ...))
    end
    Alg-->>UI: Operation(steps)
    UI->>TL: add(operation)
    UI->>View: show first step

    Learner->>UI: press Next
    UI->>TL: forward()
    TL-->>UI: new Timeline
    UI->>View: draw step.tree, highlights, arrow, text
```

---

## 4. What a step asks the view to draw

| `Step` field | On screen |
|---|---|
| `focus` | Blue outline and the "working here" arrow (red when the node breaks a rule) |
| `compare_index` | Yellow key cell |
| `edge_to` | Highlighted edge down to the child |
| `marked` | Green key cells that just moved or arrived |
| `warn` | Red outline on a node that breaks a rule right now |
| `group` | Purple dashed outline on nodes taking part together |
| `link` | Highlighted leaf-to-leaf link (B+ range search) |
| `found` | Results strip for a range search |

Tree-kind extras come from `decor.py`: signpost shading for B+ and B*
internal keys, leaf links, and B* occupancy bars.
