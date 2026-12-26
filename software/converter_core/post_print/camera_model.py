"""Pinhole/Brown-Conrady camera model and planar image registration."""

from __future__ import annotations

from dataclasses import dataclass
import json
import math
from pathlib import Path

from ..geometry_tensors import Covariance2D
from .models import canonical_json, finite, sha256_bytes


CAMERA_MODEL_SCHEMA = "xytheta-camera-intrinsics-v1"


@dataclass(frozen=True)
class CameraIntrinsics:
    image_width: int
    image_height: int
    fx: float
    fy: float
    cx: float
    cy: float
    k1: float = 0.0
    k2: float = 0.0
    p1: float = 0.0
    p2: float = 0.0
    k3: float = 0.0
    calibrated_at: str = ""
    source: str = ""

    def __post_init__(self):
        for name in ("image_width", "image_height"):
            value = getattr(self, name)
            if isinstance(value, bool) or int(value) != value or int(value) < 1:
                raise ValueError("%s must be a positive integer" % name)
            object.__setattr__(self, name, int(value))
        for name in ("fx", "fy", "cx", "cy"):
            value = finite(getattr(self, name), name)
            if name in ("fx", "fy") and value <= 0.0:
                raise ValueError("%s must be positive" % name)
            object.__setattr__(self, name, value)
        for name in ("k1", "k2", "p1", "p2", "k3"):
            object.__setattr__(self, name, finite(getattr(self, name), name))
        object.__setattr__(self, "calibrated_at", str(self.calibrated_at or ""))
        object.__setattr__(self, "source", str(self.source or ""))

    def as_dict(self) -> dict:
        return {
            "schema": CAMERA_MODEL_SCHEMA,
            "image_width": self.image_width,
            "image_height": self.image_height,
            "fx": self.fx,
            "fy": self.fy,
            "cx": self.cx,
            "cy": self.cy,
            "k1": self.k1,
            "k2": self.k2,
            "p1": self.p1,
            "p2": self.p2,
            "k3": self.k3,
            "calibrated_at": self.calibrated_at,
            "source": self.source,
        }

    @property
    def sha256(self) -> str:
        return sha256_bytes(canonical_json(self.as_dict()).encode("utf-8"))

    def to_json(self) -> str:
        return json.dumps(self.as_dict(), indent=2, sort_keys=True) + "\n"

    @classmethod
    def from_dict(cls, data: dict) -> "CameraIntrinsics":
        if not isinstance(data, dict) or data.get("schema") != CAMERA_MODEL_SCHEMA:
            raise ValueError("camera intrinsics have an unsupported schema")
        try:
            return cls(
                image_width=data["image_width"],
                image_height=data["image_height"],
                fx=data["fx"],
                fy=data["fy"],
                cx=data["cx"],
                cy=data["cy"],
                k1=data.get("k1", 0.0),
                k2=data.get("k2", 0.0),
                p1=data.get("p1", 0.0),
                p2=data.get("p2", 0.0),
                k3=data.get("k3", 0.0),
                calibrated_at=data.get("calibrated_at", ""),
                source=data.get("source", ""),
            )
        except KeyError as error:
            raise ValueError(
                "camera intrinsics are missing %s" % error.args[0]
            ) from error


@dataclass(frozen=True)
class CameraCalibrationResult:
    intrinsics: CameraIntrinsics
    rms_reprojection_error_px: float
    view_count: int
    pattern_columns: int
    pattern_rows: int
    square_size_mm: float

    def as_dict(self) -> dict:
        return {
            "intrinsics": self.intrinsics.as_dict(),
            "rms_reprojection_error_px": self.rms_reprojection_error_px,
            "view_count": self.view_count,
            "pattern_columns": self.pattern_columns,
            "pattern_rows": self.pattern_rows,
            "square_size_mm": self.square_size_mm,
        }


def calibrate_camera_from_checkerboards(
    image_paths,
    *,
    pattern_columns: int,
    pattern_rows: int,
    square_size_mm: float,
    calibrated_at: str = "",
    source: str = "",
) -> CameraCalibrationResult:
    """Run optional OpenCV checkerboard intrinsics calibration."""
    try:
        import cv2
        import numpy as np
    except ImportError as error:
        raise RuntimeError(
            "checkerboard camera calibration requires OpenCV contrib/numpy"
        ) from error
    paths = tuple(Path(path) for path in image_paths)
    if len(paths) < 3:
        raise ValueError("camera calibration needs at least three checkerboard views")
    columns = int(pattern_columns)
    rows = int(pattern_rows)
    square = finite(square_size_mm, "squaresize")
    if columns < 2 or rows < 2 or square <= 0.0:
        raise ValueError("checkerboard pattern and square size must be positive")
    pattern_size = (columns, rows)
    object_corners = np.zeros((columns * rows, 3), np.float32)
    object_corners[:, :2] = (
        np.mgrid[0:columns, 0:rows].T.reshape(-1, 2) * square
    )
    object_points = []
    image_points = []
    image_size = None
    for path in paths:
        image = cv2.imread(str(path), cv2.IMREAD_GRAYSCALE)
        if image is None:
            raise ValueError("cannot read checkerboard image: %s" % path)
        if image_size is None:
            image_size = (image.shape[1], image.shape[0])
        elif image_size != (image.shape[1], image.shape[0]):
            raise ValueError("all checkerboard views must have the same image size")
        found, corners = cv2.findChessboardCornersSB(
            image,
            pattern_size,
            flags=getattr(cv2, "CALIB_CB_EXHAUSTIVE", 0)
            | getattr(cv2, "CALIB_CB_ACCURACY", 0),
        )
        if not found:
            found, corners = cv2.findChessboardCorners(image, pattern_size)
        if not found:
            raise ValueError("checkerboard not found in %s" % path)
        if not getattr(cv2, "CALIB_CB_EXHAUSTIVE", 0):
            corners = cv2.cornerSubPix(
                image,
                corners,
                (11, 11),
                (-1, -1),
                (
                    cv2.TERM_CRITERIA_EPS + cv2.TERM_CRITERIA_MAX_ITER,
                    40,
                    0.001,
                ),
            )
        object_points.append(object_corners)
        image_points.append(corners)
    rms, matrix, distortion, _rvecs, _tvecs = cv2.calibrateCamera(
        object_points,
        image_points,
        image_size,
        None,
        None,
    )
    distortion = tuple(float(value) for value in distortion.ravel())
    while len(distortion) < 5:
        distortion += (0.0,)
    intrinsics = CameraIntrinsics(
        image_width=image_size[0],
        image_height=image_size[1],
        fx=float(matrix[0, 0]),
        fy=float(matrix[1, 1]),
        cx=float(matrix[0, 2]),
        cy=float(matrix[1, 2]),
        k1=distortion[0],
        k2=distortion[1],
        p1=distortion[2],
        p2=distortion[3],
        k3=distortion[4],
        calibrated_at=calibrated_at,
        source=source,
    )
    return CameraCalibrationResult(
        intrinsics=intrinsics,
        rms_reprojection_error_px=float(rms),
        view_count=len(paths),
        pattern_columns=columns,
        pattern_rows=rows,
        square_size_mm=square,
    )


def distort_pixel(
    intrinsics: CameraIntrinsics,
    undistorted_pixel: tuple[float, float],
) -> tuple[float, float]:
    """Project an ideal pinhole pixel through Brown-Conrady distortion."""
    px, py = (finite(undistorted_pixel[0], "pixel X"), finite(undistorted_pixel[1], "pixel Y"))
    x = (px - intrinsics.cx) / intrinsics.fx
    y = (py - intrinsics.cy) / intrinsics.fy
    r2 = x * x + y * y
    radial = 1.0 + intrinsics.k1 * r2 + intrinsics.k2 * r2 * r2 + intrinsics.k3 * r2 * r2 * r2
    xd = x * radial + 2.0 * intrinsics.p1 * x * y + intrinsics.p2 * (r2 + 2.0 * x * x)
    yd = y * radial + intrinsics.p1 * (r2 + 2.0 * y * y) + 2.0 * intrinsics.p2 * x * y
    return (
        intrinsics.fx * xd + intrinsics.cx,
        intrinsics.fy * yd + intrinsics.cy,
    )


def undistort_pixel(
    intrinsics: CameraIntrinsics,
    distorted_pixel: tuple[float, float],
    *,
    iterations: int = 30,
) -> tuple[float, float]:
    """Invert radial/tangential distortion to an ideal pinhole pixel."""
    px, py = distorted_pixel
    xd = (float(px) - intrinsics.cx) / intrinsics.fx
    yd = (float(py) - intrinsics.cy) / intrinsics.fy
    x, y = xd, yd
    for _ in range(max(1, int(iterations))):
        r2 = x * x + y * y
        radial = 1.0 + intrinsics.k1 * r2 + intrinsics.k2 * r2 * r2 + intrinsics.k3 * r2 * r2 * r2
        dx = 2.0 * intrinsics.p1 * x * y + intrinsics.p2 * (r2 + 2.0 * x * x)
        dy = intrinsics.p1 * (r2 + 2.0 * y * y) + 2.0 * intrinsics.p2 * x * y
        if abs(radial) < 1e-12:
            raise ValueError("distortion model is singular at pixel")
        x = (xd - dx) / radial
        y = (yd - dy) / radial
    return intrinsics.fx * x + intrinsics.cx, intrinsics.fy * y + intrinsics.cy


def normalized_ray(
    intrinsics: CameraIntrinsics,
    distorted_pixel: tuple[float, float],
) -> tuple[float, float, float]:
    x_px, y_px = undistort_pixel(intrinsics, distorted_pixel)
    return (
        (x_px - intrinsics.cx) / intrinsics.fx,
        (y_px - intrinsics.cy) / intrinsics.fy,
        1.0,
    )


def fit_planar_homography(
    source_points,
    destination_points,
) -> tuple[float, ...]:
    """Fit a 3x3 projective map from >=4 planar correspondences."""
    source = tuple(source_points)
    destination = tuple(destination_points)
    if len(source) != len(destination) or len(source) < 4:
        raise ValueError("homography needs at least four paired points")
    rows = []
    rhs = []
    for (x, y), (u, v) in zip(source, destination):
        x, y, u, v = map(float, (x, y, u, v))
        rows.append([x, y, 1.0, 0.0, 0.0, 0.0, -u * x, -u * y])
        rhs.append(u)
        rows.append([0.0, 0.0, 0.0, x, y, 1.0, -v * x, -v * y])
        rhs.append(v)
    normal = [[sum(row[i] * row[j] for row in rows) for j in range(8)] for i in range(8)]
    vector = [sum(row[i] * value for row, value in zip(rows, rhs)) for i in range(8)]
    solution = _solve_linear(normal, vector)
    return (*solution, 1.0)


def apply_homography(homography, point) -> tuple[float, float]:
    h = tuple(float(value) for value in homography)
    if len(h) != 9:
        raise ValueError("homography must have nine values")
    x, y = float(point[0]), float(point[1])
    denominator = h[6] * x + h[7] * y + h[8]
    if abs(denominator) < 1e-15:
        raise ValueError("homography maps point to infinity")
    return (
        (h[0] * x + h[1] * y + h[2]) / denominator,
        (h[3] * x + h[4] * y + h[5]) / denominator,
    )


def pixel_to_plane(
    intrinsics: CameraIntrinsics,
    homography,
    distorted_pixel: tuple[float, float],
) -> tuple[float, float]:
    """Undistort a detected pixel and map it to the calibrated plane."""
    return apply_homography(
        homography,
        undistort_pixel(intrinsics, distorted_pixel),
    )


def invert_homography(homography) -> tuple[float, ...]:
    a, b, c, d, e, f, g, h, i = map(float, homography)
    determinant = a * (e * i - f * h) - b * (d * i - f * g) + c * (d * h - e * g)
    if abs(determinant) < 1e-18:
        raise ValueError("homography is singular")
    return (
        (e * i - f * h) / determinant,
        (c * h - b * i) / determinant,
        (b * f - c * e) / determinant,
        (f * g - d * i) / determinant,
        (a * i - c * g) / determinant,
        (c * d - a * f) / determinant,
        (d * h - e * g) / determinant,
        (b * g - a * h) / determinant,
        (a * e - b * d) / determinant,
    )


def project_plane_point(
    intrinsics: CameraIntrinsics,
    homography,
    plane_point: tuple[float, float],
) -> tuple[float, float]:
    """Project a calibrated-plane point to a distorted image pixel."""
    ideal = apply_homography(invert_homography(homography), plane_point)
    return distort_pixel(intrinsics, ideal)


def propagate_pixel_covariance_to_plane(
    intrinsics: CameraIntrinsics,
    homography,
    distorted_pixel: tuple[float, float],
    covariance_px2: Covariance2D,
    *,
    step_px: float = 1e-3,
) -> Covariance2D:
    """Propagate a 2x2 pixel covariance through undistortion and homography.

    The Jacobian is a deterministic central difference in distorted pixel
    coordinates. It maps a pixel-corner or tag-centre covariance (px^2) into
    the caller-calibrated planar frame (mm^2).
    """

    if not isinstance(covariance_px2, Covariance2D):
        raise TypeError("pixel covariance must be Covariance2D")
    step = finite(step_px, "pixel covariance step")
    if step <= 0.0:
        raise ValueError("pixel covariance step must be positive")
    pixel_x, pixel_y = (
        finite(distorted_pixel[0], "pixel X"),
        finite(distorted_pixel[1], "pixel Y"),
    )
    x_plus = pixel_to_plane(
        intrinsics, homography, (pixel_x + step, pixel_y)
    )
    x_minus = pixel_to_plane(
        intrinsics, homography, (pixel_x - step, pixel_y)
    )
    y_plus = pixel_to_plane(
        intrinsics, homography, (pixel_x, pixel_y + step)
    )
    y_minus = pixel_to_plane(
        intrinsics, homography, (pixel_x, pixel_y - step)
    )
    dx_du = (x_plus[0] - x_minus[0]) / (2.0 * step)
    dy_du = (x_plus[1] - x_minus[1]) / (2.0 * step)
    dx_dv = (y_plus[0] - y_minus[0]) / (2.0 * step)
    dy_dv = (y_plus[1] - y_minus[1]) / (2.0 * step)
    # J * C * J^T for J = [[dx_du, dx_dv], [dy_du, dy_dv]].
    covariance_plane = Covariance2D(
        dx_du * dx_du * covariance_px2.xx
        + 2.0 * dx_du * dx_dv * covariance_px2.xy
        + dx_dv * dx_dv * covariance_px2.yy,
        dx_du * dy_du * covariance_px2.xx
        + (dx_du * dy_dv + dx_dv * dy_du) * covariance_px2.xy
        + dx_dv * dy_dv * covariance_px2.yy,
        dy_du * dy_du * covariance_px2.xx
        + 2.0 * dy_du * dy_dv * covariance_px2.xy
        + dy_dv * dy_dv * covariance_px2.yy,
    )
    return covariance_plane


def _solve_linear(matrix, vector):
    size = len(vector)
    augmented = [
        [float(matrix[row][column]) for column in range(size)]
        + [float(vector[row])]
        for row in range(size)
    ]
    for column in range(size):
        pivot = max(range(column, size), key=lambda row: abs(augmented[row][column]))
        if abs(augmented[pivot][column]) < 1e-14:
            raise ValueError("point correspondences do not constrain a homography")
        augmented[column], augmented[pivot] = augmented[pivot], augmented[column]
        divisor = augmented[column][column]
        augmented[column] = [value / divisor for value in augmented[column]]
        for row in range(size):
            if row == column:
                continue
            factor = augmented[row][column]
            if factor:
                augmented[row] = [
                    value - factor * pivot_value
                    for value, pivot_value in zip(
                        augmented[row], augmented[column]
                    )
                ]
    return tuple(augmented[row][-1] for row in range(size))


__all__ = [
    "CAMERA_MODEL_SCHEMA",
    "CameraCalibrationResult",
    "CameraIntrinsics",
    "apply_homography",
    "calibrate_camera_from_checkerboards",
    "distort_pixel",
    "fit_planar_homography",
    "invert_homography",
    "normalized_ray",
    "pixel_to_plane",
    "propagate_pixel_covariance_to_plane",
    "project_plane_point",
    "undistort_pixel",
]
