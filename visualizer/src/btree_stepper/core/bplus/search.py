"""Step-by-step search in a B+ tree. The walk always ends at a leaf."""

from __future__ import annotations

from ..descend import descend
from ..node import Node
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
        rec.add(Step(tree=root, phase=Phase.NOT_FOUND, focus=found.path,
                     title=f"{key} is not in the tree",
                     detail=f"Every key in a B+ tree lives in a leaf, and this is the "
                            f"only leaf that could hold {key}. It is not here, so it "
                            "is not in the tree."))
    else:
        rec.add(Step(tree=root, phase=Phase.FOUND, focus=found.path,
                     compare_index=found.found_index,
                     title=f"Found {key} in the leaf!",
                     detail="A B-tree can stop as soon as it meets the key in any node. "
                            "A B+ tree always walks all the way to a leaf, because only "
                            "leaves hold real keys, so every search takes the same "
                            "number of steps down."))
    return Operation("search", (key,), root, root, rec.freeze())
