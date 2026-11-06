"""Step-by-step insertion into a B+ tree of order m.

A leaf split COPIES the first key of the right half up: the key stays in the
leaf, and the parent only receives a signpost. An internal split works like a
B-tree split: the middle key MOVES up.
"""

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

    found = descend(rec, root, key, "insert", equal_goes_right=True)
    if found.found_index is not None:
        rec.add(Step(
            tree=root, phase=Phase.DONE, focus=found.path,
            compare_index=found.found_index,
            title=f"{key} is already in the tree, so it is not added again",
            detail=f"This B+ tree stores each key only once. {key} is already in the "
                   f"leaf {node_at(root, found.path).label()}, so nothing changes.",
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
        detail=f"Every key in a B+ tree lives in a leaf. {_neighbours(leaf, pos, key)} "
               "Keys inside a node always stay in sorted order.",
    ))
    return tree


def _neighbours(leaf: Node, pos: int, key: int) -> str:
    keys = leaf.keys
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
        rec.add(_overflow_step(tree, path, node, rules))
        tree, path = (_split_leaf(rec, tree, path) if node.is_leaf
                      else _split_internal(rec, tree, path))


def _overflow_step(tree: Node, path: Path, node: Node, rules: Rules) -> Step:
    mid = len(node.keys) // 2
    plan = (f"The right half will start at {node.keys[mid]}, and a copy of it goes up."
            if node.is_leaf else
            f"The middle key, {node.keys[mid]}, is the one that will move up.")
    return Step(
        tree=tree, phase=Phase.SPLIT, focus=path, warn=(path,), compare_index=mid,
        title=f"Too many keys: {node.label()} has {len(node.keys)}",
        detail=f"Order {rules.order} allows at most {rules.max_keys} keys in a node, so "
               f"this node must be split in two. {plan}",
    )


def _split_leaf(rec: Recorder, tree: Node, path: Path) -> tuple[Node, Path]:
    leaf = node_at(tree, path)
    mid = len(leaf.keys) // 2
    left, right = Node(leaf.keys[:mid]), Node(leaf.keys[mid:])
    up = right.keys[0]
    why = (f"In a B-tree {up} would move up and leave the leaf; here only a copy goes "
           f"up, because every key must stay in a leaf. The signpost {up} means \"keys "
           f"from {up} upward are on my right\". The leaves are now {left.label()} and "
           f"{right.label()}, linked left to right.")
    if not path:
        new_root = Node((up,), (left, right))
        rec.add(Step(
            tree=new_root, phase=Phase.COPY_UP, focus=(), group=((0,), (1,)),
            marked=(((), 0), ((1,), 0)),
            title=f"Split the leaf: copy {up} up into a new root",
            detail=f"{why} The leaf was the root, so the signpost needs a brand-new "
                   "root, and the tree grows one level taller.",
        ))
        return new_root, ()
    tree, parent_path, index = _add_to_parent(tree, path, up, left, right)
    right_path = parent_path + (index + 1,)
    rec.add(Step(
        tree=tree, phase=Phase.COPY_UP, focus=parent_path,
        group=(parent_path, parent_path + (index,), right_path),
        marked=((parent_path, index), (right_path, 0)),
        title=f"Split the leaf: copy {up} up into the parent",
        detail=f"{why} Next we check whether the parent got too full.",
    ))
    return tree, parent_path


def _split_internal(rec: Recorder, tree: Node, path: Path) -> tuple[Node, Path]:
    node = node_at(tree, path)
    mid = len(node.keys) // 2
    median = node.keys[mid]
    left = Node(node.keys[:mid], node.children[:mid + 1])
    right = Node(node.keys[mid + 1:], node.children[mid + 1:])
    why = (f"Internal nodes split like a B-tree: {median} moves up and does not stay "
           f"behind. It is only a signpost, and the real {median} is safe in a leaf, so "
           f"no copy is needed here. The halves are {left.label()} and {right.label()}.")
    if not path:
        new_root = Node((median,), (left, right))
        rec.add(Step(
            tree=new_root, phase=Phase.SPLIT, focus=(), group=((0,), (1,)),
            marked=(((), 0),),
            title=f"Split the internal node: {median} moves up into a new root",
            detail=f"{why} The node was the root, so the tree grows one level taller.",
        ))
        return new_root, ()
    tree, parent_path, index = _add_to_parent(tree, path, median, left, right)
    rec.add(Step(
        tree=tree, phase=Phase.SPLIT, focus=parent_path,
        group=(parent_path, parent_path + (index,), parent_path + (index + 1,)),
        marked=((parent_path, index),),
        title=f"Split the internal node: {median} moves up into the parent",
        detail=f"{why} Next we check whether the parent got too full.",
    ))
    return tree, parent_path


def _add_to_parent(tree: Node, path: Path, key: int, left: Node,
                   right: Node) -> tuple[Node, Path, int]:
    """Swap the child at ``path`` for two halves, with ``key`` between them."""
    parent_path, index = path[:-1], path[-1]
    parent = node_at(tree, parent_path)
    new_parent = Node(
        parent.keys[:index] + (key,) + parent.keys[index:],
        parent.children[:index] + (left, right) + parent.children[index + 1:],
    )
    return replace_at(tree, parent_path, new_parent), parent_path, index
