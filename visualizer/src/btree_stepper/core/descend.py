"""The walk from the root down to a key, shared by search, insert and delete.

Each comparison becomes its own step, so the learner sees *why* the walk goes
left, right, or between two keys.
"""

from __future__ import annotations

from dataclasses import dataclass

from .node import Node, Path, node_at
from .steps import Phase, Recorder, Step


@dataclass(frozen=True)
class Descent:
    path: Path               # node where the walk stopped
    found_index: int | None  # index of the key in that node, if found
    position: int            # where the key would go in that node


def descend(rec: Recorder, root: Node, key: int, goal: str) -> Descent:
    """Walk from the root toward ``key`` and record every decision."""
    rec.add(Step(
        tree=root, phase=Phase.START, focus=(),
        title=f"Start at the root {root.label()}",
        detail=f"To {goal} {key}, we always begin at the top of the tree "
               f"and work our way down, comparing {key} with the keys we meet.",
    ))
    path: Path = ()
    while True:
        node = node_at(root, path)
        position, found = _compare_keys(rec, root, path, node, key)
        if found:
            return Descent(path, position, position)
        if node.is_leaf:
            rec.add(Step(
                tree=root, phase=Phase.CHECK, focus=path,
                title=f"{node.label()} is a leaf",
                detail="A leaf has no children below it, so the walk ends here. "
                       f"If {key} were in the tree, it would have to be in this node.",
            ))
            return Descent(path, None, position)
        path = path + (position,)
        rec.add(Step(
            tree=root, phase=Phase.MOVE, focus=path, edge_to=path,
            title=f"Go down to {node_at(root, path).label()}",
            detail=_direction_text(node, position, key),
        ))


def _compare_keys(rec: Recorder, root: Node, path: Path, node: Node,
                  key: int) -> tuple[int, bool]:
    for i, k in enumerate(node.keys):
        if key == k:
            rec.add(Step(
                tree=root, phase=Phase.COMPARE, focus=path, compare_index=i,
                title=f"Compare {key} with {k}: they are equal",
                detail=f"{key} = {k}, so we found {key} in {node.label()}.",
            ))
            return i, True
        if key < k:
            rec.add(Step(
                tree=root, phase=Phase.COMPARE, focus=path, compare_index=i,
                title=f"Compare {key} with {k}: {key} is smaller",
                detail=f"{key} < {k}. Keys are sorted left to right, so {key} "
                       f"must be on the left side of {k}. We stop comparing here.",
            ))
            return i, False
        more = "Check the next key." if i + 1 < len(node.keys) else \
            f"There are no more keys, so {key} is bigger than all of them."
        rec.add(Step(
            tree=root, phase=Phase.COMPARE, focus=path, compare_index=i,
            title=f"Compare {key} with {k}: {key} is bigger",
            detail=f"{key} > {k}, so {key} belongs to the right of {k}. {more}",
        ))
    return len(node.keys), False


def _direction_text(node: Node, position: int, key: int) -> str:
    keys = node.keys
    if position == 0:
        where = f"the pointer to the LEFT of {keys[0]}"
        why = f"every key down there is smaller than {keys[0]}"
    elif position == len(keys):
        where = f"the pointer to the RIGHT of {keys[-1]}"
        why = f"every key down there is bigger than {keys[-1]}"
    else:
        low, high = keys[position - 1], keys[position]
        where = f"the pointer BETWEEN {low} and {high}"
        why = f"every key down there is between {low} and {high}"
    return f"We follow {where}, because {why} — and that is where {key} fits."
