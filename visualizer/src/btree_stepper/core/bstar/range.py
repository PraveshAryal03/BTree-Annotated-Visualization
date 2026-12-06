"""B* range search.

A B* tree has the same layout as a B+ tree: every key is in a leaf and the
leaves are linked. So the range walk is the same one: walk down once, then
slide along the leaf links.
"""

from ..bplus.range import range_search

__all__ = ["range_search"]
