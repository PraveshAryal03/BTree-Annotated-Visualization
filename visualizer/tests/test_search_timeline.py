import pytest

from btree_stepper.core import Phase, Rules, Timeline, insert, search
from helpers import build


def test_search_found_and_not_found():
    tree = build([10, 20, 30, 40, 50])
    assert search(tree, 30, Rules(3)).steps[-1].phase is Phase.FOUND
    assert search(tree, 35, Rules(3)).steps[-1].phase is Phase.NOT_FOUND
    assert search(None, 1, Rules(3)).steps[-1].phase is Phase.NOT_FOUND


def make_timeline(keys):
    rules = Rules(3)
    t = Timeline(rules)
    for k in keys:
        t = t.add(insert(t.latest_tree, k, rules))
    return t


def test_empty_timeline():
    t = Timeline(Rules(3))
    assert t.current_step is None
    assert not t.can_go_back and not t.can_go_forward
    assert t.forward() == t and t.back() == t


def test_forward_and_back_cross_operations():
    t = make_timeline([10, 20]).goto(0, 0)
    total = sum(len(op.steps) for op in t.operations)
    seen = 1
    while t.can_go_forward:
        t = t.forward()
        seen += 1
    assert seen == total
    while t.can_go_back:
        t = t.back()
        seen -= 1
    assert seen == 1 and (t.op_index, t.step_index) == (0, 0)


def test_new_operation_after_going_back_uses_latest_tree():
    """Regression: in the old GUI, inserting after stepping back did nothing."""
    t = make_timeline([10, 20, 30]).goto(0, 0)
    rules = t.rules
    t = t.add(insert(t.latest_tree, 40, rules))
    assert t.op_index == 3 and t.step_index == 0
    assert t.current_operation.before == t.operations[2].after
    assert len(t.operations) == 4  # nothing discarded


def test_goto_validates():
    t = make_timeline([1])
    with pytest.raises(IndexError):
        t.goto(5, 0)
    with pytest.raises(IndexError):
        t.goto(0, 99)


def test_jump_to_start_and_end():
    t = make_timeline([10, 20, 30])
    end = t.to_end()
    assert end.op_index == 2
    assert end.step_index == len(end.current_operation.steps) - 1
    assert not end.can_go_forward
    start = end.to_start()
    assert (start.op_index, start.step_index) == (0, 0)
    assert not start.can_go_back
    assert start.operations == t.operations


def test_jumps_on_an_empty_timeline_stay_put():
    empty = Timeline(Rules(3))
    assert empty.to_end() is empty
    assert empty.to_start() is empty
