"""Turn the text a learner typed into a list of keys, or explain what's wrong."""

from __future__ import annotations

import re

MIN_KEY = 0
MAX_KEY = 999
MAX_KEYS_PER_ENTRY = 30


def parse_keys(text: str) -> list[int]:
    """Parse ``"10, 20 30"`` into ``[10, 20, 30]``.

    Raises ValueError with a message that can be shown to the learner.
    """
    tokens = [t for t in re.split(r"[\s,;]+", text.strip()) if t]
    if not tokens:
        raise ValueError("Type a number first, for example 50.")
    if len(tokens) > MAX_KEYS_PER_ENTRY:
        raise ValueError(f"Please enter at most {MAX_KEYS_PER_ENTRY} numbers at once.")
    keys = []
    for token in tokens:
        if not re.fullmatch(r"-?\d+", token):
            raise ValueError(f"'{token}' is not a whole number.")
        value = int(token)
        if not MIN_KEY <= value <= MAX_KEY:
            raise ValueError(f"{value} is out of range; use numbers {MIN_KEY}–{MAX_KEY}.")
        keys.append(value)
    return keys


RANGE_EXAMPLE = "for example 10 40"


def parse_range(text: str) -> tuple[int, int]:
    """Parse ``"10 40"``, ``"10-40"`` or ``"10 to 40"`` into ``(10, 40)``.

    Raises ValueError with a message that can be shown to the learner.
    """
    spaced = re.sub(r"(?<=\d)\s*(?:-|–|to)\s*(?=\d)", " ", text.strip())
    if len([t for t in re.split(r"[\s,;]+", spaced) if t]) < 2:
        raise ValueError(f"Type two numbers for the range, {RANGE_EXAMPLE}.")
    keys = parse_keys(spaced)
    if len(keys) != 2:
        raise ValueError(f"A range needs exactly two numbers, {RANGE_EXAMPLE}.")
    low, high = keys
    if low > high:
        raise ValueError(f"Put the smaller number first: {high} {low}.")
    return low, high
