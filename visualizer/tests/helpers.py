from btree_stepper.core import Node, Rules, all_keys, insert


def build(keys, order=3):
    rules = Rules(order)
    tree = None
    for k in keys:
        tree = insert(tree, k, rules).after
    return tree


def assert_valid(tree: Node | None, rules: Rules) -> None:
    """Fail if the tree breaks any B-tree rule."""
    if tree is None:
        return
    keys = all_keys(tree)
    assert list(keys) == sorted(set(keys)), "keys must be sorted and unique"
    leaf_depths: set[int] = set()
    _check(tree, rules, 0, leaf_depths, is_root=True)
    assert len(leaf_depths) == 1, "all leaves must be on the same level"


def _check(node, rules, depth, leaf_depths, is_root):
    assert len(node.keys) <= rules.max_keys, f"{node.label()} has too many keys"
    if not is_root:
        assert len(node.keys) >= rules.min_keys, f"{node.label()} has too few keys"
    assert node.keys, "no empty nodes"
    if node.is_leaf:
        leaf_depths.add(depth)
        return
    assert len(node.children) == len(node.keys) + 1
    for child in node.children:
        _check(child, rules, depth + 1, leaf_depths, is_root=False)
