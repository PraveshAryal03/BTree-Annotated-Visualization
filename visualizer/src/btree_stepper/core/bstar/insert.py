"""Step-by-step insertion into a B* tree of order m.

The key goes into a leaf, as in a B+ tree. If that overfills the leaf, a B*
tree tries, in order: redistribute into a sibling with room, split two full
nodes into three, and only at the root split one node into two. See
``grow.py`` for those moves.
"""

from __future__ import annotations

from ..descend import descend
from ..node import Node, Path, node_at, replace_at
from ..steps import Operation, Phase, Recorder, Rules, Step, finish
from .grow import split_2_to_3, split_root, try_redistribute


def insert(root: Node | None, key: int, rules: Rules) -> Operation:
    rec = Recorder()
    if root is None:
        tree = Node((key,))
        rec.add(Step(
            tree=tree, phase=Phase.INSERT, focus=(), marked=(((), 0),),
            title=f"The tree is empty: {key} becomes the root",
            detail=f"We create the first node and put {key} in it. It is both the "
                   "root and a leaf. A B* tree keeps every key in a leaf, so this "
                   "leaf will hold keys until it fills up.",
        ))
        return finish(rec, "insert", key, root, tree, rules)

    found = descend(rec, root, key, "insert", equal_goes_right=True)
    if found.found_index is not None:
        rec.add(Step(
            tree=root, phase=Phase.DONE, focus=found.path,
            compare_index=found.found_index,
            title=f"{key} is already in the tree",
            detail="This B* tree stores each key only once, so nothing changes.",
        ))
        return Operation("insert", (key,), root, root, rec.freeze())

    tree = _put_in_leaf(rec, root, found.path, found.position, key)
    tree = _fix_overflow(rec, tree, found.path, rules)
    return finish(rec, "insert", key, root, tree, rules)


def _put_in_leaf(rec: Recorder, root: Node, path: Path, pos: int, key: int) -> Node:
    leaf = node_at(root, path)
    new_leaf = Node(leaf.keys[:pos] + (key,) + leaf.keys[pos:])
    tree = replace_at(root, path, new_leaf)
    keys = leaf.keys
    where = (f"{key} goes first, before {keys[0]}." if pos == 0 else
             f"{key} goes last, after {keys[-1]}." if pos == len(keys) else
             f"{key} goes between {keys[pos - 1]} and {keys[pos]}.")
    rec.add(Step(
        tree=tree, phase=Phase.INSERT, focus=path, marked=((path, pos),),
        title=f"Put {key} into the leaf: {new_leaf.label()}",
        detail=f"In a B* tree, as in a B+ tree, every key is stored in a leaf. "
               f"{where} Keys inside a node always stay in sorted order.",
    ))
    return tree


def _fix_overflow(rec: Recorder, tree: Node, path: Path, rules: Rules) -> Node:
    """Repair overfull nodes from the leaf upward until one fits."""
    while True:
        node = node_at(tree, path)
        limit = rules.root_max_keys if not path else rules.max_keys
        if len(node.keys) <= limit:
            rec.add(_fits_step(tree, path, node, rules))
            return tree
        if not path:
            return split_root(rec, tree, rules)
        rec.add(Step(
            tree=tree, phase=Phase.CHECK, focus=path, warn=(path,),
            title=f"Too many keys: {node.label()} has {len(node.keys)}",
            detail=f"Order {rules.order} allows at most {rules.max_keys} keys in a "
                   "node. A B-tree would split this node 1→2 right now. A B* tree "
                   "first looks for a neighbour with room, so that nodes stay about "
                   "two-thirds full instead of half full.",
        ))
        shared = try_redistribute(rec, tree, path, rules)
        if shared is not None:
            return shared
        tree, path = split_2_to_3(rec, tree, path, rules)


def _fits_step(tree: Node, path: Path, node: Node, rules: Rules) -> Step:
    count = len(node.keys)
    limit = rules.root_max_keys if not path else rules.max_keys
    if not path and count > rules.max_keys:
        detail = (f"Any other node may hold only {rules.max_keys} keys, but a B* root "
                  f"may hold up to {limit}. Letting the root fill up first means "
                  f"that when it does split, both halves get at least "
                  f"{rules.min_keys} keys and are two-thirds full from the start.")
    else:
        detail = (f"A {'root' if not path else 'node'} may hold up to {limit} keys "
                  f"at order {rules.order}, so nothing needs to change here.")
    return Step(
        tree=tree, phase=Phase.CHECK, focus=path,
        title=f"{node.label()} has {count} of {limit} keys: OK",
        detail=detail,
    )
