"""Typed boundary for one complete converter program plan."""

from __future__ import annotations

from collections.abc import Iterator, Mapping
from dataclasses import dataclass
from typing import Any, ClassVar, NamedTuple


__all__ = ["PlannedJob", "ProgramPlan"]


class PlannedJob(NamedTuple):
    """One ordered contour plus its planned bed-angle schedule."""

    contour: dict[str, Any]
    points: Any
    thetas: list[float]
    strategies: list[str]


@dataclass(frozen=True, slots=True)
class ProgramPlan(Mapping[str, Any]):
    """All state required to emit or preview one planned program.

    Mapping compatibility is temporary. New code should use the named fields.
    """

    center: tuple[float, float]
    source_center: tuple[float, float]
    contours: list[Any]
    planned_jobs: tuple[PlannedJob, ...]
    bed_compensation: Any | None
    planning_radius_mm: float
    compensation_safety_margin_mm: float
    pen_radius_safety_margin_mm: float
    machine_reach_radius_mm: float
    paper_frame: Any | None
    wave_row_schedule: Any | None
    shared_theta_schedule: Any | None
    wave_baseline_grid: dict[str, Any] | None
    contour_join: dict[str, Any] | None

    _FIELDS: ClassVar[tuple[str, ...]] = (
        "center",
        "source_center",
        "contours",
        "planned_jobs",
        "bed_compensation",
        "planning_radius_mm",
        "compensation_safety_margin_mm",
        "pen_radius_safety_margin_mm",
        "machine_reach_radius_mm",
        "paper_frame",
        "wave_row_schedule",
        "shared_theta_schedule",
        "wave_baseline_grid",
        "contour_join",
    )

    def __getitem__(self, key: str) -> Any:
        if key not in self._FIELDS:
            raise KeyError(key)
        return getattr(self, key)

    def __iter__(self) -> Iterator[str]:
        return iter(self._FIELDS)

    def __len__(self) -> int:
        return len(self._FIELDS)

    @classmethod
    def coerce(
        cls,
        value: ProgramPlan | Mapping[str, Any] | None,
    ) -> ProgramPlan | None:
        """Accept the temporary mapping form while callers migrate."""

        if value is None or isinstance(value, cls):
            return value
        missing = sorted(set(cls._FIELDS) - set(value))
        if missing:
            raise TypeError(
                "program plan is missing required fields: "
                + ", ".join(missing)
            )
        jobs = tuple(
            job if isinstance(job, PlannedJob) else PlannedJob(*job)
            for job in value["planned_jobs"]
        )
        return cls(
            center=tuple(value["center"]),
            source_center=tuple(value["source_center"]),
            contours=list(value["contours"]),
            planned_jobs=jobs,
            bed_compensation=value["bed_compensation"],
            planning_radius_mm=float(value["planning_radius_mm"]),
            compensation_safety_margin_mm=float(
                value["compensation_safety_margin_mm"]
            ),
            pen_radius_safety_margin_mm=float(
                value["pen_radius_safety_margin_mm"]
            ),
            machine_reach_radius_mm=float(
                value["machine_reach_radius_mm"]
            ),
            paper_frame=value["paper_frame"],
            wave_row_schedule=value["wave_row_schedule"],
            shared_theta_schedule=value["shared_theta_schedule"],
            wave_baseline_grid=value["wave_baseline_grid"],
            contour_join=value["contour_join"],
        )
