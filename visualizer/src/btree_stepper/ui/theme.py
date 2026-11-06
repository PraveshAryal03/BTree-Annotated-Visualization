"""Colors used by the visualizer, in one place."""

from btree_stepper.core import Phase

BACKGROUND = "#f7f8fa"
PANEL = "#ffffff"     # narration panel
NODE_FILL = "#ffffff"
NODE_BORDER = "#8a94a6"
TEXT = "#1f2733"
MUTED_TEXT = "#5b6575"
EDGE = "#a3abb9"

FOCUS = "#2563eb"     # current node and the arrow
COMPARE = "#fbbf24"   # key being compared
MARKED = "#86efac"    # key just added or moved
WARN = "#dc2626"      # node breaking a rule
SIGNPOST = "#dbe4ef"  # B+ / B* internal key: a copy that only points the way
GROUP = "#7c3aed"     # nodes taking part in a borrow, split, merge or redistribute
LINK = "#94a3b8"      # leaf-to-leaf link
OCCUPANCY_TRACK = "#e5e7eb"
OCCUPANCY_OK = "#16a34a"
OCCUPANCY_LOW = "#d97706"

PHASE_COLORS = {
    Phase.START: "#64748b",
    Phase.COMPARE: "#b45309",
    Phase.MOVE: "#2563eb",
    Phase.INSERT: "#15803d",
    Phase.SPLIT: "#dc2626",
    Phase.REMOVE: "#9333ea",
    Phase.BORROW: "#0e7490",
    Phase.MERGE: "#c2410c",
    Phase.CHECK: "#475569",
    Phase.FOUND: "#15803d",
    Phase.NOT_FOUND: "#b91c1c",
    Phase.DONE: "#15803d",
    Phase.COPY_UP: "#0f766e",
    Phase.LEAF_HOP: "#4f46e5",
    Phase.COLLECT: "#15803d",
    Phase.REDISTRIBUTE: "#0369a1",
    Phase.SPLIT_2_TO_3: "#be123c",
    Phase.MERGE_3_TO_2: "#a16207",
}
