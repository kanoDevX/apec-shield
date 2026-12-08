"""Python port of the backend's safe formula evaluator (`ApecShield.Domain.Questions.Calculated.Formula`, BE11).

Same grammar, functions, constants, limits and error codes, so a formula the AI service accepts is one the API
accepts. A small recursive-descent parser builds an AST: no `eval`, no scripting engine.

    expression := term (("+" | "-") term)*
    term       := unary (("*" | "/") unary)*
    unary      := ("-" | "+") unary | power
    power      := primary ("^" unary)?
    primary    := number | constant | variable | function "(" expression ("," expression)* ")" | "(" expression ")"

`^` is right-associative and binds tighter than unary minus (`-2^2 = -4`). Evaluation follows IEEE doubles like .NET:
division by zero gives ±∞ or NaN, a domain error gives NaN; it never raises.
"""

from __future__ import annotations

import math
from collections.abc import Callable, Mapping, Sequence
from dataclasses import dataclass

MAX_LENGTH = 500
MAX_DEPTH = 32
MAX_NODES = 200
MAX_IDENTIFIER = 32
MAX_RECURSION = 4 * MAX_DEPTH
MAX_LIST_ARGS = 10
MAX_ROUND_DIGITS = 15


class FormulaError(ValueError):
    def __init__(self, code: str, position: int) -> None:
        super().__init__(f"{code} at {position}")
        self.code = code
        self.position = position


def _safe(fn: Callable[[float], float]) -> Callable[[list[float]], float]:
    def apply(args: list[float]) -> float:
        try:
            return fn(args[0])
        except (ValueError, OverflowError):
            return math.inf if fn is math.exp and args[0] > 0 else math.nan

    return apply


def _ln(x: float) -> float:
    if x == 0:
        return -math.inf
    return math.log(x) if x > 0 else math.nan


def _log10(x: float) -> float:
    if x == 0:
        return -math.inf
    return math.log10(x) if x > 0 else math.nan


def _sqrt(x: float) -> float:
    return math.sqrt(x) if x >= 0 else math.nan


def _tan(x: float) -> float:
    return math.tan(x) if math.isfinite(x) else math.nan


def _pow(a: float, b: float) -> float:
    try:
        result = math.pow(a, b)
    except ZeroDivisionError:
        return math.inf  # 0 ** negative
    except OverflowError:
        return math.inf if a > 0 or (float(b).is_integer() and b % 2 == 0) else -math.inf
    except ValueError:
        return math.nan  # negative ** fractional
    return result


def _round(args: list[float]) -> float:
    value = args[0]
    digits = args[1] if len(args) > 1 else 0.0
    if not math.isfinite(value) or not math.isfinite(digits) or digits != math.floor(digits) or not 0 <= digits <= MAX_ROUND_DIGITS:
        return math.nan
    factor = 10 ** int(digits)
    scaled = abs(value) * factor
    rounded = math.floor(scaled + 0.5)  # half away from zero, like MidpointRounding.AwayFromZero
    return math.copysign(rounded / factor, value)


@dataclass(frozen=True)
class Function:
    name: str
    min_args: int
    max_args: int
    apply: Callable[[list[float]], float]


FUNCTIONS: dict[str, Function] = {
    f.name: f
    for f in (
        Function("sqrt", 1, 1, _safe(_sqrt)),
        Function("abs", 1, 1, lambda a: abs(a[0])),
        Function("ln", 1, 1, _safe(_ln)),
        Function("log10", 1, 1, _safe(_log10)),
        Function("exp", 1, 1, _safe(math.exp)),
        Function("sin", 1, 1, _safe(lambda x: math.sin(x) if math.isfinite(x) else math.nan)),
        Function("cos", 1, 1, _safe(lambda x: math.cos(x) if math.isfinite(x) else math.nan)),
        Function("tan", 1, 1, _safe(_tan)),
        Function("asin", 1, 1, _safe(lambda x: math.asin(x) if -1 <= x <= 1 else math.nan)),
        Function("acos", 1, 1, _safe(lambda x: math.acos(x) if -1 <= x <= 1 else math.nan)),
        Function("atan", 1, 1, _safe(math.atan)),
        Function("min", 2, MAX_LIST_ARGS, lambda a: math.nan if any(math.isnan(x) for x in a) else min(a)),
        Function("max", 2, MAX_LIST_ARGS, lambda a: math.nan if any(math.isnan(x) for x in a) else max(a)),
        Function("pow", 2, 2, lambda a: _pow(a[0], a[1])),
        Function("round", 1, 2, _round),
    )
}
CONSTANTS = {"pi": math.pi, "e": math.e}


def is_reserved(name: str) -> bool:
    return name.lower() in FUNCTIONS or name.lower() in CONSTANTS


# ----- AST ------------------------------------------------------------------------------------------------------------


@dataclass(frozen=True)
class Node:
    depth: int
    size: int

    def evaluate(self, values: Sequence[float]) -> float:
        raise NotImplementedError


@dataclass(frozen=True)
class NumberNode(Node):
    value: float

    def evaluate(self, values: Sequence[float]) -> float:
        return self.value


@dataclass(frozen=True)
class VariableNode(Node):
    index: int

    def evaluate(self, values: Sequence[float]) -> float:
        return values[self.index]


@dataclass(frozen=True)
class NegateNode(Node):
    operand: Node

    def evaluate(self, values: Sequence[float]) -> float:
        return -self.operand.evaluate(values)


@dataclass(frozen=True)
class BinaryNode(Node):
    op: str
    left: Node
    right: Node

    def evaluate(self, values: Sequence[float]) -> float:
        a, b = self.left.evaluate(values), self.right.evaluate(values)
        if self.op == "+":
            return a + b
        if self.op == "-":
            return a - b
        if self.op == "*":
            return a * b
        if self.op == "/":
            if b == 0:
                return math.nan if a == 0 or math.isnan(a) else math.copysign(math.inf, a) * math.copysign(1.0, b)
            return a / b
        return _pow(a, b)


@dataclass(frozen=True)
class CallNode(Node):
    function: Function
    arguments: tuple[Node, ...]

    def evaluate(self, values: Sequence[float]) -> float:
        return self.function.apply([a.evaluate(values) for a in self.arguments])


def _leaf_number(value: float) -> NumberNode:
    return NumberNode(1, 1, value)


# ----- tokenizer ------------------------------------------------------------------------------------------------------


@dataclass(frozen=True)
class Token:
    kind: str  # number | identifier | operator | open | close | comma | end
    text: str
    position: int
    number: float = 0.0


def tokenize(text: str) -> list[Token]:
    tokens: list[Token] = []
    i = 0
    while i < len(text):
        c = text[i]
        if c in " \t\r\n":
            i += 1
        elif c.isascii() and (c.isdigit() or c == "."):
            token, i = _read_number(text, i)
            tokens.append(token)
        elif c.isascii() and (c.isalpha() or c == "_"):
            start = i
            while i < len(text) and text[i].isascii() and (text[i].isalnum() or text[i] == "_"):
                i += 1
            if i - start > MAX_IDENTIFIER:
                raise FormulaError("UNKNOWN_VARIABLE", start)
            tokens.append(Token("identifier", text[start:i], start))
        elif c in "+-*/^":
            tokens.append(Token("operator", c, i))
            i += 1
        elif c in "(),":
            tokens.append(Token({"(": "open", ")": "close", ",": "comma"}[c], c, i))
            i += 1
        else:
            raise FormulaError("FORMULA_INVALID_CHARACTER", i)
    tokens.append(Token("end", "", len(text)))
    return tokens


def _digits(text: str, i: int) -> int:
    while i < len(text) and text[i].isascii() and text[i].isdigit():
        i += 1
    return i


def _read_number(text: str, i: int) -> tuple[Token, int]:
    start = i
    i = _digits(text, i)
    if i < len(text) and text[i] == ".":
        i = _digits(text, i + 1)
    if i < len(text) and text[i] in "eE":
        exponent = i + 1
        if exponent < len(text) and text[exponent] in "+-":
            exponent += 1
        if exponent < len(text) and text[exponent].isascii() and text[exponent].isdigit():
            i = _digits(text, exponent)
    raw = text[start:i]
    try:
        value = float(raw)
    except ValueError:
        raise FormulaError("FORMULA_INVALID_NUMBER", start) from None
    if not math.isfinite(value):
        raise FormulaError("FORMULA_INVALID_NUMBER", start)
    if i < len(text) and text[i].isascii() and (text[i].isalnum() or text[i] in "._"):
        raise FormulaError("FORMULA_INVALID_NUMBER", start)
    return Token("number", raw, start, value), i


# ----- parser ---------------------------------------------------------------------------------------------------------


class _Parser:
    def __init__(self, tokens: list[Token], variables: Sequence[str]) -> None:
        self.tokens = tokens
        self.variables = list(variables)
        self.index = 0
        self.recursion = 0
        self.used: set[str] = set()

    @property
    def current(self) -> Token:
        return self.tokens[self.index]

    def advance(self) -> Token:
        token = self.tokens[self.index]
        self.index += 1
        return token

    def is_op(self, op: str) -> bool:
        return self.current.kind == "operator" and self.current.text == op

    def enter(self) -> None:
        self.recursion += 1
        if self.recursion > MAX_RECURSION:
            raise FormulaError("FORMULA_TOO_DEEP", self.current.position)

    @staticmethod
    def checked(node: Node, position: int) -> Node:
        if node.depth > MAX_DEPTH:
            raise FormulaError("FORMULA_TOO_DEEP", position)
        if node.size > MAX_NODES:
            raise FormulaError("FORMULA_TOO_COMPLEX", position)
        return node

    @staticmethod
    def binary(op: str, left: Node, right: Node) -> BinaryNode:
        return BinaryNode(max(left.depth, right.depth) + 1, left.size + right.size + 1, op, left, right)

    def parse_all(self) -> Node:
        root = self.expression()
        if self.current.kind == "close":
            raise FormulaError("FORMULA_UNBALANCED_PARENTHESES", self.current.position)
        if self.current.kind != "end":
            raise FormulaError("FORMULA_INVALID", self.current.position)
        return root

    def expression(self) -> Node:
        self.enter()
        node = self.term()
        while self.is_op("+") or self.is_op("-"):
            op = self.advance()
            node = self.checked(self.binary(op.text, node, self.term()), op.position)
        self.recursion -= 1
        return node

    def term(self) -> Node:
        node = self.unary()
        while self.is_op("*") or self.is_op("/"):
            op = self.advance()
            node = self.checked(self.binary(op.text, node, self.unary()), op.position)
        return node

    def unary(self) -> Node:
        self.enter()
        if self.is_op("-"):
            op = self.advance()
            operand = self.unary()
            node: Node = self.checked(NegateNode(operand.depth + 1, operand.size + 1, operand), op.position)
        elif self.is_op("+"):
            self.advance()
            node = self.unary()
        else:
            node = self.power()
        self.recursion -= 1
        return node

    def power(self) -> Node:
        node = self.primary()
        if self.is_op("^"):
            op = self.advance()
            node = self.checked(self.binary("^", node, self.unary()), op.position)
        return node

    def primary(self) -> Node:
        token = self.current
        if token.kind == "number":
            self.advance()
            return _leaf_number(token.number)
        if token.kind == "identifier":
            self.advance()
            return self.call(token) if self.current.kind == "open" else self.name(token)
        if token.kind == "open":
            self.advance()
            inner = self.expression()
            self.expect("close", token.position)
            return inner
        raise FormulaError("FORMULA_INVALID", token.position)

    def name(self, token: Token) -> Node:
        if token.text in self.variables:
            self.used.add(token.text)
            return VariableNode(1, 1, self.variables.index(token.text))
        if token.text.lower() in CONSTANTS:
            return _leaf_number(CONSTANTS[token.text.lower()])
        raise FormulaError("FORMULA_INVALID" if token.text.lower() in FUNCTIONS else "UNKNOWN_VARIABLE", token.position)

    def call(self, name: Token) -> Node:
        function = FUNCTIONS.get(name.text.lower())
        if function is None:
            raise FormulaError("UNKNOWN_FUNCTION", name.position)
        opened = self.advance()
        arguments = [self.expression()]
        while self.current.kind == "comma":
            self.advance()
            arguments.append(self.expression())
        self.expect("close", opened.position)
        if not function.min_args <= len(arguments) <= function.max_args:
            raise FormulaError("FORMULA_ARGUMENT_COUNT", name.position)
        node = CallNode(max(a.depth for a in arguments) + 1, sum(a.size for a in arguments) + 1, function, tuple(arguments))
        return self.checked(node, name.position)

    def expect(self, kind: str, opened_at: int) -> None:
        if self.current.kind == kind:
            self.advance()
            return
        if self.current.kind == "end":
            raise FormulaError("FORMULA_UNBALANCED_PARENTHESES", opened_at)
        raise FormulaError("FORMULA_INVALID", self.current.position)


@dataclass(frozen=True)
class Formula:
    root: Node
    variables: tuple[str, ...]
    used: frozenset[str]

    def evaluate(self, values: Mapping[str, float]) -> float:
        return self.root.evaluate([values[name] for name in self.variables])


def parse(text: str | None, variables: Sequence[str]) -> Formula:
    if text is None or not text.strip():
        raise FormulaError("FORMULA_EMPTY", 0)
    if len(text) > MAX_LENGTH:
        raise FormulaError("FORMULA_TOO_LONG", MAX_LENGTH)
    parser = _Parser(tokenize(text), variables)
    root = parser.parse_all()
    return Formula(root, tuple(variables), frozenset(parser.used))
