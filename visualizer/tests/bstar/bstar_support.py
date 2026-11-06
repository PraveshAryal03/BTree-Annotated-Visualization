"""Shared checks for the B* tree tests (the module name is unique on purpose)."""

from btree_stepper.core import Node, Operation, Phase, Rules, TreeKind, node_at
from btree_stepper.core.node import leaf_keys


def rules(order: int) -> Rules:
    return Rules(order, TreeKind.BSTAR)


def count_nodes(tree: Node | None) -> int:
    if tree is None:
        return 0
    return 1 + sum(count_nodes(child) for child in tree.children)


def internal_keys(tree: Node | None) -> tuple[int, ...]:
    if tree is None or tree.is_leaf:
        return ()
    own = tree.keys
    return own + tuple(k for child in tree.children for k in internal_keys(child))


def leaves(tree: Node) -> tuple[tuple[int, ...], ...]:
    """Keys of every leaf, left to right."""
    if tree.is_leaf:
        return (tree.keys,)
    return tuple(leaf for child in tree.children for leaf in leaves(child))


def phases(op: Operation) -> list[Phase]:
    return [step.phase for step in op.steps]


def _paths(step) -> list:
    found = list(step.group) + list(step.warn) + [cell[0] for cell in step.marked]
    found += [p for p in (step.focus, step.edge_to) if p is not None]
    if step.link:
        found += list(step.link)
    return found


def assert_steps_sound(op: Operation) -> None:
    """Every step is narrated and points only at nodes that exist in its tree."""
    assert op.steps, "an operation needs at least one step"
    assert op.steps[-1].tree == op.after, "the last step must show the result"
    for step in op.steps:
        assert step.title.strip() and step.detail.strip(), step
        paths = _paths(step)
        if step.tree is None:
            assert not paths, f"{step.title}: paths on an empty tree"
            continue
        for path in paths:
            node_at(step.tree, path)          # raises IndexError if missing
        for path, index in step.marked:
            assert 0 <= index < len(node_at(step.tree, path).keys), step.title


def assert_signposts_are_real(tree: Node | None) -> None:
    """After any finished operation, every signpost is a copy of a stored key."""
    stored = set(leaf_keys(tree))
    stale = [k for k in internal_keys(tree) if k not in stored]
    assert not stale, f"signposts {stale} are not keys in any leaf"
