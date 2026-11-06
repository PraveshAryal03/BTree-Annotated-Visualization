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
