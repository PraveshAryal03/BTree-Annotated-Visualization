"""Step-by-step search in a B* tree: the B+ walk that always ends at a leaf."""

from __future__ import annotations

from ..descend import descend
from ..node import Node, node_at
from ..steps import Operation, Phase, Recorder, Rules, Step


def search(root: Node | None, key: int, rules: Rules) -> Operation:
    """Find ``key``. ``rules`` is unused here; every tree kind shares this signature."""
    rec = Recorder()
    if root is None:
        rec.add(Step(tree=None, phase=Phase.NOT_FOUND,
                     title="The tree is empty",
                     detail=f"There are no keys, so {key} cannot be found."))
        return Operation("search", (key,), root, root, rec.freeze())

    found = descend(rec, root, key, "find", equal_goes_right=True)
    if found.found_index is None:
        rec.add(Step(
            tree=root, phase=Phase.NOT_FOUND, focus=found.path,
            title=f"{key} is not in the tree",
            detail=f"Every key of a B* tree is stored in a leaf, and {key} is not "
                   "in the only leaf where it could be. So it is not in the tree.",
        ))
    else:
        rec.add(Step(
            tree=root, phase=Phase.FOUND, focus=found.path,
            compare_index=found.found_index,
            title=f"Found {key} in the leaf {node_at(root, found.path).label()}",
            detail="A B* tree keeps every key in a leaf, like a B+ tree, so a search "
                   "always walks all the way down, even past a signpost copy of the "
                   "key. A B-tree can stop higher up, because its upper keys are "
                   "real keys. We still visited only one node per level.",
        ))
    return Operation("search", (key,), root, root, rec.freeze())

