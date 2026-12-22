"""The AI badge comes only from duels the CPU was not adjusted to."""
import json
import unittest

from scripts.publish_ai_decisions import BADGE, SCORE, generated


def score(**changes):
    return json.dumps({"schemaVersion": 1, "adjustedTo": False, "duels": 2, "same": 9, "compared": 10, **changes})


class AiDecisionsTests(unittest.TestCase):
    def test_percentage(self):
        self.assertEqual(json.loads(generated(score()))["message"], "9/10 decisões (90.00%)")

    def test_rejects_adjusted_or_impossible_scores(self):
        for changes in ({"adjustedTo": True}, {"same": 11}, {"compared": 0, "same": 0}, {"duels": 0}, {"same": "9"}):
            with self.subTest(changes=changes), self.assertRaises(ValueError):
                generated(score(**changes))

    def test_checked_in_badge(self):
        self.assertEqual(BADGE.read_text(encoding="utf-8"), generated(SCORE.read_text(encoding="utf-8")))


if __name__ == "__main__":
    unittest.main()
