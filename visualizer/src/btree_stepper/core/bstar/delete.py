"""Step-by-step deletion from a B* tree of order m.

1. Walk to the leaf (every key lives in a leaf) and remove the key.
2. Replace any signpost that was a copy of the removed key.
3. Repair a short node: borrow, else merge 3→2, else 2→1 (see ``shrink.py``).
4. If the root is left with one child, that child becomes the root.
"""

from __future__ import annotations

from ..descend import descend
from ..node import Node, Path, leaf_keys, node_at, replace_at
from ..steps import Operation, Phase, Recorder, Rules, Step, TreeKind, finish
from .pool import keys_word
from .shrink import merge, try_borrow


def delete(root: Node | None, key: int, rules: Rules) -> Operation:
    rec = Recorder()
    if root is None:
        rec.add(Step(tree=None, phase=Phase.NOT_FOUND,
                     title="The tree is empty",
                     detail=f"There are no keys at all, so {key} cannot be deleted."))
        return Operation("delete", (key,), root, root, rec.freeze())

    found = descend(rec, root, key, "delete", equal_goes_right=True)
    if found.found_index is None:
        rec.add(Step(tree=root, phase=Phase.NOT_FOUND, focus=found.path,
                     title=f"{key} is not in the tree",
                     detail="We reached the only leaf where it could be without "
                            "finding it, so nothing is deleted."))
        return Operation("delete", (key,), root, root, rec.freeze())

    tree = _remove_from_leaf(rec, root, found.path, found.found_index, key)
    tree = _refresh_signposts(rec, tree, key)
    after = _fix_underflow(rec, tree, found.path, rules)   # None if the last key went
    if after is not None:
        after = _refresh_signposts(rec, after, key)
    return finish(rec, "delete", key, root, after, rules)


def _remove_from_leaf(rec: Recorder, root: Node, path: Path, index: int,
                      key: int) -> Node:
    leaf = node_at(root, path)
    new_leaf = Node(leaf.keys[:index] + leaf.keys[index + 1:])
    tree = replace_at(root, path, new_leaf)
    rec.add(Step(
        tree=tree, phase=Phase.REMOVE, focus=path,
        title=f"Remove {key} from the leaf",
        detail=f"Every key of a B* tree lives in a leaf, so this is where {key} is "
               f"really stored. The leaf is now {new_leaf.label()}.",
    ))
    return tree


def _signpost_cells(node: Node, path: Path, key: int) -> tuple[tuple[Path, int], ...]:
    if node.is_leaf:
        return ()
    own = tuple((path, i) for i, k in enumerate(node.keys) if k == key)
    return own + tuple(cell for i, child in enumerate(node.children)
                       for cell in _signpost_cells(child, path + (i,), key))


def _refresh_signposts(rec: Recorder, tree: Node, key: int) -> Node:
    """Replace each signpost still equal to the deleted key with a real key."""
    for path, i in _signpost_cells(tree, (), key):
        holder = node_at(tree, path)
        right = leaf_keys(holder.children[i + 1])
        if not right:
            continue                     # its leaf is empty; fixed after the repair
        new = right[0]
        tree = replace_at(tree, path, Node(
            holder.keys[:i] + (new,) + holder.keys[i + 1:], holder.children))
        rec.add(Step(
            tree=tree, phase=Phase.COPY_UP, focus=path, marked=((path, i),),
            title=f"Replace the old signpost {key} with {new}",
            detail=f"{key} is gone from the leaves, but a copy of it was still a "
                   f"signpost here. Signposts should be copies of real keys, so the "
                   f"smallest key on its right, {new}, takes its place. A B-tree has "
                   "no copies, so it never needs this step.",
        ))
    return tree


def _fix_underflow(rec: Recorder, tree: Node, path: Path, rules: Rules) -> Node | None:
    while True:
        node = node_at(tree, path)
        if not path:
            return _fix_root(rec, tree, rules)
        if len(node.keys) >= rules.min_keys:
            rec.add(Step(
                tree=tree, phase=Phase.CHECK, focus=path,
                title=f"{node.label()} has enough keys",
                detail=f"It has {keys_word(len(node.keys))}; the B* minimum is "
                       f"{rules.min_keys}. No repair is needed.",
            ))
            return tree
        rec.add(Step(
            tree=tree, phase=Phase.CHECK, focus=path, warn=(path,),
            title=f"Too few keys: {node.label()}",
            detail=_too_few_why(rules, len(node.keys)),
        ))
        repaired = try_borrow(rec, tree, path, rules)
        if repaired is not None:
            return repaired
        tree, parent = merge(rec, tree, path, rules)
        if parent is None:
            return tree
        path = parent


def _too_few_why(rules: Rules, has: int) -> str:
    btree_min = Rules(rules.order, TreeKind.BTREE).min_keys
    if btree_min == rules.min_keys:
        contrast = (f"At order {rules.order} this is the same minimum as a B-tree; "
                    "the B* tree stays fuller because it shares keys before it "
                    "splits.")
    else:
        contrast = (f"That keeps it about two-thirds full (a B-tree of order "
                    f"{rules.order} needs only {btree_min}).")
    return (f"Every node except the root needs at least {keys_word(rules.min_keys)} "
            f"in a B* tree. {contrast} This one has {has}. First we look for a "
            "neighbour with a spare key.")


def _fix_root(rec: Recorder, tree: Node, rules: Rules) -> Node | None:
    if tree.keys:
        rec.add(Step(
            tree=tree, phase=Phase.CHECK, focus=(),
            title=f"The root {tree.label()} is fine",
            detail="The root is the one node allowed to have fewer keys than the "
                   f"minimum: anything from 1 to {rules.root_max_keys} is fine.",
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
        title=f"The root is empty, so {new_root.label()} becomes the root",
        detail="The old root has no keys and a single child. We drop it, and the "
               "tree becomes one level shorter; this is the only way a B* tree "
               f"shrinks. The new root may hold up to {rules.root_max_keys} keys, "
               "which is why the merged node fits.",
    ))
    return new_root
