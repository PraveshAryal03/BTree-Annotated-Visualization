"""Step-by-step search in a B-tree."""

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

    found = descend(rec, root, key, "find")
    if found.found_index is None:
        rec.add(Step(tree=root, phase=Phase.NOT_FOUND, focus=found.path,
                     title=f"{key} is not in the tree",
                     detail=f"We checked every node where {key} could be and "
                            "reached a leaf without finding it."))
    else:
        rec.add(Step(tree=root, phase=Phase.FOUND, focus=found.path,
                     compare_index=found.found_index,
                     title=f"Found {key}!",
                     detail="Notice we only visited one node per level. That is why "
                            "B-tree search is fast even for huge trees."))
    return Operation("search", (key,), root, root, rec.freeze())
