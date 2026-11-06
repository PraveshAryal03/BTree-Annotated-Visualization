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


def descend(rec: Recorder, root: Node, key: int, goal: str,
            equal_goes_right: bool = False) -> Descent:
    """Walk from the root toward ``key`` and record every decision.

    With ``equal_goes_right`` (B+ and B* trees) a key equal to a signpost in
    an internal node does not end the walk: the real key lives in a leaf, on
    the signpost's right, so the walk keeps going down.
    """
    rec.add(Step(
        tree=root, phase=Phase.START, focus=(),
        title=f"Start at the root {root.label()}",
        detail=f"To {goal} {key}, we always begin at the top of the tree "
               f"and work our way down, comparing {key} with the keys we meet.",
    ))
    path: Path = ()
    while True:
        node = node_at(root, path)
        signposts = equal_goes_right and not node.is_leaf
        position, found = _compare_keys(rec, root, path, node, key, signposts)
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
                  key: int, signposts: bool = False) -> tuple[int, bool]:
    for i, k in enumerate(node.keys):
        if key == k and signposts:
            rec.add(Step(
                tree=root, phase=Phase.COMPARE, focus=path, compare_index=i,
                title=f"Compare {key} with {k}: equal, but {k} is only a signpost",
                detail=f"In this tree every key lives in a leaf. The {k} here is a "
                       f"copy meaning \"keys from {k} upward are on my right\", so "
                       f"we keep going down on the right of {k}.",
            ))
            return i + 1, False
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
    if position > 0 and keys[position - 1] == key:
        return (f"We follow the pointer to the RIGHT of the signpost {key}, because "
                f"every key from {key} upward is down there — so the real {key} is too.")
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
