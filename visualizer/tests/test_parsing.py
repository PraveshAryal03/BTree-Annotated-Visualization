import pytest

from btree_stepper.core.parsing import parse_keys, parse_range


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


@pytest.mark.parametrize("text", ["10 40", "10, 40", "10-40", "10 - 40", "10–40", "10 to 40"])
def test_valid_range(text):
    assert parse_range(text) == (10, 40)


def test_range_of_one_key():
    assert parse_range("25 25") == (25, 25)


@pytest.mark.parametrize("text, message", [
    ("", "Type two numbers"),
    ("10", "Type two numbers"),
    ("10 20 30", "exactly two numbers"),
    ("40 10", "smaller number first"),
    ("abc 5", "not a whole number"),
    ("5 1000", "out of range"),
])
def test_invalid_range(text, message):
    with pytest.raises(ValueError, match=message):
        parse_range(text)
