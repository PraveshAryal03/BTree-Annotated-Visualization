"""Step-by-step insertion into a B-tree of order m."""

from __future__ import annotations

from ..descend import descend
from ..node import Node, Path, node_at, replace_at
from ..steps import Operation, Phase, Recorder, Rules, Step, finish


def insert(root: Node | None, key: int, rules: Rules) -> Operation:
    rec = Recorder()
    if root is None:
        tree = Node((key,))
        rec.add(Step(
            tree=tree, phase=Phase.INSERT, focus=(), marked=(((), 0),),
            title=f"The tree is empty: {key} becomes the root",
            detail=f"There is nothing to compare with yet, so we create the first "
                   f"node and put {key} in it. This node is both the root and a leaf.",
        ))
        return finish(rec, "insert", key, root, tree, rules)

    found = descend(rec, root, key, "insert")
    if found.found_index is not None:
        rec.add(Step(
            tree=root, phase=Phase.DONE, focus=found.path,
            compare_index=found.found_index,
            title=f"{key} is already in the tree",
            detail="This B-tree stores each key only once, so nothing changes.",
        ))
        return Operation("insert", (key,), root, root, rec.freeze())

    tree = _put_in_leaf(rec, root, found.path, found.position, key)
    tree = _split_while_full(rec, tree, found.path, rules)
    return finish(rec, "insert", key, root, tree, rules)


def _put_in_leaf(rec: Recorder, root: Node, path: Path, pos: int, key: int) -> Node:
    leaf = node_at(root, path)
    new_leaf = Node(leaf.keys[:pos] + (key,) + leaf.keys[pos:])
    tree = replace_at(root, path, new_leaf)
    rec.add(Step(
        tree=tree, phase=Phase.INSERT, focus=path, marked=((path, pos),),
        title=f"Put {key} into the leaf: {new_leaf.label()}",
        detail=f"New keys are always added to a leaf. {_neighbours(leaf, pos, key)} "
               "Keys inside a node always stay in sorted order.",
    ))
    return tree


def _neighbours(leaf: Node, pos: int, key: int) -> str:
    keys = leaf.keys
    if not keys:
        return ""
    if pos == 0:
        return f"{key} goes first, before {keys[0]}."
    if pos == len(keys):
        return f"{key} goes last, after {keys[-1]}."
    return f"{key} goes between {keys[pos - 1]} and {keys[pos]}."


def _split_while_full(rec: Recorder, tree: Node, path: Path, rules: Rules) -> Node:
    while True:
        node = node_at(tree, path)
        if len(node.keys) <= rules.max_keys:
            rec.add(Step(
                tree=tree, phase=Phase.CHECK, focus=path,
                title=f"{node.label()} has {len(node.keys)} of {rules.max_keys} keys: OK",
                detail=f"Order {rules.order} allows up to {rules.max_keys} keys per node, "
                       "so no split is needed and we are done fixing the tree.",
            ))
            return tree
        mid = len(node.keys) // 2
        rec.add(Step(
            tree=tree, phase=Phase.SPLIT, focus=path, warn=(path,), compare_index=mid,
            title=f"Too many keys: {node.label()} has {len(node.keys)}",
            detail=f"Order {rules.order} allows at most {rules.max_keys} keys in a node, "
                   "so this node is overfull and must be split into two nodes. "
                   f"The middle key, {node.keys[mid]}, is the one that will move up.",
        ))
        tree, path = _split(rec, tree, path)


def _split(rec: Recorder, tree: Node, path: Path) -> tuple[Node, Path]:
    node = node_at(tree, path)
    mid = len(node.keys) // 2
    median = node.keys[mid]
    left = Node(node.keys[:mid], node.children[:mid + 1])
    right = Node(node.keys[mid + 1:], node.children[mid + 1:])
    halves = f"{left.label()} and {right.label()}"
    why = (f"We pick the middle key {median} so the two halves are the same size "
           f"(or as close as possible).")

    if not path:
        new_root = Node((median,), (left, right))
        rec.add(Step(
            tree=new_root, phase=Phase.SPLIT, focus=(), marked=(((), 0),),
            title=f"Split: {median} moves up and becomes the new root",
            detail=f"{why} The node was the root, so there is no parent to receive "
                   f"{median}; we create a new root. The rest becomes {halves}. "
                   "This is the only way a B-tree grows taller.",
        ))
        return new_root, ()

    parent_path, index = path[:-1], path[-1]
    parent = node_at(tree, parent_path)
    new_parent = Node(
        parent.keys[:index] + (median,) + parent.keys[index:],
        parent.children[:index] + (left, right) + parent.children[index + 1:],
    )
    tree = replace_at(tree, parent_path, new_parent)
    rec.add(Step(
        tree=tree, phase=Phase.SPLIT, focus=parent_path,
        marked=((parent_path, index),),
        title=f"Split: {median} moves up into the parent",
        detail=f"{why} {median} goes up into the parent, and the keys left behind "
               f"become two nodes: {halves}. Now we check whether the parent "
               "itself got too full.",
    ))
    return tree, parent_path

