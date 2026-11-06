"""What a B* tree does with a node that has too few keys, in the order it tries them.

1. Borrow one key from a neighbour with a spare, exactly as a B-tree does.
2. Merge 3→2: no neighbour can lend, so three neighbours become two nodes.
3. Merge 2→1: only when the parent has just two children (order 3, or right
   under the root), so a third node does not exist.
"""

from __future__ import annotations

from ..node import Node, Path, node_at
from ..steps import Phase, Recorder, Rules, Step
from .pool import Pool, deal, even_sizes, gather, keys_word, labels, paths, regroup


def try_borrow(rec: Recorder, tree: Node, path: Path, rules: Rules) -> Node | None:
    """Look left, then right, for a sibling above the minimum. None if neither is."""
    parent_path, index = path[:-1], path[-1]
    parent = node_at(tree, parent_path)
    for side, sib in (("left", index - 1), ("right", index + 1)):
        if not 0 <= sib < len(parent.children):
            continue
        sibling = parent.children[sib]
        spare = len(sibling.keys) > rules.min_keys
        rec.add(Step(
            tree=tree, phase=Phase.CHECK, focus=parent_path + (sib,), warn=(path,),
            group=tuple(sorted((path, parent_path + (sib,)))),
            title=f"Look at the {side} sibling {sibling.label()}",
            detail=(f"It has {keys_word(len(sibling.keys))}, more than the minimum "
                    f"{rules.min_keys}, so it can lend one." if spare else
                    f"It has only {keys_word(len(sibling.keys))}, the minimum, so it "
                    "cannot lend one without becoming too empty itself."),
        ))
        if spare:
            return _borrow(rec, tree, path, side)
    return None


def _borrow(rec: Recorder, tree: Node, path: Path, side: str) -> Node:
    parent_path, index = path[:-1], path[-1]
    parent = node_at(tree, parent_path)
    first = index - 1 if side == "left" else index
    old, old_sep = parent.children[first:first + 2], parent.keys[first]
    short, lender = parent.children[index], parent.children[2 * first + 1 - index]
    pool = gather(tree, parent_path, first, 2)
    sizes = ((len(lender.keys) - 1, len(short.keys) + 1) if side == "left" else
             (len(short.keys) + 1, len(lender.keys) - 1))
    nodes, seps = deal(pool, sizes)
    tree = regroup(tree, parent_path, first, 2, nodes, seps)
    moved = lender.keys[-1] if side == "left" else lender.keys[0]
    if pool.leaf:
        how = (f"{moved} moves across into the short leaf, and the parent signpost "
               f"{old_sep} becomes {seps[0]}, a copy of the first key of the right "
               "leaf.")
    else:
        how = (f"The keys rotate through the parent: {moved} goes up and the "
               f"separator {old_sep} comes down into the short node, bringing the "
               "nearest child pointer with it.")
    rec.add(Step(
        tree=tree, phase=Phase.BORROW, focus=path,
        group=paths(parent_path, first, 2), marked=((parent_path, first),),
        title=f"Borrow from the {side} sibling: {labels(old)} → {labels(nodes)}",
        detail=f"{how} This is the same move a B-tree or B+ tree makes: a spare "
               "key is always borrowed before anything is merged. No node is "
               "freed, so the parent is unchanged in size.",
    ))
    return tree


def merge(rec: Recorder, tree: Node, path: Path,
          rules: Rules) -> tuple[Node, Path | None]:
    """Merge the short node with its neighbours. Returns the next node to check."""
    parent_path, index = path[:-1], path[-1]
    count = len(node_at(tree, parent_path).children)
    if count == 2:
        return _merge_2_to_1(rec, tree, path, rules), parent_path
    first = index - 1 if 0 < index < count - 1 else (0 if index == 0 else count - 3)
    pool = gather(tree, parent_path, first, 3)
    if pool.room(2) > 2 * rules.max_keys:
        return _spread_three(rec, tree, path, first, pool, rules), None
    return _merge_3_to_2(rec, tree, path, first, pool, rules), parent_path


def _merge_3_to_2(rec: Recorder, tree: Node, path: Path, first: int, pool: Pool,
                  rules: Rules) -> Node:
    parent_path = path[:-1]
    parent = node_at(tree, parent_path)
    old, old_seps = parent.children[first:first + 3], parent.keys[first:first + 2]
    extra = "" if pool.leaf else f", plus the separators {old_seps[0]} and {old_seps[1]}"
    rec.add(Step(
        tree=tree, phase=Phase.MERGE_3_TO_2, focus=path, warn=(path,),
        group=paths(parent_path, first, 3),
        title=f"No sibling can lend: merge 3→2 — {labels(old)}",
        detail="A B-tree would now merge the short node with one sibling, 2→1. "
               f"{_why_not_two(old, path[-1] - first, pool.leaf, rules)} "
               f"Instead we pool three neighbours{extra} and deal them into TWO "
               "nodes.",
    ))
    sizes = even_sizes(pool.room(2), 2)
    nodes, seps = deal(pool, sizes)
    tree = regroup(tree, parent_path, first, 3, nodes, seps)
    signs = (f"The two signposts become one, {seps[0]}, a copy of the first key of "
             "the right leaf." if pool.leaf else
             f"One separator, {seps[0]}, goes back up; the other stays below.")
    rec.add(Step(
        tree=tree, phase=Phase.MERGE_3_TO_2, focus=parent_path + (first,),
        group=paths(parent_path, first, 2), marked=((parent_path, first),),
        title=f"Merge 3→2 result: {labels(nodes)}",
        detail=f"The {pool.room(2)} keys are dealt out "
               f"{' + '.join(map(str, sizes))}, so both nodes have at least "
               f"{keys_word(rules.min_keys)} and stay about two-thirds full. "
               f"{signs} One node was freed and the parent lost a child, so we "
               "check the parent next.",
    ))
    return tree


def _why_not_two(old: tuple[Node, ...], at: int, leaf: bool, rules: Rules) -> str:
    """Say, with this tree's numbers, why a B* tree does not merge 2→1."""
    short, near = old[at], old[at - 1 if at > 0 else 1]
    together = len(short.keys) + len(near.keys) + (0 if leaf else 1)
    general = ("Two nodes that are each about two-thirds full hold about 4/3 of a "
               "node, so in general they do not fit in one.")
    if together > rules.max_keys:
        case = (f"Here {short.label()} and {near.label()} would make {together} "
                f"keys, more than the {rules.max_keys} one node can hold.")
    elif together == rules.max_keys:
        case = (f"Here {short.label()} and {near.label()} would only just fit: "
                f"{together} keys make a completely full node, which the next "
                "insert would have to split again.")
    else:
        case = (f"Here {short.label()} and {near.label()} would fit ({together} of "
                f"{rules.max_keys} keys) only because order {rules.order} rounds "
                "in their favour.")
    return f"{general} {case} So a B* tree always merges 3→2."


def _merge_2_to_1(rec: Recorder, tree: Node, path: Path, rules: Rules) -> Node:
    parent_path = path[:-1]
    parent = node_at(tree, parent_path)
    pool = gather(tree, parent_path, 0, 2)
    nodes, _ = deal(pool, (pool.room(1),))
    tree = regroup(tree, parent_path, 0, 2, nodes, ())
    sep = parent.keys[0]
    how = (f"The signpost {sep} was only a copy, so it is simply dropped." if pool.leaf
           else f"The separator {sep} comes down between the two halves.")
    after = (f"The parent is the root and now has no keys left. The merged node "
             f"fits because it is about to become the root, which may hold up to "
             f"{rules.root_max_keys} keys." if not parent_path else
             "The parent lost its only key, so we check it next.")
    rec.add(Step(
        tree=tree, phase=Phase.MERGE, focus=parent_path + (0,),
        group=(parent_path + (0,),), marked=(),
        title=f"Merge 2→1: {labels(parent.children)} → {nodes[0].label()}",
        detail=f"The parent {parent.label()} has only these two children, so there "
               "is no third node for a B* 3→2 merge. We fall back to the B-tree's "
               f"2→1 merge. {how} {after}",
    ))
    return tree


def _spread_three(rec: Recorder, tree: Node, path: Path, first: int, pool: Pool,
                  rules: Rules) -> Node:
    parent_path = path[:-1]
    old = node_at(tree, parent_path).children[first:first + 3]
    nodes, seps = deal(pool, even_sizes(pool.room(3), 3))
    tree = regroup(tree, parent_path, first, 3, nodes, seps)
    rec.add(Step(
        tree=tree, phase=Phase.REDISTRIBUTE, focus=path,
        group=paths(parent_path, first, 3),
        title=f"Share keys across three: {labels(old)} → {labels(nodes)}",
        detail="The short node sits at the end of its parent, and the sibling two "
               "places away has spare keys. Together the three hold more than two "
               f"nodes of {rules.max_keys} keys can, so a 3→2 merge would overflow. "
               "Instead the keys are shared out evenly across the same three nodes. "
               "No node is freed, and a B-tree would have borrowed from a direct "
               "neighbour instead.",
    ))
    return tree
