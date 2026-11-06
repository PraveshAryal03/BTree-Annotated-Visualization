"""Step-by-step deletion from a B-tree of order m.

Strategy (the one most textbooks use for order-m trees):
1. Find the key.
2. If it sits in an internal node, swap in its predecessor (the largest key
   of the left subtree) so the actual removal always happens in a leaf.
3. Remove from the leaf, then repair any node that dropped below the
   minimum by borrowing from a sibling, or merging with one.
"""

from __future__ import annotations

from ..descend import descend
from ..node import Node, Path, node_at, replace_at
from ..steps import Operation, Phase, Recorder, Rules, Step, finish


def count_keys(n: int) -> str:
    """``1 key``, ``2 keys``: narration reads better without "key(s)"."""
    return f"{n} key" if n == 1 else f"{n} keys"


def delete(root: Node | None, key: int, rules: Rules) -> Operation:
    rec = Recorder()
    if root is None:
        rec.add(Step(tree=None, phase=Phase.NOT_FOUND,
                     title="The tree is empty",
                     detail=f"There are no keys at all, so {key} cannot be deleted."))
        return Operation("delete", (key,), root, root, rec.freeze())

    found = descend(rec, root, key, "delete")
    if found.found_index is None:
        rec.add(Step(tree=root, phase=Phase.NOT_FOUND, focus=found.path,
                     title=f"{key} is not in the tree",
                     detail="We reached a leaf without finding it, so nothing is deleted."))
        return Operation("delete", (key,), root, root, rec.freeze())

    path, index = found.path, found.found_index
    if node_at(root, path).is_leaf:
        tree = _remove_from_leaf(rec, root, path, index, key)
        leaf_path = path
    else:
        tree, leaf_path = _replace_with_predecessor(rec, root, path, index, key)
    after = _fix_underflow(rec, tree, leaf_path, rules)   # None if the last key went
    return finish(rec, "delete", key, root, after, rules)


def _remove_from_leaf(rec: Recorder, root: Node, path: Path, index: int, key: int) -> Node:
    leaf = node_at(root, path)
    new_leaf = Node(leaf.keys[:index] + leaf.keys[index + 1:])
    tree = replace_at(root, path, new_leaf)
    rec.add(Step(
        tree=tree, phase=Phase.REMOVE, focus=path,
        title=f"Remove {key} from the leaf",
        detail=f"{key} is in a leaf, so we can simply take it out. "
               f"The leaf is now {new_leaf.label()}.",
    ))
    return tree


def _replace_with_predecessor(rec: Recorder, root: Node, path: Path, index: int,
                              key: int) -> tuple[Node, Path]:
    rec.add(Step(
        tree=root, phase=Phase.CHECK, focus=path, compare_index=index,
        title=f"{key} is in an internal node",
        detail=f"We can't just remove {key}: it separates the children below it. "
               f"Instead we replace it with its predecessor — the largest key that is "
               f"smaller than {key}. It lives in the left subtree, as far right as possible.",
    ))
    leaf_path = path + (index,)
    rec.add(Step(tree=root, phase=Phase.MOVE, focus=leaf_path, edge_to=leaf_path,
                 title=f"Go down to the left of {key}",
                 detail=f"Everything in this subtree is smaller than {key}."))
    while not node_at(root, leaf_path).is_leaf:
        last = len(node_at(root, leaf_path).children) - 1
        leaf_path = leaf_path + (last,)
        child = node_at(root, leaf_path)
        rec.add(Step(tree=root, phase=Phase.MOVE, focus=leaf_path, edge_to=leaf_path,
                     title=f"Keep going right: down to {child.label()}",
                     detail="We take the right-most pointer again. Going right always "
                            "leads to bigger keys, so the largest key in this subtree "
                            "is in its right-most leaf."))

    leaf = node_at(root, leaf_path)
    pred = leaf.keys[-1]
    holder = node_at(root, path)
    tree = replace_at(root, path, Node(
        holder.keys[:index] + (pred,) + holder.keys[index + 1:], holder.children))
    tree = replace_at(tree, leaf_path, Node(leaf.keys[:-1]))
    rec.add(Step(
        tree=tree, phase=Phase.REMOVE, focus=path, marked=((path, index),),
        title=f"Move {pred} up to take {key}'s place",
        detail=f"{pred} is the last key of the leaf, so it is the predecessor. It moves "
               f"up to replace {key}; the tree stays sorted because {pred} is still "
               f"bigger than everything on its left. The leaf loses {pred}.",
    ))
    return tree, leaf_path


def _fix_underflow(rec: Recorder, tree: Node, path: Path, rules: Rules) -> Node | None:
    while True:
        node = node_at(tree, path)
        if not path:
            return _fix_root(rec, tree)
        if len(node.keys) >= rules.min_keys:
            rec.add(Step(
                tree=tree, phase=Phase.CHECK, focus=path,
                title=f"{node.label()} has enough keys",
                detail=f"It has {count_keys(len(node.keys))}; the minimum is "
                       f"{rules.min_keys}. No repair is needed.",
            ))
            return tree
        rec.add(Step(
            tree=tree, phase=Phase.CHECK, focus=path, warn=(path,),
            title=f"Too few keys: {node.label()}",
            detail=f"Every node except the root needs at least {count_keys(rules.min_keys)}. "
                   f"This one has {len(node.keys)}, so we must repair it. "
                   "First we look at its neighbours (siblings) for a spare key.",
        ))
        repaired = _try_borrow(rec, tree, path, rules)
        if repaired is not None:
            return repaired
        tree, path = _merge(rec, tree, path)


def _fix_root(rec: Recorder, tree: Node) -> Node | None:
    if tree.keys:
        if not tree.is_leaf:
            rec.add(Step(
                tree=tree, phase=Phase.CHECK, focus=(),
                title=f"The root {tree.label()} is fine",
                detail="The root is the one node allowed to have fewer keys than the "
                       "minimum, as long as it has at least one. No more repair needed.",
            ))
        return tree
    if tree.is_leaf:
        rec.add(Step(tree=None, phase=Phase.REMOVE,
                     title="The tree is now empty",
                     detail="We removed the last key, so there are no nodes left."))
        return None
    new_root = tree.children[0]
    rec.add(Step(
        tree=new_root, phase=Phase.MERGE, focus=(),
        title="The root is empty, so its only child becomes the root",
        detail="After the merge the old root has no keys left. We drop it and the "
               "tree becomes one level shorter. This is the only way a B-tree shrinks.",
    ))
    return new_root


def _try_borrow(rec: Recorder, tree: Node, path: Path, rules: Rules) -> Node | None:
    parent_path, index = path[:-1], path[-1]
    parent = node_at(tree, parent_path)
    for side, sib_index in (("left", index - 1), ("right", index + 1)):
        if not 0 <= sib_index < len(parent.children):
            continue
        sibling = parent.children[sib_index]
        sib_path = parent_path + (sib_index,)
        spare = len(sibling.keys) > rules.min_keys
        rec.add(Step(
            tree=tree, phase=Phase.CHECK, focus=sib_path, warn=(path,),
            title=f"Look at the {side} sibling {sibling.label()}",
            detail=(f"It has {len(sibling.keys)} keys, more than the minimum "
                    f"{rules.min_keys}, so it can lend one." if spare else
                    f"It has only {count_keys(len(sibling.keys))} — the minimum — so it "
                    "cannot lend one without breaking the rule itself."),
        ))
        if spare:
            return _borrow(rec, tree, path, side)
    return None


def _borrow(rec: Recorder, tree: Node, path: Path, side: str) -> Node:
    parent_path, index = path[:-1], path[-1]
    parent = node_at(tree, parent_path)
    node = parent.children[index]
    if side == "left":
        sep_i, sib_i = index - 1, index - 1
        sibling = parent.children[sib_i]
        up, down = sibling.keys[-1], parent.keys[sep_i]
        new_node = Node((down,) + node.keys, sibling.children[-1:] + node.children)
        new_sib = Node(sibling.keys[:-1], sibling.children[:-1])
        marked_at = 0
    else:
        sep_i, sib_i = index, index + 1
        sibling = parent.children[sib_i]
        up, down = sibling.keys[0], parent.keys[sep_i]
        new_node = Node(node.keys + (down,), node.children + sibling.children[:1])
        new_sib = Node(sibling.keys[1:], sibling.children[1:])
        marked_at = len(node.keys)
    new_parent = Node(parent.keys[:sep_i] + (up,) + parent.keys[sep_i + 1:],
                      parent.children)
    tree = replace_at(tree, parent_path, new_parent)
    tree = replace_at(tree, parent_path + (sib_i,), new_sib)
    tree = replace_at(tree, path, new_node)
    rec.add(Step(
        tree=tree, phase=Phase.BORROW, focus=path,
        marked=((path, marked_at), (parent_path, sep_i)),
        title=f"Borrow through the parent: {up} goes up, {down} comes down",
        detail=f"We can't move {up} straight across, because the parent key {down} "
               f"sits between the two siblings. So {up} moves up into the parent and "
               f"{down} moves down into the node that was short. Order is preserved."
               + (" The sibling's nearest child subtree moves across too, so every "
                  "node keeps one more child than keys." if sibling.children else ""),
    ))
    return tree


def _merge(rec: Recorder, tree: Node, path: Path) -> tuple[Node, Path]:
    parent_path, index = path[:-1], path[-1]
    parent = node_at(tree, parent_path)
    left_i = index - 1 if index > 0 else index
    left, right = parent.children[left_i], parent.children[left_i + 1]
    sep = parent.keys[left_i]
    merged = Node(left.keys + (sep,) + right.keys, left.children + right.children)
    new_parent = Node(
        parent.keys[:left_i] + parent.keys[left_i + 1:],
        parent.children[:left_i] + (merged,) + parent.children[left_i + 2:],
    )
    tree = replace_at(tree, parent_path, new_parent)
    rec.add(Step(
        tree=tree, phase=Phase.MERGE, focus=parent_path + (left_i,),
        marked=((parent_path + (left_i,), len(left.keys)),),
        title=f"Merge: {left.label()} + {sep} + {right.label()} → {merged.label()}",
        detail=f"No sibling can spare a key, so we join the two siblings into one "
               f"node. The parent key {sep} that separated them comes down into the "
               f"middle. The result is {merged.label()}. The parent lost a key, so "
               "we check it next.",
    ))
    return tree, parent_path
