from btree_stepper.core import Node, Rules, TreeKind, algorithms_for


def build(keys, order=3, kind=TreeKind.BTREE):
    """Insert ``keys`` one by one into an empty tree of the given kind."""
    rules = Rules(order, kind)
    insert = algorithms_for(kind).insert
    tree = None
    for k in keys:
        tree = insert(tree, k, rules).after
    return tree


def assert_valid(tree: Node | None, rules: Rules) -> None:
    """Fail if the tree breaks any rule of its kind (B-tree, B+ tree, B* tree)."""
    algorithms_for(rules.kind).validate(tree, rules)
