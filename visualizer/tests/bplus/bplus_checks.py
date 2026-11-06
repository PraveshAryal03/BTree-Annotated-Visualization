"""Shared assertions for the B+ tree tests."""

from btree_stepper.core import Node, Operation, Step, node_at
from btree_stepper.core.node import Path


def path_exists(tree: Node | None, path: Path) -> bool:
    if tree is None:
        return False
    try:
        node_at(tree, path)
    except IndexError:
        return False
    return True


def assert_step_paths_exist(step: Step) -> None:
    paths = list(step.group) + list(step.warn) + list(step.link or ())
    paths += [p for p in (step.focus, step.edge_to) if p is not None]
    paths += [cell[0] for cell in step.marked]
    for path in paths:
        assert path_exists(step.tree, path), f"{step.title!r}: no node at {path}"
    for path, index in step.marked:
        assert index < len(node_at(step.tree, path).keys), f"{step.title!r}: bad cell"
    if step.compare_index is not None:
        assert step.compare_index < len(node_at(step.tree, step.focus).keys), step.title


def assert_operation_contract(op: Operation) -> None:
    """Every operation: last snapshot == after, text everywhere, all paths real."""
    assert op.steps, "an operation needs at least one step"
    assert op.steps[-1].tree == op.after
    for step in op.steps:
        assert step.title.strip(), "every step needs a title"
        assert step.detail.strip(), f"{step.title!r} needs a detail"
        assert_step_paths_exist(step)


def phases(op: Operation) -> list:
    return [step.phase for step in op.steps]


def steps_in(op: Operation, phase) -> list[Step]:
    return [step for step in op.steps if step.phase is phase]


def internal_keys(node: Node | None) -> tuple[int, ...]:
    if node is None or node.is_leaf:
        return ()
    below = tuple(k for child in node.children for k in internal_keys(child))
    return node.keys + below
