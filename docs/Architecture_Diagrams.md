# Architecture Diagrams — Annotation Components

**Author:** Saurav Bhusal (Director) · **Date:** 8 October 2026

Updates the inherited diagrams in `Diagrams/` to cover the annotation
components added this semester: the description panel, `StepDescriptions`, the
connector line and the `NodeBounds` map.

These are written as Mermaid rather than exported PDFs so they live in version
control, diff per commit, and render directly on GitHub. The inherited PDFs in
`Diagrams/` still describe the tree cores accurately and are not superseded.

---

## 1. Class diagram — annotation and rendering

```mermaid
classDiagram
    class BTree~T~ {
        +Insert(key, content)
        +Delete(key)
        +Search(key)
        -SendStatus(NodeStatus)
    }
    class BPlusTree~T~ {
        +Insert(key, content)
        +Delete(key)
        +Search(key)
        -SendStatus(NodeStatus)
    }
    class NodeStatus {
        <<enumeration>>
        Insert
        ISearching
        Inserted
        Split
        SplitResult
        SplitInsert
        NewRoot
        DSearching
        Deleted
        UnderFlow
        Merge
        Forfeit
        SSearching
        Found
    }
    class BufferBlock~Feedback~ {
        <<dataflow queue>>
        +SendAsync(feedback)
        +ReceiveAsync()
    }
    class Form1 {
        -GUITree _tree
        -Dictionary~long,GUINode~ nodeDictionary
        -long lastHighlightedID
        -long lastHighlightedAltID
        -int _activeKey
        -bool IsBPlusMode
        +ConsumeOneOutput()
        +ProcessFeedback(feedback)
        -SetStepDescription(text)
        -DrawStepConnector(g)
        -EdgePointToward(rect, toward)$
        +FormatKeys(keys, numKeys)$
    }
    class StepDescriptions {
        <<static>>
        +InsertStart(key, isBPlus)$
        +ISearching(nodeId, key, isBPlus)$
        +Inserted(nodeId, key, keys, n, first, isBPlus)$
        +Split(nodeId, isLeaf, isBPlus)$
        +SplitResultLower(...)$
        +SplitResultSibling(...)$
        +DSearching(nodeId, key, isBPlus)$
        +UnderFlow(...)$
        +Merge(...)$
        +SearchStart(key, isBPlus)$
        +Found(nodeId, isBPlus)$
    }
    class GUITree {
        +GUINode root
        +Dictionary~long,RectangleF~ NodeBounds
        +DrawTree(graphics, node, ...)
        +CalculateSubtreeWidth(node)
    }
    class GUINode {
        +long ID
        +int[] Keys
        +int NumKeys
        +bool IsLeaf
        +bool IsRoot
        +bool nodeHighlighted
        +float NodeWidth
        +DisplayNode(graphics, x, y)
    }

    BTree --> NodeStatus : emits
    BPlusTree --> NodeStatus : emits
    BTree --> BufferBlock : writes
    BPlusTree --> BufferBlock : writes
    BufferBlock <-- Form1 : one event per Step press
    Form1 ..> StepDescriptions : asks for step text
    Form1 --> GUITree : owns
    GUITree --> GUINode : draws
    GUITree ..> Form1 : NodeBounds feeds DrawStepConnector
```

**What changed this semester.** `StepDescriptions` is new, and `Form1` no
longer holds any narration text — it delegates every description. `NodeBounds`
is new on `GUITree`: it records each node's on-screen rectangle during drawing
so the connector can point at it.

---

## 2. Sequence diagram — one annotated insertion step

Shows what a single press of **Step** does. The loop runs once per press, which
is what makes the animation user-controlled.

```mermaid
sequenceDiagram
    actor Student
    participant UI as Form1 (Step button)
    participant Buf as BufferBlock
    participant Tree as BTree / BPlusTree
    participant Desc as StepDescriptions
    participant Draw as GUITree + panel1_Paint

    Note over Tree,Buf: Insert runs on a background task and<br/>queues one event per algorithmic move
    Tree->>Buf: Insert, ISearching, Inserted, Split, ...

    Student->>UI: press Step
    UI->>Buf: ReceiveAsync()
    Buf-->>UI: one feedback event

    UI->>UI: ProcessFeedback(feedback)
    UI->>UI: update nodeDictionary (keys, counts)
    UI->>UI: SetHighlightedNode(id, altId)

    UI->>Desc: Split(nodeId, isLeaf, isBPlusMode)
    Desc-->>UI: explanation text
    UI->>UI: SetStepDescription(text)

    UI->>Draw: Invalidate / repaint
    Draw->>Draw: DrawTree() records NodeBounds
    Draw->>Draw: DrawStepConnector() -> EdgePointToward()
    Draw-->>Student: tree, highlight, description, connector
```

---

## 3. Sequence diagram — B\*Tree overflow (planned)

Not yet implemented. Included because the distinction it shows is what the
instructor asked to be made explicit: a B\*Tree tries to **avoid** splitting,
and when it must split it produces **three** nodes from two, not two from one.

```mermaid
sequenceDiagram
    participant Node as Overfull node
    participant Sib as Adjacent sibling
    participant Parent
    participant UI as Annotation panel

    Node->>Sib: has room?

    alt sibling has room
        Node->>Sib: move keys across
        Node->>Parent: update separator
        Note over Node,Parent: no node created,<br/>tree does not grow
        UI-->>UI: "Redistributed - NO split happened"
    else sibling also full
        Note over Node,Parent: 2(m-1) keys + 1 separator = 2m-1 keys
        Node->>Parent: allocate one new node
        Parent->>Parent: spread 2m-1 keys over THREE nodes
        Parent->>Parent: two separators now in parent
        Note over Node,Parent: each node ends ~2/3 full
        UI-->>UI: "2 into 3 split - contrast with B-tree's 1 into 2"
    end
```

---

## 4. Status-to-narration coverage

Which events currently carry a description, by operation. Deletion coverage
came from the Producer's work this period; insertion and search were migrated
into `StepDescriptions` by the Director.

```mermaid
flowchart LR
    subgraph INS["Insertion - 7 of 7"]
        I1[Insert] --> I2[ISearching] --> I3[Inserted]
        I3 --> I4[Split] --> I5[SplitResult] --> I6[SplitInsert] --> I7[NewRoot]
    end
    subgraph SRCH["Search - 6 of 6"]
        S1[Search] --> S2[SSearching] --> S3[Found]
        S4[SearchRange] --> S5[FoundRange] --> S6[FoundRangeComplete]
    end
    subgraph DEL["Deletion - 12 of 12"]
        D1[Delete] --> D2[DSearching] --> D3[Deleted]
        D3 --> D4[UnderFlow] --> D5[Forfeit]
        D4 --> D6[Merge] --> D7[MergeParent] --> D8[MergeRoot]
    end
    subgraph BSTAR["B*Tree - 0 of 8, planned"]
        B1[BStarRedistribute] --> B2[BStarSplitTwoToThree]
        B3[BStarMergeThreeToTwo] --> B4[BStarRootShrink]
    end
```
