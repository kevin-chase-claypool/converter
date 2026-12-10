"""Regression coverage for the typed program-plan boundary."""

import dataclasses
import sys
import unittest
from pathlib import Path


sys.path.insert(0, str(Path(__file__).resolve().parents[1]))

import converter_core as converter


class ProgramPlanTests(unittest.TestCase):
    def _plan(self):
        settings = converter.Settings(
            bed_compensation_path="",
            theta_mode="fixed",
            theta_offset=0.0,
            flip_y=False,
        )
        return converter.plan_program(
            [[(10.0, 20.0), (20.0, 20.0)]],
            settings,
        )

    def test_plan_and_jobs_expose_named_records(self):
        plan = self._plan()

        self.assertIsInstance(plan, converter.ProgramPlan)
        self.assertIsInstance(plan.planned_jobs[0], converter.PlannedJob)
        self.assertEqual(plan.center, (0.0, 0.0))
        self.assertEqual(plan.planned_jobs[0].thetas[0], 0.0)

    def test_mapping_compatibility_matches_named_fields(self):
        plan = self._plan()

        self.assertEqual(plan["center"], plan.center)
        self.assertEqual(
            plan["planned_jobs"],
            plan.planned_jobs,
        )
        self.assertEqual(set(plan), set(converter.ProgramPlan._FIELDS))

    def test_legacy_mapping_can_be_coerced_without_gcode_changes(self):
        plan = self._plan()
        legacy = dict(plan)
        coerced = converter.ProgramPlan.coerce(legacy)

        self.assertIsInstance(coerced, converter.ProgramPlan)
        self.assertEqual(coerced.planned_jobs, plan.planned_jobs)

    def test_plan_record_is_immutable(self):
        plan = self._plan()

        self.assertTrue(dataclasses.is_dataclass(plan))
        with self.assertRaises(dataclasses.FrozenInstanceError):
            plan.center = (1.0, 1.0)


if __name__ == "__main__":
    unittest.main()
