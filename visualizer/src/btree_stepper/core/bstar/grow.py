"""What a B* tree does with an overfull node, in the order it tries them.

1. Redistribute: share keys with a neighbour that has room. No new node.
2. Split 2→3: the neighbour is full too, so two full nodes become three.
3. Root split 1→2: the root has no neighbours. The only way the tree grows.
"""

from __future__ import annotations

from ..node import Node, Path, node_at
from ..steps import Phase, Recorder, Rules, Step
from .pool import (deal, even_sizes, gather, gather_one, keys_word, labels,
                   paths, regroup)


def try_redistribute(rec: Recorder, tree: Node, path: Path,
                     rules: Rules) -> Node | None:
    """Look left, then right, for a sibling with room. None if both are full."""
    parent_path, index = path[:-1], path[-1]
    parent = node_at(tree, parent_path)
    for side, sib in (("left", index - 1), ("right", index + 1)):
        if not 0 <= sib < len(parent.children):
            continue
        sibling = parent.children[sib]
        room = len(sibling.keys) < rules.max_keys
        held = f"It holds {len(sibling.keys)} of {rules.max_keys} keys"
        rec.add(Step(
            tree=tree, phase=Phase.CHECK, focus=parent_path + (sib,),
            warn=(path,), group=tuple(sorted((path, parent_path + (sib,)))),
            title=f"Look at the {side} sibling {sibling.label()}",
            detail=(f"{held}, so it has room. Instead of splitting, we can slide "
                    "keys over to it." if room else
                    f"{held}: it is full, so it cannot take any more keys."),
        ))
        if room:
            return _redistribute(rec, tree, path, index - 1 if side == "left" else index)
    return None


def _redistribute(rec: Recorder, tree: Node, path: Path, first: int) -> Node:
    parent_path = path[:-1]
    parent = node_at(tree, parent_path)
    old, old_sep = parent.children[first:first + 2], parent.keys[first]
    pool = gather(tree, parent_path, first, 2)
    nodes, seps = deal(pool, even_sizes(pool.room(2), 2))
    tree = regroup(tree, parent_path, first, 2, nodes, seps)
    if pool.leaf:
        how = (f"The {len(pool.keys)} keys of the two leaves are shared out "
               f"{len(nodes[0].keys)} + {len(nodes[1].keys)}. The parent signpost "
               f"{old_sep} becomes {seps[0]}, a copy of the first key of the right "
               "leaf.")
    else:
        how = (f"The keys rotate through the parent: the separator {old_sep} comes "
               f"down into the pool and {seps[0]} goes up in its place. Child "
               "pointers travel with their keys.")
    rec.add(Step(
        tree=tree, phase=Phase.REDISTRIBUTE, focus=path,
        group=paths(parent_path, first, 2), marked=((parent_path, first),),
        title=f"Redistribute: {labels(old)} → {labels(nodes)}",
        detail=f"{how} No node was created and the tree did not grow: this is "
               "the B* tree's defining move. A B-tree or B+ tree would have split "
               "the overfull node 1→2 here, making a new half-full node.",
    ))
    return tree


def split_2_to_3(rec: Recorder, tree: Node, path: Path,
                 rules: Rules) -> tuple[Node, Path]:
    """Pool the overfull node with a full sibling and deal into three nodes."""
    parent_path, index = path[:-1], path[-1]
    first = index - 1 if index > 0 else index
    old = node_at(tree, parent_path).children[first:first + 2]
    old_sep = node_at(tree, parent_path).keys[first]
    pool = gather(tree, parent_path, first, 2)
    sizes = even_sizes(pool.room(3), 3)
    rec.add(Step(
        tree=tree, phase=Phase.SPLIT_2_TO_3, focus=path, warn=(path,),
        group=paths(parent_path, first, 2),
        title=f"Both full: split 2→3 — {labels(old)}",
        detail=_two_to_three_why(old, old_sep, pool.leaf, rules, len(pool.keys)),
    ))
    nodes, seps = deal(pool, sizes)
    tree = regroup(tree, parent_path, first, 2, nodes, seps)
    rec.add(Step(
        tree=tree, phase=Phase.SPLIT_2_TO_3, focus=parent_path + (first + 1,),
        group=paths(parent_path, first, 3),
        title=f"Split 2→3 result: {labels(nodes)}",
        detail=f"The {pool.room(3)} keys are dealt out "
               f"{' + '.join(map(str, sizes))}, extra keys to the left. Every node "
               f"has at least the B* minimum of {keys_word(rules.min_keys)}, so all "
               "three stay about two-thirds full. One new node was made, as in a "
               "B-tree split, but a B-tree would leave two nodes only half full.",
    ))
    rec.add(_separators_step(tree, parent_path, first, seps, old_sep, pool.leaf))
    return tree, parent_path


def _two_to_three_why(old: tuple[Node, ...], sep: int, leaf: bool, rules: Rules,
                      total: int) -> str:
    start = ("No neighbour has room, so redistribution is impossible. A B-tree "
             "would now split the overfull node 1→2 into two half-full nodes. A B* "
             f"tree instead takes the overfull node and its full sibling, {labels(old)}")
    m = rules.order
    if leaf:
        return (f"{start}: {total} keys (2m − 1 = {2 * m - 1} for order {m}). It "
                "spreads them over THREE leaves, so each stays about two-thirds full.")
    return (f"{start}, plus the separator {sep} between them: {total} keys "
            f"(2m = {2 * m} for order {m}). Two of them will move up as separators "
            f"and the other {total - 2} are dealt into THREE nodes.")


def _separators_step(tree: Node, parent_path: Path, first: int,
                     seps: tuple[int, ...], old_sep: int, leaf: bool) -> Step:
    marked = ((parent_path, first), (parent_path, first + 1))
    if leaf:
        return Step(
            tree=tree, phase=Phase.COPY_UP, focus=parent_path, marked=marked,
            title=f"Copy {seps[0]} and {seps[1]} up as signposts",
            detail=f"The one signpost {old_sep} between the two old leaves becomes "
                   f"two: copies of the first keys of the second and third leaves. "
                   f"{seps[0]} and {seps[1]} also stay in their leaves, because a B* "
                   "tree, like a B+ tree, keeps every key in a leaf. The parent "
                   "gained a child, so we check it next.",
        )
    return Step(
        tree=tree, phase=Phase.SPLIT_2_TO_3, focus=parent_path, marked=marked,
        title=f"{seps[0]} and {seps[1]} move up into the parent",
        detail="Above the leaves the separators are real routing keys, so they "
               "move up instead of being copied: one between each pair of the three "
               f"nodes. They replace the single separator {old_sep}. The parent "
               "gained a child, so we check it next.",
    )


def split_root(rec: Recorder, tree: Node, rules: Rules) -> Node:
    """Split the overfull root 1→2 under a new root."""
    pool = gather_one(tree)
    total = pool.room(2)
    nodes, seps = deal(pool, (total // 2, total - total // 2))
    new_root = Node(seps, nodes)
    moved = (f"{seps[0]}, the first key of the right half, is copied up; it also "
             "stays in its leaf." if pool.leaf else
             f"The middle key {seps[0]} moves up into the new root.")
    rec.add(Step(
        tree=new_root, phase=Phase.SPLIT, focus=(), group=((0,), (1,)),
        marked=(((), 0),),
        title=f"Root splits 1→2: {labels(nodes)} under a new root [{seps[0]}]",
        detail=f"The root has {len(tree.keys)} keys, more than the "
               f"{rules.root_max_keys} a B* root may hold. It has no siblings to "
               "share with, so, just like a B-tree, it splits 1→2 and a new root "
               f"is made above it. {moved} This is the only way a B* tree grows "
               f"taller.{_root_allowance(rules)}",
    ))
    return new_root


def _root_allowance(rules: Rules) -> str:
    """Explain the bigger root only at the orders where it is actually bigger."""
    if rules.root_max_keys == rules.max_keys:
        return ""
    return (f" The root was allowed {rules.root_max_keys} keys instead of "
            f"{rules.max_keys} so that both halves now have at least "
            f"{keys_word(rules.min_keys)} and meet the two-thirds rule.")
