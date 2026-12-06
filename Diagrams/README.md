# UML diagrams

These diagrams describe the Python + Qt visualizer on `main`. They are written
in Mermaid, so GitHub draws them on this page and they can be edited like code.
To export one as an image, paste its block into <https://mermaid.live>.

All paths are under `visualizer/src/btree_stepper/`. The package diagram and the
"one insert, then one click of Next" sequence are in
[`docs/Architecture_Diagrams.md`](../docs/Architecture_Diagrams.md).

The PDFs in [`archive-csharp/`](archive-csharp/) are from the earlier C#
design. None of those classes exist any more; they are kept only as history.

| # | Diagram | Shows |
|---|---|---|
| 1 | Use cases | What a learner can do with the app |
| 2 | Classes | Core types, the registry, the timeline and the UI widgets |
| 3 | Button click | A click going through `MainWindow`, the registry, an algorithm, `Timeline` and the redraw |
| 4 | B+ insert | Leaf split with copy-up, internal split with move-up |
| 5 | B+ delete | Borrow, merge and the stale-signpost refresh |
| 6 | B\* insert | Redistribute first, then the 2→3 split, then the root split |

## 1. Use cases

One actor: a learner (a student, or a professor running a demo). Every
operation is recorded as steps, which the learner then walks through.

```mermaid
flowchart LR
    learner(["Learner"])

    subgraph app["B-tree Step Visualizer"]
        kind(["Choose tree type: B-tree, B+ tree or B* tree"])
        order(["Choose order m (3 to 7)"])
        insert(["Insert one or more keys"])
        delete(["Delete one or more keys"])
        search(["Search for a key"])
        range(["Search a range of keys"])
        clear(["Clear the tree"])
        step(["Step through an operation"])
        history(["Jump to any step in the history"])
        play(["Auto-play at a chosen speed"])
        zoom(["Zoom and pan a large tree"])
        confirm(["Confirm starting a new, empty tree"])
    end

    learner --- kind & order & insert & delete & search & range
    learner --- clear & step & history & play & zoom
    kind -. "includes, when a tree exists" .-> confirm
    order -. "includes, when a tree exists" .-> confirm
    insert -. includes .-> step
    delete -. includes .-> step
    search -. includes .-> step
    range -. includes .-> step
```

Range search works on all three trees. On the B+ and B\* trees it walks the
leaf links; on the B-tree it does an in-order walk that skips subtrees outside
the range.

## 2. Classes

Everything in `core/` is a frozen dataclass or a plain function, and none of it
imports Qt. The UI classes are Qt widgets that talk to each other through
signals; only `MainWindow` knows about the core.

```mermaid
classDiagram
    direction LR

    class TreeKind {
        <<enumeration>>
        BTREE
        BPLUS
        BSTAR
    }
    class Phase {
        <<enumeration>>
        START
        COMPARE
        MOVE
        INSERT
        SPLIT
        REMOVE
        BORROW
        MERGE
        CHECK
        FOUND
        NOT_FOUND
        DONE
        COPY_UP
        LEAF_HOP
        COLLECT
        REDISTRIBUTE
        SPLIT_2_TO_3
        MERGE_3_TO_2
    }
    class Node {
        <<frozen>>
        +keys: tuple~int~
        +children: tuple~Node~
        +is_leaf: bool
        +label() str
    }
    class Rules {
        <<frozen>>
        +order: int
        +kind: TreeKind
        +max_keys: int
        +min_keys: int
        +root_max_keys: int
        +uses_signposts: bool
        +summary() str
    }
    class Step {
        <<frozen>>
        +tree: Node
        +phase: Phase
        +title: str
        +detail: str
        +focus, group, warn
        +marked, link, found
        +compare_index, edge_to
    }
    class Operation {
        <<frozen>>
        +kind: str
        +keys: tuple~int~
        +before: Node
        +after: Node
        +steps: tuple~Step~
        +name: str
    }
    class Recorder {
        +add(step)
        +freeze() tuple~Step~
    }
    class TreeAlgorithms {
        <<frozen>>
        +insert(tree, key, rules) Operation
        +delete(tree, key, rules) Operation
        +search(tree, key, rules) Operation
        +range_search(tree, low, high, rules) Operation
        +validate(tree, rules)
        +stored_keys(tree) tuple~int~
    }
    class registry {
        <<module>>
        +algorithms_for(kind) TreeAlgorithms
    }
    class Timeline {
        <<frozen>>
        +rules: Rules
        +operations: tuple~Operation~
        +op_index: int
        +step_index: int
        +latest_tree: Node
        +current_step: Step
        +add(operation) Timeline
        +forward() Timeline
        +back() Timeline
        +goto(op, step) Timeline
        +to_start() Timeline
        +to_end() Timeline
    }

    class MainWindow {
        +timeline: Timeline
        +run_operation(kind, text)
        +run_range(text)
        +change_order(order)
        +change_kind(kind)
        +clear_tree()
        +refresh()
    }
    class InputBar {
        <<QWidget>>
        signal operation_requested(kind, text)
        signal range_requested(text)
        signal order_changed(order)
        signal kind_changed(kind)
        signal clear_requested()
    }
    class NavBar {
        <<QWidget>>
        signal restart / back / forward / to_end
        signal play_toggled(on)
        signal speed_changed(ms)
    }
    class Sidebar {
        <<QWidget>>
        signal step_chosen(op, step)
        +show_timeline(timeline)
    }
    class TreeView {
        <<QGraphicsView>>
        +show_step(step, rules)
        +zoom_by(steps)
        +fit_to_window()
    }
    class ZoomBar {
        <<QFrame>>
        signal zoom_in / zoom_out / fit
    }
    class NarrationPanel {
        <<QFrame>>
        +set_rules(rules)
        +show_step(step, counter)
    }

    Node "1" o-- "0..m" Node : children
    Rules --> TreeKind
    Step --> Phase
    Step --> Node : snapshot
    Operation "1" *-- "1..*" Step
    Recorder ..> Step : collects
    TreeAlgorithms ..> Operation : returns
    TreeAlgorithms ..> Recorder : uses
    registry "1" o-- "3" TreeAlgorithms : one per TreeKind
    Timeline "1" *-- "0..*" Operation
    Timeline --> Rules

    MainWindow *-- InputBar
    MainWindow *-- NavBar
    MainWindow *-- Sidebar
    MainWindow *-- TreeView
    MainWindow *-- NarrationPanel
    TreeView *-- ZoomBar
    MainWindow --> Timeline
    MainWindow ..> registry : algorithms_for
```

The pure helpers that `TreeView` uses (`layout.py`, `decor.py` and
`viewport.py`) are left out to keep the picture readable. They take a `Node`,
`Rules` or `Step` and return boxes, decorations or a zoom level, and they are
tested without a window.

## 3. A button click, start to finish

The learner types `25 40` and presses **Insert**. Each key becomes its own
`Operation`, all of them are computed at once, and the view jumps to the first
step of the first new operation. **Next** never runs an algorithm: it only moves
through steps that already exist.

```mermaid
sequenceDiagram
    actor Learner
    participant IB as InputBar
    participant MW as MainWindow
    participant Reg as registry
    participant Alg as insert (btree / bplus / bstar)
    participant TL as Timeline
    participant TV as TreeView
    participant NP as NarrationPanel
    participant SB as Sidebar

    Learner->>IB: type "25 40", press Insert
    IB->>MW: operation_requested("insert", "25 40")
    MW->>MW: parse_keys("25 40") → (25, 40)
    MW->>Reg: algorithms_for(rules.kind)
    Reg-->>MW: TreeAlgorithms
    loop for each key
        MW->>Alg: insert(timeline.latest_tree, key, rules)
        Alg-->>MW: Operation (every step already recorded)
        MW->>TL: add(operation)
        TL-->>MW: new Timeline
    end
    MW->>TL: goto(first new operation, step 0)
    TL-->>MW: new Timeline
    MW->>MW: refresh()
    MW->>TV: show_step(current_step, rules)
    MW->>NP: show_step(current_step, "Operation 1 of 2 · Step 1 of N")
    MW->>SB: show_timeline(timeline)
    MW->>MW: enable or disable Back / Next

    Learner->>MW: press Next (button, → key or auto-play timer)
    MW->>TL: forward()
    TL-->>MW: new Timeline
    MW->>MW: refresh()
    MW->>TV: show_step(next step, rules)
    MW->>NP: show_step(next step, "Operation 1 of 2 · Step 2 of N")
    MW->>SB: show_timeline(timeline)
```

If the text cannot be parsed, `MainWindow` shows the error under the input box
and stops before calling the registry.

## 4. B+ tree insert (`core/bplus/insert.py`)

A leaf split copies the first key of the right half up; that key also stays in
the leaf. An internal split moves its middle key up, the same way a B-tree does.

```mermaid
flowchart TD
    start([insert key]) --> empty{Tree empty?}
    empty -- yes --> newroot[key becomes a one-key root leaf] --> done
    empty -- no --> descend[Descend from the root to a leaf,<br/>one compare step per key]
    descend --> dup{key already in the leaf?}
    dup -- yes --> reject[Report the duplicate, tree unchanged] --> done
    dup -- no --> put[Put key into the leaf in sorted order]
    put --> check{Node has more than<br/>m − 1 keys?}
    check -- no --> ok[Step: node fits] --> done
    check -- yes --> leaf{Is it a leaf?}
    leaf -- yes --> splitleaf[Split the leaf in two.<br/>COPY the first key of the right half up:<br/>it stays in the leaf as well]
    leaf -- no --> splitint[Split the internal node.<br/>MOVE the middle key up]
    splitleaf --> wasroot{Was it the root?}
    splitint --> wasroot
    wasroot -- yes --> grow[New root above the two halves:<br/>the tree is one level taller] --> done
    wasroot -- no --> parent[Add the signpost to the parent,<br/>then check the parent] --> check
    done([Finish: summary step])
```

## 5. B+ tree delete (`core/bplus/delete.py`)

Keys are only ever removed from leaves. Borrowing from a leaf moves a key
straight across and then fixes the parent's signpost. A leaf merge throws the
signpost away, because it was only a copy. Last of all, any signpost that still
names the deleted key is changed to name a key that exists.

```mermaid
flowchart TD
    start([delete key]) --> empty{Tree empty?}
    empty -- yes --> nf[Nothing to delete] --> done
    empty -- no --> descend[Descend to the only leaf that could hold key]
    descend --> found{key in the leaf?}
    found -- no --> nf
    found -- yes --> remove[Remove key from the leaf]
    remove --> isroot{Is this node the root?}
    isroot -- yes --> root{Root has keys?}
    root -- yes --> refresh
    root -- "no, and it is a leaf" --> gone[The tree is now empty] --> refresh
    root -- "no, it has one child" --> shrink[The only child becomes the root:<br/>the tree is one level shorter] --> refresh
    isroot -- no --> enough{At least min_keys?}
    enough -- yes --> refresh
    enough -- no --> sib{A neighbour has a spare key?}
    sib -- "yes, leaf" --> borrowleaf[Borrow a key straight across,<br/>then update the parent signpost]
    sib -- "yes, internal" --> borrowint[Rotate through the parent:<br/>one key goes up, the separator comes down]
    borrowleaf --> refresh
    borrowint --> refresh
    sib -- no --> merge{Merging leaves?}
    merge -- yes --> mleaf[Merge the two leaves.<br/>The signpost between them is deleted]
    merge -- no --> mint[Merge the two internal nodes.<br/>The separator comes down into them]
    mleaf --> up[The parent lost a key:<br/>check the parent]
    mint --> up
    up --> isroot
    refresh[Does a signpost still name the deleted key?<br/>If so, change it to the first key on its right] --> done
    done([Finish: summary step])
```

## 6. B\* tree insert (`core/bstar/insert.py`, `core/bstar/grow.py`)

A B\* tree only creates a node when it has to. An overfull node first tries to
share keys with a neighbour. If both neighbours are full, it splits two full
nodes into three. Only the root splits 1→2, and the root may hold more keys
than other nodes so that both halves still meet the two-thirds rule.

```mermaid
flowchart TD
    start([insert key]) --> empty{Tree empty?}
    empty -- yes --> newroot[key becomes a one-key root leaf] --> done
    empty -- no --> descend[Descend to a leaf]
    descend --> dup{key already present?}
    dup -- yes --> reject[Report the duplicate, tree unchanged] --> done
    dup -- no --> put[Put key into the leaf]
    put --> limit{More keys than allowed?<br/>root: root_max_keys<br/>other nodes: m − 1}
    limit -- no --> ok[Step: node fits] --> done
    limit -- yes --> isroot{Is it the root?}
    isroot -- yes --> rootsplit[Split the root 1→2 under a new root:<br/>the only way the tree grows taller] --> done
    isroot -- no --> left{Left sibling has room?}
    left -- yes --> redis[Redistribute: share keys evenly<br/>with that sibling and update the separator.<br/>No new node]
    left -- no --> right{Right sibling has room?}
    right -- yes --> redis
    right -- no --> split23[Split 2→3: pool the node, a full sibling<br/>and the separator, deal them into three<br/>nodes about two-thirds full, and put<br/>two separators in the parent]
    redis --> done
    split23 --> parent[The parent gained a child:<br/>check the parent] --> limit
    done([Finish: summary step])
```

For leaves, a separator that goes up during redistribution or a 2→3 split is a
copy of a leaf key (the B+ layout). For internal nodes, separators move up and
down through the parent, as in a B-tree.

## Checked against the code

Each diagram was checked against `main` when it was drawn:

| Diagram | Checked against |
|---|---|
| Use cases | `ui/controls.py`, `ui/main_window.py`, `ui/zoom_bar.py`, `core/registry.py` |
| Classes | `core/steps.py`, `core/node.py`, `core/timeline.py`, `core/registry.py`, `ui/*.py` |
| Button click | `MainWindow.run_operation`, `MainWindow.refresh`, `Timeline.add` and `goto` |
| B+ insert | `insert`, `_split_while_full`, `_split_leaf`, `_split_internal` |
| B+ delete | `delete`, `_fix_underflow`, `_fix_root`, `_try_borrow`, `_merge`, `_refresh_signpost` |
| B\* insert | `insert`, `_fix_overflow`, `try_redistribute`, `split_2_to_3`, `split_root` |

If you change one of these functions, update the matching diagram in the same PR.
