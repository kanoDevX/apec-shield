"""The Python formula port must agree with the backend evaluator: the cases are mirrored from
`apec-shield-backend/tests/ApecShield.UnitTests/Calculated/FormulaTests.cs` (regenerate them when that file changes)."""

from __future__ import annotations

import math

import pytest

from app.calculated.formula import FormulaError, parse

VARS = ["rho", "h", "x", "y"]
VALUES = {"rho": 1.2, "h": 2000.0, "x": 3.0, "y": 4.0}

KNOWN = [
    ("0.0981 * rho * h", 235.44),
    ("1 + 2 * 3", 7),
    ("(1 + 2) * 3", 9),
    ("2 ^ 3 ^ 2", 512),
    ("-2 ^ 2", -4),
    ("(-2) ^ 2", 4),
    ("2 ^ -1", 0.5),
    ("--x", 3),
    ("+x - -y", 7),
    ("10 / 4 - 1", 1.5),
    ("8 - 3 - 2", 3),
    ("16 / 4 / 2", 2),
    ("sqrt(x*x + y*y)", 5),
    ("abs(x - y)", 1),
    ("ln(e)", 1),
    ("log10(1000)", 3),
    ("exp(0)", 1),
    ("sin(0) + cos(0) + tan(0)", 1),
    ("asin(1) * 2 - pi", 0),
    ("acos(1) + atan(0)", 0),
    ("min(x, y, 2)", 2),
    ("max(x, y)", 4),
    ("pow(x, 2)", 9),
    ("round(2.375, 2)", 2.38),
    ("round(-2.5)", -3),
    ("SQRT(16) + PI - Pi", 4),
    (".5 + 1.5e1 + 2E-1", 15.7),
    ("  x\t*\r\n y ", 12),
]

NON_FINITE = [
    "1 / (x - 3)",
    "sqrt(-1)",
    "ln(0)",
    "10 ^ 400",
    "round(x, 1.5)",
    "round(x, 16)",
    "round(x, -1)",
    "round(1 / 0, 1)",
    "asin(2)",
]

ERRORS = [
    (None, "FORMULA_EMPTY", 0),
    ("   ", "FORMULA_EMPTY", 0),
    ("x + z", "UNKNOWN_VARIABLE", 4),
    ("X", "UNKNOWN_VARIABLE", 0),
    ("foo(x)", "UNKNOWN_FUNCTION", 0),
    ("sqrt", "FORMULA_INVALID", 0),
    ("sqrt(x, y)", "FORMULA_ARGUMENT_COUNT", 0),
    ("min(x)", "FORMULA_ARGUMENT_COUNT", 0),
    ("max(1,2,3,4,5,6,7,8,9,10,11)", "FORMULA_ARGUMENT_COUNT", 0),
    ("x +", "FORMULA_INVALID", 3),
    ("x y", "FORMULA_INVALID", 2),
    ("(x + y", "FORMULA_UNBALANCED_PARENTHESES", 0),
    ("sqrt(x", "FORMULA_UNBALANCED_PARENTHESES", 4),
    ("x + y)", "FORMULA_UNBALANCED_PARENTHESES", 5),
    ("(x y)", "FORMULA_INVALID", 3),
    ("x $ y", "FORMULA_INVALID_CHARACTER", 2),
    ("x == y", "FORMULA_INVALID_CHARACTER", 2),
    ("2x", "FORMULA_INVALID_NUMBER", 0),
    ("2.5.1", "FORMULA_INVALID_NUMBER", 0),
    ("1e999", "FORMULA_INVALID_NUMBER", 0),
    (".", "FORMULA_INVALID_NUMBER", 0),
    ("1e", "FORMULA_INVALID_NUMBER", 0),
    ("x, y", "FORMULA_INVALID", 1),
    ("()", "FORMULA_INVALID", 1),
    ("*x", "FORMULA_INVALID", 0),
]

HOSTILE = [
    'System.IO.File.Delete("x")',
    'System.Diagnostics.Process.Start("cmd")',
    "while(1){}",
    "x; drop table Users",
    "eval(x)",
    "GetType()",
    "typeof(x)",
    "new object()",
    "x => x",
    '"text"',
    "x[0]",
    "１+２",
    "x\x00",
]


@pytest.mark.parametrize(("formula", "expected"), KNOWN)
def test_known_results(formula, expected):
    assert parse(formula, VARS).evaluate(VALUES) == pytest.approx(expected, abs=1e-9)


@pytest.mark.parametrize("formula", NON_FINITE)
def test_non_finite_results_are_returned_not_raised(formula):
    assert not math.isfinite(parse(formula, VARS).evaluate(VALUES))


@pytest.mark.parametrize(("formula", "code", "position"), ERRORS)
def test_invalid_formulas_report_code_and_position(formula, code, position):
    with pytest.raises(FormulaError) as error:
        parse(formula, VARS)
    assert (error.value.code, error.value.position) == (code, position)


@pytest.mark.parametrize("formula", HOSTILE)
def test_code_is_never_a_formula(formula):
    with pytest.raises(FormulaError):
        parse(formula, VARS)


def test_petroleum_formulas_and_used_variables():
    darcy = parse("k * A * dp / (mu * L)", ["k", "A", "dp", "mu", "L"])
    assert darcy.evaluate({"k": 0.5, "A": 10, "dp": 2, "mu": 1, "L": 5}) == pytest.approx(2)
    assert parse("0.0981 * rho * h", VARS).evaluate({**VALUES, "rho": 1.05, "h": 1000}) == pytest.approx(103.005)
    assert parse("rho * 2 + rho", VARS).used == {"rho"}
    assert parse("pi", VARS).used == set()


def test_length_and_depth_limits():
    with pytest.raises(FormulaError) as error:
        parse("x+" * 300 + "x", VARS)
    assert error.value.code == "FORMULA_TOO_LONG"
    with pytest.raises(FormulaError) as error:
        parse("-" * 40 + "x", VARS)
    assert error.value.code == "FORMULA_TOO_DEEP"
    with pytest.raises(FormulaError) as error:
        parse("+".join(["x"] * 120), VARS)
    assert error.value.code in ("FORMULA_TOO_COMPLEX", "FORMULA_TOO_DEEP")
