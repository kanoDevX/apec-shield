"""Calibrates the attempt-level integrity model on simulated students (AI prompt 04 §1).

    uv run python scripts/calibrate.py [--honest 2000] [--cheaters 500] [--seed 7]

Honest students: ability-driven correctness; log-normal answer times scaled by difficulty and reading time; rare
answer changes, glance-and-return visits and brief focus losses. Cheaters: (1) a leaked key, hard questions answered
correctly in a fraction of the reading time, (2) looking answers up, long single pauses then correct on hard
questions, (3) scripted pacing, nearly identical times on every question. Reports the share of each population per
risk level; the documented results are in docs/INTEGRITY_MODEL.md. Target: High-level FPR < 2 % on honest students.
"""

from __future__ import annotations

import argparse
import math
import random
import statistics
import sys
import uuid
from dataclasses import dataclass
from pathlib import Path
from typing import Any

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))

from app.integrity.attempt import analyse_attempt
from app.integrity.model import DEFAULT, Level, Thresholds
from app.jobs.contracts import AttemptAnalysisRequest

DIFFICULTY_SHARE = (("Easy", 0.3), ("Medium", 0.45), ("Hard", 0.25))
LOGIT = {"Easy": 1.5, "Medium": 0.5, "Hard": -0.6}
THINK = {"Easy": 1.3, "Medium": 1.7, "Hard": 2.4}  # median time / expected reading time


@dataclass(frozen=True)
class Item:
    ref: str
    difficulty: str
    words: int
    options: int
    points: int


def make_test(rng: random.Random, count: int = 20) -> list[Item]:
    """A typical test: 30 % easy, 45 % medium, 25 % hard questions in random order."""
    difficulties = [d for d, share in DIFFICULTY_SHARE for _ in range(round(share * count))][:count]
    rng.shuffle(difficulties)
    items = []
    for i, difficulty in enumerate(difficulties):
        items.append(Item(f"q_{i:04d}", difficulty, rng.randint(15, 90), 4 if rng.random() < 0.85 else 0, rng.choice([1, 1, 2])))
    return items


def _read(item: Item, t: Thresholds) -> float:
    return t.read_ms_per_word * item.words + t.read_ms_per_option * item.options


def honest(rng: random.Random, items: list[Item], t: Thresholds) -> dict[str, Any]:
    ability, speed = rng.gauss(0, 1), rng.lognormvariate(0, 0.25)
    rows, visits, clock = [], [], 60_000
    for _position, item in enumerate(items, 1):
        correct = rng.random() < 1 / (1 + math.exp(-(ability + LOGIT[item.difficulty])))
        time = int(_read(item, t) * THINK[item.difficulty] * speed * rng.lognormvariate(0, 0.45))
        changes = 1 if rng.random() < 0.08 else 0
        if rng.random() < 0.1:  # glance, move on, come back later
            visits.append((item.ref, clock, clock + rng.randint(600, 1900)))
            clock += 2000
        visits.append((item.ref, clock, clock + time))
        clock += time + 500
        rows.append((item, correct, time, changes, clock))
    losses = [rng.randint(60_000, clock) for _ in range(_poisson(rng, 0.6))]
    return _request(items, rows, visits, losses, network=rng.random() < 0.02)


def cheater(rng: random.Random, items: list[Item], t: Thresholds, kind: str) -> dict[str, Any]:
    base = honest(rng, items, t)
    hard = [q for q in base["questions"] if q["difficulty"] == "Hard"]
    if kind == "leaked_key":
        for q in rng.sample(hard, max(1, int(len(hard) * 0.6))):
            item = next(i for i in items if i.ref == q["questionRef"])
            _set(q, correct=True, time=int(_read(item, t) * rng.uniform(0.08, 0.2)))
    elif kind == "lookup":
        for q in rng.sample(hard, min(len(hard), rng.randint(3, 5))):
            item = next(i for i in items if i.ref == q["questionRef"])
            _set(q, correct=True, time=int(_read(item, t) * THINK["Hard"] * rng.uniform(5, 9)))
            q["visitCount"] = 1
    elif kind == "scripted":
        pace = rng.randint(12_000, 20_000)
        for q in base["questions"]:
            _set(q, correct=rng.random() < 0.9, time=int(rng.gauss(pace, pace * 0.05)))
    base["violations"] = base["violations"][:2]
    return base


def _set(q: dict[str, Any], *, correct: bool, time: int) -> None:
    q["isCorrect"], q["totalTimeMs"] = correct, max(300, time)
    q["pointsAwarded"] = q["points"] if correct else 0


def _poisson(rng: random.Random, mean: float) -> int:
    count, total = 0, rng.expovariate(1)
    while total < mean:
        count, total = count + 1, total + rng.expovariate(1)
    return count


def _request(items: list[Item], rows: list[Any], visits: list[Any], losses: list[int], network: bool) -> dict[str, Any]:
    violations = [{"type": "BriefFocusLoss", "offsetMs": o, "durationMs": 800, "action": "Logged"} for o in sorted(losses)]
    if network:
        violations.append({"type": "NetworkChanged", "offsetMs": 90_000, "action": "Logged"})
    return {
        "jobId": str(uuid.uuid4()),
        "attemptRef": "a_sim",
        "testRef": "t_sim",
        "language": "en",
        "status": "Submitted",
        "durationLimitSeconds": 3600,
        "usedSeconds": rows[-1][4] // 1000,
        "questions": [
            {
                "questionRef": item.ref,
                "position": i,
                "type": "SingleChoice" if item.options else "ShortAnswer",
                "difficulty": item.difficulty,
                "wordCount": item.words,
                "optionCount": item.options,
                "points": item.points,
                "isCorrect": correct,
                "pointsAwarded": item.points if correct else 0,
                "totalTimeMs": time,
                "visitCount": sum(1 for v in visits if v[0] == item.ref),
                "answerChangeCount": changes,
                "answeredOffsetMs": answered,
            }
            for i, (item, correct, time, changes, answered) in enumerate(rows, 1)
        ],
        "visits": [{"questionRef": r, "enteredOffsetMs": a, "leftOffsetMs": b} for r, a, b in visits],
        "violations": violations,
        "cohort": {"attemptsCount": 0, "perQuestion": []},
    }


def cohort_of(requests: list[dict[str, Any]]) -> dict[str, Any]:
    per_question = []
    for index, q in enumerate(requests[0]["questions"]):
        times = sorted(r["questions"][index]["totalTimeMs"] for r in requests)
        quartiles = statistics.quantiles(times, n=4)
        per_question.append(
            {
                "questionRef": q["questionRef"],
                "medianTimeMs": int(statistics.median(times)),
                "p25TimeMs": int(quartiles[0]),
                "p75TimeMs": int(quartiles[2]),
                "correctRate": sum(r["questions"][index]["isCorrect"] for r in requests) / len(requests),
            }
        )
    return {"attemptsCount": len(requests), "perQuestion": per_question}


def run(honest_count: int, cheater_count: int, seed: int, t: Thresholds = DEFAULT, class_size: int = 30) -> dict[str, dict[str, float]]:
    rng = random.Random(seed)
    populations: dict[str, list[Level]] = {}
    for scenario, size in (("full", class_size), ("small", 4)):
        items = make_test(rng)
        cohort = cohort_of([honest(rng, items, t) for _ in range(size)])
        groups = {"honest": [honest(rng, items, t) for _ in range(honest_count)]}
        for kind in ("leaked_key", "lookup", "scripted"):
            groups[kind] = [cheater(rng, items, t, kind) for _ in range(cheater_count)]
        for name, requests in groups.items():
            levels = []
            for body in requests:
                body["cohort"] = cohort
                levels.append(analyse_attempt(AttemptAnalysisRequest.model_validate(body), t).level)
            populations[f"{scenario}:{name}"] = levels
    return {
        name: {level.value: round(sum(1 for got in levels if got == level) / len(levels), 4) for level in Level}
        for name, levels in populations.items()
    }


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--honest", type=int, default=2000)
    parser.add_argument("--cheaters", type=int, default=500)
    parser.add_argument("--seed", type=int, default=7)
    args = parser.parse_args()
    report = run(args.honest, args.cheaters, args.seed)
    print(f"{'population':<22} {'Low':>7} {'Medium':>7} {'High':>7}")
    for name, shares in report.items():
        print(f"{name:<22} {shares['Low']:>7.1%} {shares['Medium']:>7.1%} {shares['High']:>7.1%}")


if __name__ == "__main__":
    main()
