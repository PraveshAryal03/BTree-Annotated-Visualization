"""Step-by-step deletion from a B+ tree of order m.

1. Find the key. It is always in a leaf, so remove it there.
2. Repair a node that dropped below the minimum. Leaves borrow straight across
   and update the signpost, or merge and drop the signpost. Internal nodes
   borrow through the parent or merge around it, exactly like a B-tree.
3. If a signpost still shows the deleted key, replace it with a real key.
"""

from __future__ import annotations

from ..btree.delete import count_keys
from ..descend import descend
from ..node import Node, Path, node_at, replace_at
from ..steps import Operation, Phase, Recorder, Rules, Step, finish


def delete(root: Node | None, key: int, rules: Rules) -> Operation:
    rec = Recorder()
    if root is None:
        rec.add(Step(tree=None, phase=Phase.NOT_FOUND, title="The tree is empty",
                     detail=f"There are no keys at all, so {key} cannot be deleted."))
        return Operation("delete", (key,), root, root, rec.freeze())

    found = descend(rec, root, key, "delete", equal_goes_right=True)
    if found.found_index is None:
        rec.add(Step(tree=root, phase=Phase.NOT_FOUND, focus=found.path,
                     title=f"{key} is not in the tree",
                     detail=f"Every key lives in a leaf, and this is the only leaf that "
                            f"could hold {key}. It is not here, so nothing is deleted."))
        return Operation("delete", (key,), root, root, rec.freeze())

    tree = _remove_from_leaf(rec, root, found.path, found.found_index, key)
    after = _fix_underflow(rec, tree, found.path, rules)   # None if the last key went
    after = _refresh_signpost(rec, after, key)
    return finish(rec, "delete", key, root, after, rules)


def _remove_from_leaf(rec: Recorder, root: Node, path: Path, index: int, key: int) -> Node:
    leaf = node_at(root, path)
    new_leaf = Node(leaf.keys[:index] + leaf.keys[index + 1:])
    tree = replace_at(root, path, new_leaf)
    rec.add(Step(
        tree=tree, phase=Phase.REMOVE, focus=path,
        title=f"Remove {key} from the leaf",
        detail=f"The leaf is now {new_leaf.label()}. A B-tree might find {key} in an "
               "internal node and need to swap in another key first. Here every real "
               "key is in a leaf, so the removal always happens right here.",
    ))
    return tree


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
            detail=f"Every node except the root needs at least "
                   f"{count_keys(rules.min_keys)}. This one has {len(node.keys)}, so we "
                   "must repair it. "
                   "First we look at its neighbours (siblings) for a spare key.",
        ))
        repaired = _try_borrow(rec, tree, path, rules)
        if repaired is not None:
            return repaired
        tree, path = _merge(rec, tree, path, rules)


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
        rec.add(Step(tree=None, phase=Phase.REMOVE, title="The tree is now empty",
                     detail="We removed the last key, so there are no nodes left."))
        return None
    new_root = tree.children[0]
    rec.add(Step(
        tree=new_root, phase=Phase.MERGE, focus=(),
        title="The root has no keys left, so its only child becomes the root",
        detail="A root with one child has nothing to separate. We drop it, and the "
               "tree becomes one level shorter.",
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
            group=(path, sib_path),
            title=f"Look at the {side} sibling {sibling.label()}",
            detail=(f"It has {len(sibling.keys)} keys, more than the minimum "
                    f"{rules.min_keys}, so it can lend one." if spare else
                    f"It has only {count_keys(len(sibling.keys))}, the minimum, so it "
                    "cannot lend one without breaking the rule itself."),
        ))
        if spare:
            if node_at(tree, path).is_leaf:
                return _borrow_leaf(rec, tree, path, side)
            return _borrow_internal(rec, tree, path, side)
    return None


def _borrow_leaf(rec: Recorder, tree: Node, path: Path, side: str) -> Node:
    parent_path, index = path[:-1], path[-1]
    parent = node_at(tree, parent_path)
    node = parent.children[index]
    if side == "left":
        sep_i, sib_i = index - 1, index - 1
        sibling = parent.children[sib_i]
        moved = sibling.keys[-1]
        new_node, new_sib = Node((moved,) + node.keys), Node(sibling.keys[:-1])
        marked_at, new_sign = 0, moved
    else:
        sep_i, sib_i = index, index + 1
        sibling = parent.children[sib_i]
        moved = sibling.keys[0]
        new_node, new_sib = Node(node.keys + (moved,)), Node(sibling.keys[1:])
        marked_at, new_sign = len(node.keys), new_sib.keys[0]
    sib_path = parent_path + (sib_i,)
    tree = replace_at(replace_at(tree, sib_path, new_sib), path, new_node)
    rec.add(Step(
        tree=tree, phase=Phase.BORROW, focus=path, group=(path, sib_path),
        warn=(parent_path,), marked=((path, marked_at),),
        title=f"Borrow {moved} straight across from the {side} leaf",
        detail=f"{moved} moves into the short leaf, which becomes {new_node.label()}. "
               f"In a B-tree a borrowed key has to go through the parent, because the "
               "parent's key is a real key. Leaves here hold every real key, so they "
               f"can pass one directly. The signpost {parent.keys[sep_i]} above is now "
               "out of date; the next step fixes it.",
    ))
    return _update_borrow_signpost(rec, tree, parent_path, sep_i, new_sign)


def _update_borrow_signpost(rec: Recorder, tree: Node, parent_path: Path, sep_i: int,
                            new_sign: int) -> Node:
    parent = node_at(tree, parent_path)
    old_sign = parent.keys[sep_i]
    new_parent = Node(parent.keys[:sep_i] + (new_sign,) + parent.keys[sep_i + 1:],
                      parent.children)
    tree = replace_at(tree, parent_path, new_parent)
    right = new_parent.children[sep_i + 1]
    rec.add(Step(
        tree=tree, phase=Phase.BORROW, focus=parent_path,
        group=(parent_path + (sep_i,), parent_path + (sep_i + 1,)),
        marked=((parent_path, sep_i),),
        title=f"Update the signpost: {old_sign} → {new_sign}",
        detail=f"The signpost between these two leaves must say where the right leaf "
               f"starts. The right leaf is now {right.label()}, so it starts at "
               f"{new_sign}. Only this copy changes; the leaves are already correct.",
    ))
    return tree


def _borrow_internal(rec: Recorder, tree: Node, path: Path, side: str) -> Node:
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
    sib_path = parent_path + (sib_i,)
    tree = replace_at(tree, parent_path, new_parent)
    tree = replace_at(replace_at(tree, sib_path, new_sib), path, new_node)
    rec.add(Step(
        tree=tree, phase=Phase.BORROW, focus=path,
        group=(path, sib_path, parent_path),
        marked=((path, marked_at), (parent_path, sep_i)),
        title=f"Borrow through the parent: {up} goes up, {down} comes down",
        detail=f"Internal nodes borrow like a B-tree, because the parent's signpost "
               f"{down} sits between these two siblings. {up} moves up and {down} moves "
               "down, and the sibling's nearest child moves across too, so every node "
               "keeps one more child than keys.",
    ))
    return tree


def _merge(rec: Recorder, tree: Node, path: Path, rules: Rules) -> tuple[Node, Path]:
    parent_path, index = path[:-1], path[-1]
    parent = node_at(tree, parent_path)
    left_i = index - 1 if index > 0 else index
    left, right = parent.children[left_i], parent.children[left_i + 1]
    left_path, right_path = parent_path + (left_i,), parent_path + (left_i + 1,)
    kind = "leaves" if left.is_leaf else "internal nodes"
    rec.add(Step(
        tree=tree, phase=Phase.MERGE, focus=path, warn=(path,),
        group=(left_path, right_path),
        title=f"No sibling can lend: merge the {kind} {left.label()} and {right.label()}",
        detail=f"Without a spare key to borrow, these two {kind} will join into one. "
               f"Together they fit within the {rules.max_keys}-key limit.",
    ))
    sep = parent.keys[left_i]
    keys = left.keys + right.keys if left.is_leaf else left.keys + (sep,) + right.keys
    merged = Node(keys, left.children + right.children)
    new_parent = Node(
        parent.keys[:left_i] + parent.keys[left_i + 1:],
        parent.children[:left_i] + (merged,) + parent.children[left_i + 2:],
    )
    tree = replace_at(tree, parent_path, new_parent)
    marked = () if left.is_leaf else ((left_path, len(left.keys)),)
    title, why = _merge_text(left, sep, merged)
    rec.add(Step(tree=tree, phase=Phase.MERGE, focus=left_path,
                 group=(left_path, parent_path), marked=marked, title=title,
                 detail=f"{why} The parent lost a key, so we check it next."))
    return tree, parent_path


def _merge_text(left: Node, sep: int, merged: Node) -> tuple[str, str]:
    if left.is_leaf:
        return (f"Merged into {merged.label()}: the signpost {sep} is removed",
                f"In a B-tree the parent's key {sep} would come down into the merged "
                f"node. Here the signpost {sep} is only a copy and every real key is "
                "already in a leaf, so it is simply removed.")
    return (f"Merged into {merged.label()}: the signpost {sep} comes down",
            f"Internal nodes merge like a B-tree: the parent's signpost {sep} comes down "
            "between them, so the merged node keeps one more child than keys. Only a "
            "leaf merge throws the signpost away.")


def _refresh_signpost(rec: Recorder, tree: Node | None, key: int) -> Node | None:
    """A signpost may outlive its key. Make it name the first key on its right."""
    hit = _find_signpost(tree, (), key)
    if tree is None or hit is None:
        return tree
    path, index = hit
    holder = node_at(tree, path)
    leaf_path = path + (index + 1,)
    while not node_at(tree, leaf_path).is_leaf:
        leaf_path += (0,)
    replacement = node_at(tree, leaf_path).keys[0]
    new_holder = Node(holder.keys[:index] + (replacement,) + holder.keys[index + 1:],
                      holder.children)
    tree = replace_at(tree, path, new_holder)
    rec.add(Step(
        tree=tree, phase=Phase.CHECK, focus=path, group=(path, leaf_path),
        marked=((path, index),),
        title=f"Update the old signpost: {key} → {replacement}",
        detail=f"{key} is gone from the leaves, but a copy of it was still a signpost. "
               "A B-tree never has this leftover, because its keys are not copied. "
               f"Searches would still work, but a signpost should name a real key: the "
               f"smallest key on its right, {replacement}.",
    ))
    return tree


def _find_signpost(node: Node | None, path: Path, key: int) -> tuple[Path, int] | None:
    if node is None or node.is_leaf:
        return None
    if key in node.keys:
        return path, node.keys.index(key)
    for i, child in enumerate(node.children):
        hit = _find_signpost(child, path + (i,), key)
        if hit is not None:
            return hit
    return None
