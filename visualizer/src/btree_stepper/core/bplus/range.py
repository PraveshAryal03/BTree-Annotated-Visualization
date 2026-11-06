"""Step-by-step range search: one walk down, then slide along the leaf links."""

from __future__ import annotations

from ..descend import Descent, descend
from ..node import Node, Path, leaf_paths, node_at
from ..steps import Operation, Phase, Recorder, Rules, Step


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

    start = descend(rec, root, low, "find the start of the range at",
                    equal_goes_right=True)
    found, last_path = _scan(rec, root, start, low, high)
    rec.add(_final_step(root, last_path, low, high, found))
    return Operation("range", (low, high), root, root, rec.freeze())


def _scan(rec: Recorder, root: Node, start: Descent, low: int,
          high: int) -> tuple[tuple[int, ...], Path]:
    """Read keys left to right, hopping between leaves, until one is past ``high``."""
    leaves = leaf_paths(root)
    leaf_index = leaves.index(start.path)
    position = start.position
    found: tuple[int, ...] = ()
    while True:
        path = leaves[leaf_index]
        leaf = node_at(root, path)
        for index in range(position, len(leaf.keys)):
            key = leaf.keys[index]
            if key > high:
                rec.add(_stop_step(root, path, index, key, high, found))
                return found, path
            found += (key,)
            rec.add(_collect_step(root, path, index, key, low, high, found))
        if leaf_index + 1 == len(leaves):
            rec.add(_last_leaf_step(root, path, found))
            return found, path
        leaf_index += 1
        position = 0
        rec.add(_hop_step(root, path, leaves[leaf_index], found))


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
        detail=f"{key} > {high}. Leaf keys are sorted from left to right across the "
               f"whole tree, so every key after {key} is bigger too.",
    )


def _last_leaf_step(root: Node, path: Path, found: tuple[int, ...]) -> Step:
    return Step(
        tree=root, phase=Phase.CHECK, focus=path, found=found,
        title=f"{node_at(root, path).label()} is the last leaf",
        detail="This leaf has no link to a next leaf, so there are no more keys to read.",
    )


def _hop_step(root: Node, path: Path, target: Path, found: tuple[int, ...]) -> Step:
    return Step(
        tree=root, phase=Phase.LEAF_HOP, focus=target, group=(path, target),
        link=(path, target), found=found,
        title=f"Follow the leaf link to {node_at(root, target).label()}",
        detail=f"We reached the end of {node_at(root, path).label()}. Its link leads "
               "straight to the next leaf, so we do not go back up the tree. A B-tree "
               "has no leaf links, so it would have to climb back through its "
               "internal nodes.",
    )


def _final_step(root: Node, path: Path, low: int, high: int, found: tuple[int, ...]) -> Step:
    why = ("That took just one walk down: it found where the range starts, and from "
           "there we only read along the leaves. A B-tree has no leaf links, so it "
           "would keep moving up and down between levels to read keys in order.")
    if not found:
        return Step(tree=root, phase=Phase.NOT_FOUND, focus=path, found=found,
                    title=f"No keys from {low} to {high}",
                    detail=f"The scan reached the end of the range without collecting "
                           f"anything. {why}")
    plural = "" if len(found) == 1 else "s"
    return Step(tree=root, phase=Phase.DONE, focus=path, found=found,
                title=f"Found {len(found)} key{plural} from {low} to {high}",
                detail=f"In order: {_listed(found)}. {why}")


def _listed(keys: tuple[int, ...]) -> str:
    return ", ".join(str(k) for k in keys)
