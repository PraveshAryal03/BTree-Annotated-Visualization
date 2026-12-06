"""Which algorithms run for each tree kind.

The UI and the tests look algorithms up here instead of importing a tree
module directly, so a new tree kind only needs one entry below.

Each tree kind's algorithms live in its own package: ``btree/``, ``bplus/``
and ``bstar/``. ``range_search`` may be None for a new kind without one, which
tells the UI to disable "Search range".
"""

from __future__ import annotations

from collections.abc import Callable
from dataclasses import dataclass

from . import bplus, bstar, btree
from .node import Node, all_keys, leaf_keys
from .steps import Operation, Rules, TreeKind

KeyOperation = Callable[[Node | None, int, Rules], Operation]
RangeOperation = Callable[[Node | None, int, int, Rules], Operation]


@dataclass(frozen=True)
class TreeAlgorithms:
    insert: KeyOperation
    delete: KeyOperation
    search: KeyOperation
    range_search: RangeOperation | None   # None: the UI disables "Search range"
    validate: Callable[[Node | None, Rules], None]  # raises AssertionError
    stored_keys: Callable[[Node | None], tuple[int, ...]]


ALGORITHMS: dict[TreeKind, TreeAlgorithms] = {
    TreeKind.BTREE: TreeAlgorithms(
        insert=btree.insert, delete=btree.delete, search=btree.search,
        range_search=btree.range_search, validate=btree.validate, stored_keys=all_keys,
    ),
    TreeKind.BPLUS: TreeAlgorithms(
        insert=bplus.insert, delete=bplus.delete, search=bplus.search,
        range_search=bplus.range_search, validate=bplus.validate, stored_keys=leaf_keys,
    ),
    TreeKind.BSTAR: TreeAlgorithms(
        insert=bstar.insert, delete=bstar.delete, search=bstar.search,
        range_search=bstar.range_search, validate=bstar.validate, stored_keys=leaf_keys,
    ),
}


def algorithms_for(kind: TreeKind) -> TreeAlgorithms:
    return ALGORITHMS[kind]
