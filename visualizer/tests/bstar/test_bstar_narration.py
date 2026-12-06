"""Narration checks for the B* tree at every order (mirrors the B-tree ones)."""

import random
import re

import pytest
from bstar_support import rules
from helpers import build

from btree_stepper.core import Phase, TreeKind, algorithms_for

BSTAR = algorithms_for(TreeKind.BSTAR)
ORDERS = [3, 4, 5, 6, 7]


def _all_steps(order):
    """Every step of 80 inserts and then 80 deletes, in random order."""
    rng = random.Random(order)
    keys = rng.sample(range(1, 400), 80)
    r, tree = rules(order), None
    for key in keys:
        op = BSTAR.insert(tree, key, r)
        yield from op.steps
        tree = op.after
    for key in rng.sample(keys, len(keys)):
        op = BSTAR.delete(tree, key, r)
        yield from op.steps
        tree = op.after


@pytest.mark.parametrize("order", ORDERS)
def test_narration_has_no_lazy_plurals(order):
    for step in _all_steps(order):
        assert "(s)" not in step.title + step.detail, step.detail


@pytest.mark.parametrize("order", ORDERS)
def test_narration_never_repeats_a_step_word_for_word(order):
    previous = None
    for step in _all_steps(order):
        text = (step.title, step.detail)
        assert text != previous, f"repeated step: {step.title}"
        previous = text


@pytest.mark.parametrize("order", ORDERS)
def test_narration_never_says_instead_of_the_same_number(order):
    for step in _all_steps(order):
        for got, other in re.findall(r"(\d+) keys instead of (\d+)", step.detail):
            assert got != other, step.detail


@pytest.mark.parametrize("order", ORDERS)
def test_redistribute_text_stays_short(order):
    shared = [s for s in _all_steps(order) if s.phase is Phase.REDISTRIBUTE]
    assert shared
    assert max(len(s.detail) for s in shared) <= 360


def _too_few_texts(order):
    texts = [s.detail for s in _all_steps(order) if s.title.startswith("Too few keys")]
    assert texts
    return texts


@pytest.mark.parametrize("order", [3, 5])
def test_equal_minimum_is_not_contrasted_with_itself(order):
    """At orders 3 and 5 the B* and B-tree minimums are the same number."""
    for text in _too_few_texts(order):
        assert "same minimum as a B-tree" in text
        assert "needs only" not in text


@pytest.mark.parametrize("order, btree_min", [(4, 1), (6, 2), (7, 3)])
def test_higher_orders_contrast_the_minimum_with_the_btree(order, btree_min):
    for text in _too_few_texts(order):
        assert f"B-tree of order {order} needs only {btree_min})" in text


@pytest.mark.parametrize("order, mentioned", [(3, False), (4, True), (5, False)])
def test_root_allowance_only_when_it_differs(order, mentioned):
    r = rules(order)
    tree = build(range(1, r.root_max_keys + 1), order, TreeKind.BSTAR)
    op = BSTAR.insert(tree, r.root_max_keys + 1, r)
    split = next(s for s in op.steps if s.phase is Phase.SPLIT)
    assert ("The root was allowed" in split.detail) is mentioned
