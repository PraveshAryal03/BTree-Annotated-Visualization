"""Which algorithms run for each tree kind.

The UI and the tests look algorithms up here instead of importing a tree
module directly, so a new tree kind only needs one entry below.

B+ tree owner: replace the BPLUS entry with your functions from ``bplus/``.
B* tree owner: replace the BSTAR entry with your functions from ``bstar/``.
"""

from __future__ import annotations

from collections.abc import Callable
from dataclasses import dataclass

from . import btree
from .node import Node, all_keys, leaf_keys
from .steps import Operation, Rules, TreeKind
from .stubs import accept_any, not_ready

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
        range_search=None, validate=btree.validate, stored_keys=all_keys,
    ),
    TreeKind.BPLUS: TreeAlgorithms(
        insert=not_ready("insert"), delete=not_ready("delete"),
        search=not_ready("search"), range_search=None,
        validate=accept_any, stored_keys=leaf_keys,
    ),
    TreeKind.BSTAR: TreeAlgorithms(
        insert=not_ready("insert"), delete=not_ready("delete"),
        search=not_ready("search"), range_search=None,
        validate=accept_any, stored_keys=leaf_keys,
    ),
}


def algorithms_for(kind: TreeKind) -> TreeAlgorithms:
    return ALGORITHMS[kind]
