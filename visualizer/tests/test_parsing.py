import pytest

from btree_stepper.core.parsing import parse_keys


@pytest.mark.parametrize("text, expected", [
    ("50", [50]),
    ("10, 20 30", [10, 20, 30]),
    ("  7;8 ", [7, 8]),
])
def test_valid_input(text, expected):
    assert parse_keys(text) == expected


@pytest.mark.parametrize("text, message", [
    ("", "Type a number"),
    ("abc", "not a whole number"),
    ("1.5", "not a whole number"),
    ("-3", "out of range"),
    ("1000", "out of range"),
    (" ".join(["1"] * 31), "at most"),
])
def test_invalid_input(text, message):
    with pytest.raises(ValueError, match=message):
        parse_keys(text)
