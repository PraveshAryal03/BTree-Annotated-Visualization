"""Pool neighbouring nodes and deal their keys back out: the B* tree's one move.

Redistribution, the 2→3 split, the 3→2 merge, the 2→1 merge, borrowing and
the root split are all the same idea: line the keys of some neighbouring
nodes up in order, then cut that line into a chosen number of nodes. Only the
node sizes differ, so they all share these helpers.

Leaf level (B+ layout): the parent signposts are only copies, so the pool is
just the leaf keys. Each new signpost is a copy of the first key of the leaf
on its right.

Internal level: the separators between the nodes are real routing keys, so
they join the pool. Between two new nodes one pooled key moves up.
"""

from __future__ import annotations

from dataclasses import dataclass

from ..node import Node, Path, node_at, replace_at


@dataclass(frozen=True)
class Pool:
    keys: tuple[int, ...]
    children: tuple[Node, ...]
    leaf: bool

    def room(self, parts: int) -> int:
        """Keys that land inside nodes when the pool is dealt into ``parts``."""
        return len(self.keys) if self.leaf else len(self.keys) - (parts - 1)


def gather(tree: Node, parent_path: Path, first: int, count: int) -> Pool:
    """Pool ``count`` adjacent children of the parent, starting at ``first``."""
    parent = node_at(tree, parent_path)
    nodes = parent.children[first:first + count]
    if nodes[0].is_leaf:
        return Pool(tuple(k for n in nodes for k in n.keys), (), True)
    seps = parent.keys[first:first + count - 1]
    keys: tuple[int, ...] = nodes[0].keys
    for sep, node in zip(seps, nodes[1:], strict=True):
        keys += (sep,) + node.keys
    return Pool(keys, tuple(c for n in nodes for c in n.children), False)


def gather_one(node: Node) -> Pool:
    """Pool a single node (used when the root splits)."""
    return Pool(node.keys, node.children, node.is_leaf)


def even_sizes(total: int, parts: int) -> tuple[int, ...]:
    """Share ``total`` keys over ``parts`` nodes; extra keys go to the left."""
    base, extra = divmod(total, parts)
    return tuple(base + (1 if i < extra else 0) for i in range(parts))


def deal(pool: Pool, sizes: tuple[int, ...]) -> tuple[tuple[Node, ...], tuple[int, ...]]:
    """Cut the pool into nodes of the given sizes; return (nodes, separators)."""
    assert sum(sizes) == pool.room(len(sizes)), "sizes must use every pooled key"
    nodes: list[Node] = []
    seps: list[int] = []
    k = c = 0
    for i, size in enumerate(sizes):
        if pool.leaf:
            nodes.append(Node(pool.keys[k:k + size]))
            k += size
            if i:
                seps.append(nodes[-1].keys[0])
            continue
        nodes.append(Node(pool.keys[k:k + size], pool.children[c:c + size + 1]))
        k, c = k + size, c + size + 1
        if i < len(sizes) - 1:
            seps.append(pool.keys[k])
            k += 1
    return tuple(nodes), tuple(seps)


def regroup(tree: Node, parent_path: Path, first: int, count: int,
            nodes: tuple[Node, ...], seps: tuple[int, ...]) -> Node:
    """Swap ``count`` children (and their separators) for the dealt nodes."""
    parent = node_at(tree, parent_path)
    keys = parent.keys[:first] + seps + parent.keys[first + count - 1:]
    children = parent.children[:first] + nodes + parent.children[first + count:]
    return replace_at(tree, parent_path, Node(keys, children))


def labels(nodes: tuple[Node, ...]) -> str:
    """``[10 | 20] [30 | 40]`` style name for a run of nodes."""
    return " ".join(n.label() for n in nodes)


def paths(parent_path: Path, first: int, count: int) -> tuple[Path, ...]:
    return tuple(parent_path + (first + i,) for i in range(count))


def keys_word(n: int) -> str:
    return f"{n} key" if n == 1 else f"{n} keys"
