"""Step-by-step range search in a B-tree.

Keys live in every node and there are no leaf links, so we read the tree in
sorted order (left child, key, next child, ...). We only go into children
that can hold keys in the range, and we climb back up to read the key that
sits between two children. A B+ tree skips all that climbing.
"""

from __future__ import annotations

from ..node import Node, Path, node_at
from ..steps import Operation, Phase, Recorder, Rules, Step

CLIMB_TITLE = "Climb back up to"


def range_search(root: Node | None, low: int, high: int, rules: Rules) -> Operation:
    """Collect every key from ``low`` to ``high``. ``rules`` is unused, as in search."""
    if low > high:
        raise ValueError(f"The start of a range must not be larger than its end "
                         f"({low} > {high}).")
    rec = Recorder()
    if root is None:
        rec.add(Step(tree=None, phase=Phase.NOT_FOUND, title="The tree is empty",
                     detail=f"There are no keys, so nothing from {low} to {high} "
                            "can be found."))
        return Operation("range", (low, high), root, root, rec.freeze())

    rec.add(Step(
        tree=root, phase=Phase.START, focus=(),
        title=f"Start at the root {root.label()}",
        detail=f"To find every key from {low} to {high}, we read the tree in sorted "
               "order, but only go down into parts that can hold keys in the range.",
    ))
    found, _ = _visit(rec, root, (), low, high, ())
    rec.add(_final_step(root, rec.freeze(), low, high, found))
    return Operation("range", (low, high), root, root, rec.freeze())


def _visit(rec: Recorder, root: Node, path: Path, low: int, high: int,
           found: tuple[int, ...]) -> tuple[tuple[int, ...], bool]:
    """Read one subtree in order. Returns the results and whether we hit the end."""
    node = node_at(root, path)
    _skip_step(rec, root, path, low)
    for i in range(len(node.keys) + 1):
        if not node.is_leaf and _child_may_hold(node, i, low, high):
            child = path + (i,)
            rec.add(_down_step(root, path, i, low, high, found))
            found, stopped = _visit(rec, root, child, low, high, found)
            if stopped:
                return found, True
            if i < len(node.keys):
                rec.add(_up_step(root, child, path, i, found))
        if i == len(node.keys):
            return found, False
        key = node.keys[i]
        if key > high:
            rec.add(_stop_step(root, path, i, key, high, found))
            return found, True
        if key >= low:
            found += (key,)
            rec.add(_collect_step(root, path, i, key, low, high, found))
    return found, False


def _child_may_hold(node: Node, i: int, low: int, high: int) -> bool:
    """Child i holds keys between node.keys[i-1] and node.keys[i]."""
    above_floor = i == 0 or node.keys[i - 1] < high
    below_ceiling = i == len(node.keys) or node.keys[i] > low
    return above_floor and below_ceiling


def _skip_step(rec: Recorder, root: Node, path: Path, low: int) -> None:
    node = node_at(root, path)
    skipped = tuple(k for k in node.keys if k < low)
    if not skipped:
        return
    verb = "is" if len(skipped) == 1 else "are"
    if node.is_leaf:
        why = ", so we pass over it." if len(skipped) == 1 else ", so we pass over them."
    else:
        why = (", and so is everything in the children on the left, so we do not "
               "go down there.")
    rec.add(Step(
        tree=root, phase=Phase.COMPARE, focus=path, compare_index=len(skipped) - 1,
        title=f"Skip {_listed(skipped)}: smaller than {low}",
        detail=f"{_listed(skipped)} {verb} below {low}{why}",
    ))


def _down_step(root: Node, path: Path, i: int, low: int, high: int,
               found: tuple[int, ...]) -> Step:
    node = node_at(root, path)
    child = path + (i,)
    if i == 0:
        holds = f"Every key down there is smaller than {node.keys[0]}"
    elif i == len(node.keys):
        holds = f"Every key down there is bigger than {node.keys[-1]}"
    else:
        holds = f"Every key down there is between {node.keys[i - 1]} and {node.keys[i]}"
    return Step(
        tree=root, phase=Phase.MOVE, focus=child, edge_to=child, found=found,
        title=f"Go down to {node_at(root, child).label()}",
        detail=f"{holds}, so some of them may be from {low} to {high}.",
    )


def _up_step(root: Node, child: Path, parent: Path, i: int,
             found: tuple[int, ...]) -> Step:
    key = node_at(root, parent).keys[i]
    return Step(
        tree=root, phase=Phase.CHECK, focus=parent, edge_to=child,
        group=(child, parent), found=found,
        title=f"{CLIMB_TITLE} {node_at(root, parent).label()}",
        detail=f"We are done below {node_at(root, child).label()}. The next key in "
               f"sorted order is {key}, back up in the parent. A B-tree has no leaf "
               "links, so climbing back up is the only way to reach it.",
    )


def _collect_step(root: Node, path: Path, index: int, key: int, low: int, high: int,
                  found: tuple[int, ...]) -> Step:
    return Step(
        tree=root, phase=Phase.COLLECT, focus=path, compare_index=index,
        marked=((path, index),), found=found,
        title=f"Collect {key}",
        detail=f"{key} is inside the range {low} to {high}, so it joins the results. "
               f"Results so far: {_listed(found)}.",
    )


def _stop_step(root: Node, path: Path, index: int, key: int, high: int,
               found: tuple[int, ...]) -> Step:
    return Step(
        tree=root, phase=Phase.CHECK, focus=path, compare_index=index, found=found,
        title=f"{key} is past the end of the range, so we stop",
        detail=f"{key} > {high}. We are reading keys in sorted order, so every key "
               f"after {key} is bigger too.",
    )


def _final_step(root: Node, steps: tuple[Step, ...], low: int, high: int,
                found: tuple[int, ...]) -> Step:
    downs = sum(1 for s in steps if s.phase is Phase.MOVE)
    ups = sum(1 for s in steps if s.title.startswith(CLIMB_TITLE))
    why = (f"We went down {_times(downs)} and climbed back up {_times(ups)}. A B+ "
           "tree walks down once and then slides along its leaf links, so it never "
           "has to climb back up.")
    if downs == 0:
        why = "The whole tree is one node, so there was no climbing to do."
    if not found:
        return Step(tree=root, phase=Phase.NOT_FOUND, focus=(), found=found,
                    title=f"No keys from {low} to {high}",
                    detail=f"Every place those keys could be has been checked. {why}")
    plural = "" if len(found) == 1 else "s"
    return Step(tree=root, phase=Phase.DONE, focus=(), found=found,
                title=f"Found {len(found)} key{plural} from {low} to {high}",
                detail=f"In order: {_listed(found)}. {why}")


def _times(n: int) -> str:
    return "once" if n == 1 else f"{n} times"


def _listed(keys: tuple[int, ...]) -> str:
    return ", ".join(str(k) for k in keys)
