"""The tool shell: dashboard navigation, layout, scale, and failure isolation."""

import importlib.util
import json
import math
import os
import shutil
import sys
import tempfile
import unittest
import xml.etree.ElementTree as ET
from pathlib import Path


os.environ.setdefault("QT_QPA_PLATFORM", "offscreen")
sys.path.insert(0, str(Path(__file__).resolve().parents[1]))

try:
    from PySide6.QtWidgets import QApplication

    HAVE_QT = True
except Exception:  # pragma: no cover - the app needs Qt, the core does not
    HAVE_QT = False


def _load_app_module():
    path = Path(__file__).resolve().parents[1] / "qt_svg_to_gcode.pyw"
    spec = importlib.util.spec_from_file_location("qt_svg_to_gcode_app", path)
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


EXPECTED_TOOLS = [
    "Flow Field",
    "Line Draw",
    "CMYK",
    "3D Wireframe",
    "Harmonograph",
    "Snowflake",
    "Truchet",
    "Text",
    "Substitution",
    "Postcard",
    "SquiggleCam",
    "Pixel Art",
    "Wobble",
    "Plotterfun",
    "Voronoi",
    "Path Prep",
    "Layers",
    "Stipple / TSP",
    "Reaction-Diffusion",
    "Vector Trace",
]


@unittest.skipUnless(HAVE_QT, "PySide6 is not installed")
class ToolShellTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.app = QApplication.instance() or QApplication([])
        cls.module = _load_app_module()

    def test_convert_is_the_default_tool(self):
        window = self.module.MainWindow()
        self.addCleanup(window.close)
        self.assertIs(window.stack.currentWidget(), window.convert_root)
        self.assertEqual(window.current_tool, "Convert")
        self.assertTrue(window.tool_actions["Convert"].isChecked())
        self.assertIs(window.stack.widget(0), window.dashboard)

    def test_preview_requests_multisampled_triangle_antialiasing(self):
        previous = self.module.QSurfaceFormat.defaultFormat()
        self.addCleanup(
            self.module.QSurfaceFormat.setDefaultFormat,
            previous,
        )
        preview_format = self.module.configure_preview_gl_format()
        self.assertGreaterEqual(preview_format.samples(), 4)
        self.assertEqual(
            self.module.GLPreview.GL_MULTISAMPLE,
            0x809D,
        )
        self.assertEqual(
            self.module.GLPreview.GL_TRIANGLES,
            0x0004,
        )

    def test_ink_preview_mesh_does_not_bridge_distinct_contours(self):
        points, colors = self.module.ink_ribbon_vertices(
            [
                ([(0.0, 0.0), (1.0, 0.0)], "c"),
                ([(10.0, 0.0), (11.0, 0.0)], "m"),
            ],
            half_width=0.1,
        )
        # One two-triangle segment per contour, with no transparent bridge.
        self.assertEqual(len(points) // 2, 12)
        self.assertEqual(len(colors) // 4, 12)
        self.assertTrue(
            all(
                0.0 <= points[index] <= 1.0 or 10.0 <= points[index] <= 11.0
                for index in range(0, len(points), 2)
            )
        )

    def test_ink_preview_mesh_shares_a_miter_at_line_joins(self):
        points, _colors = self.module.ink_ribbon_vertices(
            [([(0.0, 0.0), (1.0, 0.0), (1.0, 1.0)], "k")],
            half_width=0.1,
        )
        vertices = list(zip(points[0::2], points[1::2]))
        outer_join = [
            vertex
            for vertex in vertices
            if math.isclose(vertex[0], 0.9, abs_tol=1e-6)
            and math.isclose(vertex[1], 0.1, abs_tol=1e-6)
        ]
        inner_join = [
            vertex
            for vertex in vertices
            if math.isclose(vertex[0], 1.1, abs_tol=1e-6)
            and math.isclose(vertex[1], -0.1, abs_tol=1e-6)
        ]
        # Adjacent segment triangles reuse the same miter edge. Drawing
        # butt-ended segments instead creates the repeating notch on curves.
        self.assertGreaterEqual(len(outer_join), 2)
        self.assertGreaterEqual(len(inner_join), 2)

    def test_artwork_reimport_restores_saved_placement(self):
        with tempfile.TemporaryDirectory(prefix="theta-layout-") as folder:
            artwork = Path(folder) / "art.png"
            artwork.write_bytes(b"")
            window = self.module.MainWindow()
            window.svg_path.setText(str(artwork))
            window.fields["artwork_offset_x_mm"].setText("19.81")
            window.fields["artwork_offset_y_mm"].setText("-29.65")
            cmyk = next(
                widget
                for title, widget, _group, _description in window.generator_tools
                if title == "CMYK"
            )
            cmyk.style.setCurrentIndex(cmyk.style.findData("waves_zero"))
            cmyk.pitch.setValue(0.50)
            cmyk.pen_width.setValue(0.80)
            cmyk.path_tolerance.setValue(0.05)
            cmyk.saturation.setValue(35.0)
            cmyk.contrast.setValue(100.0)
            cmyk.brightness.setValue(100.0)
            cmyk.sharpen_amount.setValue(125.0)
            cmyk.sharpen_radius.setValue(2.5)
            cmyk.gamma.setValue(0.95)
            cmyk.gcr.setValue(99.0)
            cmyk.seed.setValue(2)
            cmyk.theta_mode.set_value("fixed")
            cmyk.contour_order.setCurrentIndex(
                cmyk.contour_order.findData("rows_ascending")
            )
            expected_recipe = cmyk.artwork_layout_state()
            window.save_artwork_layout()
            layout_path = self.module.artwork_layout_path(str(artwork))
            self.assertTrue(Path(layout_path).is_file())
            layout = json.loads(Path(layout_path).read_text(encoding="utf-8"))
            self.assertEqual(layout["kind"], "theta-artwork-layout")
            self.assertEqual(layout["version"], 2)
            self.assertAlmostEqual(layout["artwork_offset_x_mm"], 19.81)
            self.assertAlmostEqual(layout["artwork_offset_y_mm"], -29.65)
            recipe = layout["generator_tabs"]["cmyk"]
            self.assertEqual(recipe["kind"], "cmyk-recipe")
            self.assertEqual(recipe["screen"]["style"], "waves_zero")
            self.assertEqual(recipe["screen"]["contour_order"], "rows_ascending")

            reopened = self.module.MainWindow()
            reopened.svg_path.setText(str(artwork))
            self.assertTrue(reopened.restore_artwork_layout(str(artwork)))
            self.assertEqual(
                reopened.fields["artwork_offset_x_mm"].text(), "19.81"
            )
            self.assertEqual(
                reopened.fields["artwork_offset_y_mm"].text(), "-29.65"
            )
            self.assertEqual(reopened.gl_preview.placement, (19.81, -29.65))
            reopened_cmyk = next(
                widget
                for title, widget, _group, _description in reopened.generator_tools
                if title == "CMYK"
            )
            self.assertEqual(reopened_cmyk.style.currentData(), "waves_zero")
            self.assertAlmostEqual(reopened_cmyk.pitch.value(), 0.50)
            self.assertAlmostEqual(reopened_cmyk.pen_width.value(), 0.80)
            self.assertAlmostEqual(reopened_cmyk.path_tolerance.value(), 0.05)
            self.assertAlmostEqual(reopened_cmyk.saturation.value(), 35.0)
            self.assertAlmostEqual(reopened_cmyk.gamma.value(), 0.95)
            self.assertAlmostEqual(reopened_cmyk.gcr.value(), 99.0)
            self.assertEqual(reopened_cmyk.theta_mode.value(), "fixed")
            self.assertEqual(
                reopened_cmyk.contour_order.currentData(),
                "rows_ascending",
            )
            self.assertEqual(
                reopened_cmyk.artwork_layout_state(),
                expected_recipe,
            )
            reopened.close()
            window.close()

    def test_version_one_layout_still_restores_placement(self):
        with tempfile.TemporaryDirectory(prefix="theta-layout-v1-") as folder:
            artwork = Path(folder) / "art.png"
            artwork.write_bytes(b"")
            Path(self.module.artwork_layout_path(str(artwork))).write_text(
                json.dumps(
                    {
                        "kind": "theta-artwork-layout",
                        "version": 1,
                        "artwork_offset_x_mm": 3.25,
                        "artwork_offset_y_mm": -4.5,
                    }
                ),
                encoding="utf-8",
            )
            window = self.module.MainWindow()
            window.svg_path.setText(str(artwork))
            self.assertTrue(window.restore_artwork_layout(str(artwork)))
            self.assertEqual(
                window.fields["artwork_offset_x_mm"].text(),
                "3.25",
            )
            self.assertEqual(
                window.fields["artwork_offset_y_mm"].text(),
                "-4.5",
            )
            window.close()

    def test_new_artwork_without_a_layout_is_centered(self):
        with tempfile.TemporaryDirectory(prefix="theta-layout-new-") as folder:
            artwork = Path(folder) / "new.png"
            artwork.write_bytes(b"")
            window = self.module.MainWindow()
            self.addCleanup(window.close)
            window.fields["artwork_offset_x_mm"].setText("19.81")
            window.fields["artwork_offset_y_mm"].setText("-29.65")
            window.gl_preview.set_placement((19.81, -29.65))

            self.assertFalse(window.restore_artwork_layout(str(artwork)))
            self.assertEqual(
                window.fields["artwork_offset_x_mm"].text(),
                "0",
            )
            self.assertEqual(
                window.fields["artwork_offset_y_mm"].text(),
                "0",
            )
            self.assertEqual(window.gl_preview.placement, (0.0, 0.0))

    def test_cmyk_save_image_defaults_button_persists_the_exact_recipe(self):
        with tempfile.TemporaryDirectory(prefix="theta-layout-cmyk-") as folder:
            artwork = Path(folder) / "portrait.png"
            artwork.write_bytes(b"")
            window = self.module.MainWindow()
            self.addCleanup(window.close)
            window.svg_path.setText(str(artwork))
            window.show_tool("CMYK")
            tab = window.stack.currentWidget()
            tab._refresh_artwork()

            tab.auto_levels.setChecked(True)
            tab.saturation.setValue(100)
            tab.contrast.setValue(120)
            tab.brightness.setValue(130)
            tab.sharpen.setChecked(True)
            tab.sharpen_amount.setValue(100)
            tab.sharpen_radius.setValue(1.5)
            tab.gamma.setValue(1.65)
            tab.gcr.setValue(65)
            tab.resolution.setValue(10050)
            tab.weight_c.setValue(100)
            tab.weight_m.setValue(70)
            tab.weight_y.setValue(70)
            tab.weight_k.setValue(135)
            tab.style.setCurrentIndex(tab.style.findData("waves_zero"))
            tab.leave_white_empty.setChecked(False)
            tab.pitch.setValue(1.1)
            tab.preserve_wave_pitch.setChecked(True)
            tab.vary_wave_frequency.setChecked(True)
            tab.wave_row_density.setValue(175)
            tab.dot_size.setValue(100)
            tab.solid_dots.setChecked(False)
            tab.levels.setValue(8)
            tab.overdraw.setValue(1)
            tab.pen_width.setValue(0.90)
            tab.path_tolerance.setValue(0.15)
            tab.max_marks.setValue(40000)
            tab.seed.setValue(7)
            tab.theta_mode.set_value("optimized")
            tab.contour_order.setCurrentIndex(
                tab.contour_order.findData("rows_ascending")
            )
            tab.center_hold.setValue(60)
            tab.offset_spins["y"][1].setValue(-0.04)
            tab.offset_spins["k"][1].setValue(-0.01)
            tab.page_w.setValue(200)
            tab.page_h.setValue(200)
            tab.margin.setValue(6)
            tab.scale_pct.setValue(110)
            tab.registration_marks.setChecked(False)

            tab.save_image_defaults_button.click()

            layout_path = Path(
                self.module.artwork_layout_path(str(artwork))
            )
            self.assertTrue(layout_path.is_file())
            layout = json.loads(layout_path.read_text(encoding="utf-8"))
            recipe = layout["generator_tabs"]["cmyk"]
            self.assertEqual(recipe["screen"]["style"], "waves_zero")
            self.assertFalse(recipe["screen"]["leave_white_empty"])
            self.assertAlmostEqual(recipe["screen"]["dot_pitch_mm"], 1.1)
            self.assertAlmostEqual(
                recipe["screen"]["wave_row_density_pct"],
                175.0,
            )
            self.assertEqual(recipe["image_options"]["resolution_px"], 10050)
            self.assertAlmostEqual(
                recipe["image_options"]["weights_pct"]["k"],
                135.0,
            )
            self.assertAlmostEqual(recipe["page"]["artwork_scale_pct"], 110.0)
            self.assertAlmostEqual(recipe["pen_offsets_mm"]["y"][1], -0.04)
            self.assertIn("Saved CMYK defaults", tab.status.text())

            tab.contrast.setValue(200)
            tab.page_w.setValue(80)
            self.assertTrue(window.restore_artwork_layout(str(artwork)))
            self.assertAlmostEqual(tab.contrast.value(), 120.0)
            self.assertAlmostEqual(tab.page_w.value(), 200.0)
            self.assertAlmostEqual(tab.offset_spins["y"][1].value(), -0.04)

    def test_menu_bar_has_the_standard_menus(self):
        window = self.module.MainWindow()
        self.addCleanup(window.close)
        titles = [
            action.text().replace("&", "")
            for action in window.menuBar().actions()
        ]
        self.assertEqual(titles, ["File", "Tools", "View", "Help"])

    def test_dashboard_tool_order(self):
        window = self.module.MainWindow()
        self.addCleanup(window.close)
        titles = [title for title, _widget, _group, _desc in window.generator_tools]
        self.assertEqual(titles, EXPECTED_TOOLS)
        self.assertEqual(window.tool_index["Convert"], window.stack.indexOf(window.convert_root))
        for title in EXPECTED_TOOLS:
            self.assertIn(title, window.tool_index)

    def test_tools_are_grouped_by_input_type(self):
        window = self.module.MainWindow()
        self.addCleanup(window.close)
        groups = {}
        for title, _widget, group, _description in window.generator_tools:
            groups.setdefault(group, []).append(title)
        self.assertEqual(
            groups["Photo-based"],
            [
                "Line Draw",
                "CMYK",
                "SquiggleCam",
                "Pixel Art",
                "Plotterfun",
                "Layers",
                "Stipple / TSP",
                "Vector Trace",
            ],
        )
        self.assertEqual(
            groups["Algorithm only"],
            [
                "Flow Field",
                "3D Wireframe",
                "Harmonograph",
                "Snowflake",
                "Truchet",
                "Text",
                "Substitution",
                "Postcard",
                "Wobble",
                "Voronoi",
                "Path Prep",
                "Reaction-Diffusion",
            ],
        )
        submenus = [
            action.text()
            for action in window.tools_menu.actions()
            if action.menu() is not None
        ]
        self.assertEqual(submenus, ["Photo-based", "Algorithm only"])

    def test_tools_menu_switches_pages(self):
        window = self.module.MainWindow()
        self.addCleanup(window.close)
        window.tool_actions["Flow Field"].trigger()
        self.assertEqual(window.current_tool, "Flow Field")
        self.assertTrue(window.tool_actions["Flow Field"].isChecked())
        flow = dict(
            (title, widget)
            for title, widget, _group, _desc in window.generator_tools
        )["Flow Field"]
        self.assertIs(window.stack.currentWidget(), flow)
        window.all_tools_action.trigger()
        self.assertIs(window.stack.currentWidget(), window.dashboard)
        window.tool_actions["Convert"].trigger()
        self.assertIs(window.stack.currentWidget(), window.convert_root)

    def test_status_bar_shows_the_file_paths(self):
        window = self.module.MainWindow()
        self.addCleanup(window.close)
        window.svg_path.setText("C:/art/example.svg")
        window.gcode_path.setText("C:/art/example.gcode")
        self.assertIn("example.svg", window.file_status.text())
        self.assertIn("example.gcode", window.file_status.text())

    def test_dashboard_requires_a_tool_for_preview(self):
        window = self.module.MainWindow()
        self.addCleanup(window.close)
        window.show_tool("All tools")
        with self.assertRaises(ValueError):
            window.resolve_active_source()

    def test_settings_pane_has_no_dead_strip(self):
        window = self.module.MainWindow()
        self.addCleanup(window.close)
        window.resize(1500, 950)
        window.show()
        self.app.processEvents()
        self.assertLessEqual(
            window.stack.width() - window.sidebar_scroll.width(), 4
        )

    def test_exact_compensated_preview_is_opt_in(self):
        window = self.module.MainWindow()
        self.addCleanup(window.close)
        self.assertFalse(window.exact_compensated_preview.isChecked())
        self.assertFalse(window.settings().exact_compensated_preview)

        window.exact_compensated_preview.setChecked(True)
        self.assertTrue(window.settings().exact_compensated_preview)

    def test_intersection_router_checkbox_reaches_settings(self):
        window = self.module.MainWindow()
        self.addCleanup(window.close)
        self.assertFalse(
            window.route_intersecting_contours.isChecked()
        )
        self.assertFalse(
            window.settings().route_intersecting_contours
        )

        window.route_intersecting_contours.setChecked(True)
        self.assertTrue(
            window.settings().route_intersecting_contours
        )

    def test_shared_cancel_targets_generator_background_planning(self):
        class PlanningTab:
            def __init__(self):
                self.cancelled = 0

            def analysis_running(self):
                return True

            def cancel_analysis(self):
                self.cancelled += 1

        window = self.module.MainWindow()
        self.addCleanup(window.close)
        tab = PlanningTab()
        window.generator_planning_changed(tab, True)

        self.assertTrue(window.cancel_preview_button.isEnabled())
        self.assertEqual(window.cancel_preview_button.text(), "Cancel planning")
        window.cancel_preview_button.click()
        self.assertEqual(tab.cancelled, 1)

        window.generator_planning_changed(tab, False)
        self.assertFalse(window.cancel_preview_button.isEnabled())
        self.assertEqual(window.cancel_preview_button.text(), "Cancel")

    def test_generator_controls_fill_the_settings_pane(self):
        window = self.module.MainWindow()
        self.addCleanup(window.close)
        window.resize(630, 1000)
        window.show()
        window.show_tool("Flow Field")
        self.app.processEvents()
        tab = window.stack.currentWidget()
        self.assertGreaterEqual(tab.width(), 280)
        # The 6 px margins on each side are the only width the controls leave.
        self.assertLessEqual(tab.width() - tab.controls_scroll.width(), 16)
        self.assertGreaterEqual(
            tab.status.y(), tab.controls_scroll.y() + tab.controls_scroll.height()
        )

    def test_every_generator_tool_has_an_artwork_scale(self):
        window = self.module.MainWindow()
        self.addCleanup(window.close)
        for title, page, _group, _desc in window.generator_tools:
            if title in ("Plotterfun", "Layers"):
                # Plotterfun's controls live inside the embedded page; Layers
                # preserves the source SVG's own dimensions.
                continue
            self.assertTrue(hasattr(page, "scale_pct"), title)
            # CMYK ships the owner's tuned rectilinear default (WSW-...-025);
            # every other tool starts at 1:1.
            expected = 280 if title == "CMYK" else 100
            self.assertEqual(page.scale_pct.value(), expected, title)
            self.assertEqual(page.scale_pct.maximum(), 1000, title)

    def test_every_tool_builds_with_shipped_defaults(self):
        from PIL import Image

        window = self.module.MainWindow()
        self.addCleanup(window.close)
        folder = tempfile.mkdtemp(prefix="tool-defaults-")
        self.addCleanup(shutil.rmtree, folder, ignore_errors=True)
        image_path = str(Path(folder) / "art.png")
        image = Image.new("RGB", (64, 64), (255, 255, 255))
        for x in range(16, 48):
            for y in range(16, 48):
                image.putpixel((x, y), (0, 0, 0))
        image.save(image_path)
        window.svg_path.setText(image_path)
        svg_path = str(Path(folder) / "art.svg")
        Path(svg_path).write_text(
            '<svg xmlns="http://www.w3.org/2000/svg" width="64" height="64" '
            'viewBox="0 0 64 64"><path d="M8,8 L56,56" stroke="#000000" '
            'fill="none"/></svg>',
            encoding="utf-8",
        )
        window.contours = [
            [(10.0, 10.0), (70.0, 10.0), (70.0, 70.0), (10.0, 70.0), (10.0, 10.0)]
        ]
        for title, page, _group, _desc in window.generator_tools:
            if title == "Plotterfun":
                # Embedded web app; verified by its own vendor/fallback tests.
                continue
            if title == "Reaction-Diffusion":
                page.grid.setValue(48)
                page.steps.setValue(300)
            window.svg_path.setText(svg_path if title == "Layers" else image_path)
            window.show_tool(title)
            # Keep the suite quick; the recommended-settings table documents
            # the full 200 x 200 mm pages.
            for attribute in ("page_w", "page_h"):
                widget = getattr(page, attribute, None)
                if widget is not None:
                    widget.setValue(80)
            try:
                path = page.build_svg()
            except Exception as exc:  # noqa: BLE001 - report which tool failed
                self.fail(f"{title} shipped defaults failed: {exc}")
            ET.parse(path)

    def test_generator_sources_plot_at_manual_1to1(self):
        window = self.module.MainWindow()
        self.addCleanup(window.close)
        window.show_tool("Flow Field")
        flow = window.stack.currentWidget()
        generator_settings = window.settings_for_source(flow)
        self.assertEqual(generator_settings.fit_mode, "manual")
        self.assertEqual(generator_settings.scale, 1.0)
        convert_settings = window.settings_for_source(window.convert_root)
        self.assertEqual(convert_settings.fit_mode, window.settings().fit_mode)

    def test_cmyk_honors_the_global_bed_fit(self):
        window = self.module.MainWindow()
        self.addCleanup(window.close)
        window.show_tool("CMYK")
        tab = window.stack.currentWidget()

        settings = window.settings_for_source(tab)
        self.assertEqual(settings.fit_mode, "fill")
        self.assertEqual(settings.scale, 1.0)

        fit = window.fields["fit_mode"]
        fit.setCurrentIndex(fit.findData("inside"))
        settings = window.settings_for_source(tab)
        self.assertEqual(settings.fit_mode, "inside")
        self.assertEqual(settings.scale, 1.0)
        outlines = window.fit_frame_contours(settings)
        fitted = window.fitted_settings(settings, outlines)
        scaled = self.module.converter.apply_geometry_settings(
            outlines, fitted
        )
        self.assertLessEqual(
            self.module.converter.artwork_radius(scaled),
            settings.machine_reach_radius_mm + 1e-6,
        )

        fit.setCurrentIndex(fit.findData("manual"))
        settings = window.settings_for_source(tab)
        self.assertEqual(settings.fit_mode, "manual")
        self.assertEqual(settings.scale, 1.0)

    def test_cmyk_bed_fit_uses_a_stable_page_frame(self):
        window = self.module.MainWindow()
        self.addCleanup(window.close)
        window.show_tool("CMYK")
        tab = window.stack.currentWidget()

        tab.scale_pct.setValue(100)
        plain = window.settings_for_source(tab)
        plain_fit = window.fitted_settings(plain, [])
        plain_frame = window.fit_frame_contours(plain_fit)
        plain_center = plain_fit.frame_center_mm

        tab.scale_pct.setValue(280)
        scaled = window.settings_for_source(tab)
        scaled_fit = window.fitted_settings(scaled, [])
        scaled_frame = window.fit_frame_contours(scaled_fit)
        scaled_center = scaled_fit.frame_center_mm

        # Bed fit sizes the page, not the already-scaled content. The local
        # scale therefore remains a real composition control instead of being
        # cancelled by a second normalization pass.
        self.assertAlmostEqual(scaled_fit.scale, plain_fit.scale, places=9)
        self.assertEqual(scaled_fit.fit_frame_mm, plain_fit.fit_frame_mm)
        self.assertEqual(scaled_center, plain_center)
        self.assertEqual(scaled_frame, plain_frame)
        self.assertEqual(
            self.module.converter.artwork_span(scaled_frame),
            self.module.converter.artwork_span(plain_frame),
        )
        x0, y0, x1, y1 = plain_fit.fit_frame_mm
        self.assertAlmostEqual(
            plain_center[0],
            (x0 + x1) / 2.0 * plain_fit.scale,
            places=9,
        )
        self.assertAlmostEqual(
            plain_center[1],
            (y0 + y1) / 2.0 * plain_fit.scale,
            places=9,
        )

    def test_cmyk_artwork_scale_changes_fitted_layer_span(self):
        from PIL import Image

        with tempfile.TemporaryDirectory(prefix="cmyk-fit-scale-") as folder:
            image_path = Path(folder) / "image.png"
            image = Image.new("RGB", (64, 64), "white")
            for x in range(16, 48):
                for y in range(16, 48):
                    image.putpixel((x, y), (0, 0, 0))
            image.save(image_path)

            window = self.module.MainWindow()
            self.addCleanup(window.close)
            window.svg_path.setText(str(image_path))
            window.show_tool("CMYK")
            tab = window.stack.currentWidget()
            tab.page_w.setValue(60)
            tab.page_h.setValue(60)
            tab.margin.setValue(4)
            tab.pitch.setValue(4)
            tab.resolution.setValue(128)
            tab.max_marks.setValue(400)
            tab.style.setCurrentIndex(tab.style.findData("lines"))
            window.pending_source_tab = tab

            def fitted_span(local_scale):
                tab.scale_pct.setValue(local_scale)
                tab._ensure_layers()
                settings = window.settings_for_source(tab)
                fitted = window.fitted_settings(settings, [])
                spans = []
                for channel in self.module.converter.CHANNELS:
                    contours = self.module.converter.read_svg(
                        tab._layer_files[channel],
                        fitted,
                    )
                    contours = [
                        contour
                        for contour in contours
                        if getattr(
                            contour,
                            "registration_mark_id",
                            None,
                        )
                        is None
                    ]
                    spans.append(
                        max(self.module.converter.artwork_span(contours))
                    )
                return max(spans), fitted

            plain_span, plain = fitted_span(100)
            scaled_span, scaled = fitted_span(280)

        self.assertAlmostEqual(scaled.scale, plain.scale, places=9)
        self.assertGreater(scaled_span, 2.5 * plain_span)

    def test_cmyk_fit_inside_contains_the_matched_wave_page(self):
        from PIL import Image

        with tempfile.TemporaryDirectory(prefix="cmyk-fit-inside-") as folder:
            image_path = Path(folder) / "image.png"
            image = Image.new("RGB", (64, 64), "white")
            for x in range(16, 48):
                for y in range(16, 48):
                    image.putpixel((x, y), (0, 0, 0))
            image.save(image_path)

            window = self.module.MainWindow()
            self.addCleanup(window.close)
            window.svg_path.setText(str(image_path))
            window.show_tool("CMYK")
            tab = window.stack.currentWidget()
            tab.page_w.setValue(200)
            tab.page_h.setValue(200)
            tab.margin.setValue(6)
            tab.scale_pct.setValue(80)
            tab.pen_width.setValue(0.9)
            tab.style.setCurrentIndex(tab.style.findData("waves_zero"))
            tab.resolution.setValue(128)
            tab.max_marks.setValue(400)
            tab.match_pen_pitch()
            fit = window.fields["fit_mode"]
            fit.setCurrentIndex(fit.findData("inside"))
            tab._ensure_layers()

            settings = window.settings_for_source(tab)
            fitted = window.fitted_settings(settings, [])
            radii = [
                self.module.converter.artwork_radius(
                    self.module.converter.read_svg(
                        tab._layer_files[channel],
                        fitted,
                    )
                )
                for channel in self.module.converter.CHANNELS
            ]

        self.assertLessEqual(
            max(radii),
            fitted.machine_reach_radius_mm + 1e-6,
        )

    def test_explicit_generator_fit_survives_the_source_handoff(self):
        window = self.module.MainWindow()
        self.addCleanup(window.close)
        window.show_tool("Flow Field")
        flow = window.stack.currentWidget()
        window.contours = [
            [
                (-200.0, -200.0),
                (200.0, -200.0),
                (200.0, 200.0),
                (-200.0, 200.0),
                (-200.0, -200.0),
            ]
        ]
        window.raw_contours = None
        window.fields["scale"].setText("1")
        window.fields["machine_reach_radius_mm"].setText("180")

        window.fit_inside()
        settings = window.settings_for_source(flow)
        self.assertEqual(settings.fit_mode, "inside")
        self.assertLess(settings.scale, 1.0)

        window.show_tool("Voronoi")
        other = window.stack.currentWidget()
        other_settings = window.settings_for_source(other)
        self.assertEqual(other_settings.fit_mode, "manual")
        self.assertEqual(other_settings.scale, 1.0)

        window.show_tool("Flow Field")
        window.fields["fit_mode"].setCurrentIndex(
            window.fields["fit_mode"].findData("manual")
        )
        manual = window.settings_for_source(flow)
        self.assertEqual(manual.fit_mode, "manual")
        self.assertEqual(manual.scale, 1.0)

    def test_self_screened_tools_stop_the_fill_pass(self):
        window = self.module.MainWindow()
        self.addCleanup(window.close)
        window.show_tool("CMYK")
        tab = window.stack.currentWidget()
        self.assertTrue(getattr(tab, "SELF_SCREENED", False))
        settings = window.settings_for_source(tab)
        self.assertEqual(settings.hatch_spacing_mm, 0.0)
        # The Convert tab keeps its own fill setting untouched.
        window.fields["hatch_spacing_mm"].setText("3")
        self.assertGreater(window.settings_for_source(window.convert_root).hatch_spacing_mm, 0.0)

    def test_export_program_set_writes_one_file_per_entry(self):
        window = self.module.MainWindow()
        self.addCleanup(window.close)
        folder = tempfile.mkdtemp(prefix="export-set-")
        self.addCleanup(shutil.rmtree, folder, ignore_errors=True)
        base = str(Path(folder) / "art-cmyk.gcode")
        written = window.export_program_set(
            [("cyan", "G1 X0\n"), ("black", "G1 X1\n")], base_path=base
        )
        self.assertEqual(
            [Path(path).name for path in written],
            ["art-cmyk-cyan.gcode", "art-cmyk-black.gcode"],
        )
        self.assertEqual(Path(written[0]).read_text(encoding="utf-8"), "G1 X0\n")

    def test_ink_vertex_colors_follow_contour_tags(self):
        import converter_core as converter

        undrawn = self.module.ink_color_floats(
            converter.CHANNEL_COLORS["c"], undrawn_mix=0.55
        )
        full = self.module.ink_color_floats(converter.CHANNEL_COLORS["c"])
        contours = converter.tag_ink([[(0.0, 0.0), (1.0, 0.0)]], "c")
        moves = [
            {
                "type": "draw",
                "strategy": "x_theta",
                "contour": 0,
                "bed_start": (0.0, 0.0),
                "bed_end": (1.0, 0.0),
            }
        ]
        artwork_colors, drawn_colors = self.module.ink_vertex_colors(contours, moves)
        self.assertEqual(len(artwork_colors), 8)  # 2 vertices x RGBA
        self.assertEqual(len(drawn_colors), 8)
        self.assertEqual(artwork_colors[:4], list(undrawn))
        self.assertEqual(drawn_colors[:4], list(full))
        self.assertNotEqual(artwork_colors[:4], drawn_colors[:4])
        # Hidden inks keep their vertices but drop to zero alpha.
        artwork_hidden, drawn_hidden = self.module.ink_vertex_colors(
            contours, moves, visible_inks=set()
        )
        self.assertEqual(artwork_hidden[3], 0.0)
        self.assertEqual(drawn_hidden[3], 0.0)
        # Untagged artwork keeps the single-colour preview.
        self.assertEqual(
            self.module.ink_vertex_colors([[(0.0, 0.0), (1.0, 0.0)]], moves),
            (None, None),
        )

    def test_gl_preview_filters_layers_live(self):
        import converter_core as converter

        window = self.module.MainWindow()
        self.addCleanup(window.close)
        contours = converter.tag_ink([[(0.0, 0.0), (1.0, 0.0)]], "c") + (
            converter.tag_ink([[(0.0, 1.0), (1.0, 1.0)]], "k")
        )
        moves = [
            {
                "type": "draw",
                "strategy": "x_theta",
                "contour": index,
                "bed_start": (0.0, float(index)),
                "bed_end": (1.0, float(index)),
                "duration_ms": 100.0,
            }
            for index in range(2)
        ]
        window.gl_preview.set_preview(
            contours,
            moves,
            converter.Settings(),
            center=(0.0, 0.0),
            visible_inks={"c", "k"},
        )
        colors = window.gl_preview.vertex_arrays["artwork_color"]
        self.assertEqual(colors[3], 1.0)
        self.assertEqual(colors[11], 1.0)
        window.gl_preview.set_visible_inks({"c"})
        colors = window.gl_preview.vertex_arrays["artwork_color"]
        self.assertEqual(colors[3], 1.0)
        self.assertEqual(colors[11], 0.0)
        drawn = window.gl_preview.vertex_arrays["drawn_path_color"]
        self.assertEqual(drawn[3], 1.0)   # cyan move kept
        self.assertEqual(drawn[11], 0.0)  # black move hidden
        window.gl_preview.set_visible_inks(None)
        self.assertEqual(window.gl_preview.vertex_arrays["artwork_color"][11], 1.0)

    def test_update_preview_visibility_uses_the_previewed_tab(self):
        import converter_core as converter

        window = self.module.MainWindow()
        self.addCleanup(window.close)
        window.gl_preview.set_preview(
            converter.tag_ink([[(0.0, 0.0), (1.0, 0.0)]], "c"),
            [],
            converter.Settings(),
            center=(0.0, 0.0),
        )

        class _Tab:
            def preview_visible_inks(self):
                return ["m"]

        window.preview_tab = _Tab()
        window.update_preview_visibility()
        self.assertEqual(window.gl_preview.visible_inks, {"m"})

    def test_ink_vertex_colors_accept_measured_colors(self):
        import converter_core as converter

        contours = converter.tag_ink([[(0.0, 0.0), (1.0, 0.0)]], "c")
        colors, _drawn = self.module.ink_vertex_colors(
            contours, [], undrawn_mix=0.0, ink_colors={"c": (0.5, 0.75, 0.9)}
        )
        self.assertEqual(colors[:4], [0.5, 0.75, 0.9, 1.0])

    def test_load_ink_profile_applies_to_the_simulation(self):
        import converter_core as converter
        import json as json_module

        window = self.module.MainWindow()
        self.addCleanup(window.close)
        folder = tempfile.mkdtemp(prefix="ink-profile-")
        self.addCleanup(shutil.rmtree, folder, ignore_errors=True)
        path = str(Path(folder) / "art-profile.json")
        with open(path, "w", encoding="utf-8") as handle:
            json_module.dump(
                {
                    "kind": "cmyk-ink-profile",
                    "inks": {
                        "c": [0.6, 0.9, 0.95],
                        "m": [0.9, 0.7, 0.9],
                        "y": [0.95, 0.9, 0.4],
                        "k": [0.3, 0.3, 0.32],
                    },
                },
                handle,
            )
        window.load_ink_profile(path)
        self.assertEqual(
            window.gl_preview.sim_ink_colors["c"], (0.6, 0.9, 0.95)
        )
        cmyk_tab = next(
            widget
            for title, widget, _group, _description
            in window.generator_tools
            if title == "CMYK"
        )
        self.assertEqual(
            cmyk_tab._ink_transmittances["c"],
            (0.6, 0.9, 0.95),
        )
        window.gl_preview.set_preview(
            converter.tag_ink([[(0.0, 0.0), (1.0, 0.0)]], "c"),
            [],
            converter.Settings(),
            center=(0.0, 0.0),
        )
        stored = list(
            window.gl_preview.vertex_arrays["artwork_solid_color"][:4]
        )
        for got, want in zip(stored, [0.6, 0.9, 0.95, 1.0]):
            self.assertAlmostEqual(got, want, places=5)

    def test_ink_profile_button_picks_a_file_instead_of_crashing(self):
        import json as json_module

        window = self.module.MainWindow()
        self.addCleanup(window.close)
        folder = tempfile.mkdtemp(prefix="ink-profile-button-")
        self.addCleanup(shutil.rmtree, folder, ignore_errors=True)
        path = str(Path(folder) / "button-profile.json")
        with open(path, "w", encoding="utf-8") as handle:
            json_module.dump(
                {
                    "kind": "cmyk-ink-profile",
                    "inks": {"c": [0.6, 0.9, 0.95]},
                },
                handle,
            )

        class FakeDialog:
            @staticmethod
            def getOpenFileName(*_args, **_kwargs):
                return (path, "")

        original = self.module.QFileDialog
        self.module.QFileDialog = FakeDialog
        self.addCleanup(setattr, self.module, "QFileDialog", original)

        # clicked() hands the slot checked=False; taking that flag as a path
        # used to open file descriptor 0 and kill the whole app.
        window.ink_profile_button.click()
        self.assertEqual(
            window.gl_preview.sim_ink_colors["c"], (0.6, 0.9, 0.95)
        )
        with self.assertRaises(TypeError):
            window.load_ink_profile(False)

    def test_ink_simulation_fades_strokes_thinner_than_a_pixel(self):
        import converter_core as converter

        window = self.module.MainWindow()
        self.addCleanup(window.close)
        preview = window.gl_preview
        preview.resize(400, 400)
        settings = converter.Settings()
        settings.pen_diameter_mm = 0.3
        contours = converter.tag_ink([[(0.0, 0.0), (400.0, 0.0)]], "c")
        preview.set_preview(contours, [], settings, center=(200.0, 0.0))
        # 400 mm of artwork across a 400 px view: the 0.30 mm pen covers a
        # fraction of a pixel, so one simulated stroke lays down that fraction
        # of the ink instead of a whole pixel of solid colour.
        bounds = preview.adjusted_bounds()
        px_per_mm = preview.width() / (bounds[2] - bounds[0])
        strength = preview.sim_ink_strength()
        self.assertAlmostEqual(
            strength, round(0.3 * px_per_mm * 64.0) / 64.0, places=3
        )
        self.assertLess(strength, 0.5)
        preview.set_sim_ink_colors({"c": (0.0, 0.651, 0.839)})
        stored = list(preview.vertex_arrays["artwork_solid_color"][:4])
        self.assertAlmostEqual(stored[0], 1.0 - strength, places=2)
        self.assertAlmostEqual(stored[3], 1.0, places=2)
        # Zoomed in past three pixels per pen the stroke is full strength.
        preview.resize(2400, 2400)
        self.assertEqual(preview.sim_ink_strength(), 1.0)

    def test_ink_engage_summary_counts_m3s_per_ink(self):
        import converter_core as converter

        window = self.module.MainWindow()
        self.addCleanup(window.close)
        contours = converter.tag_ink([[(0.0, 0.0), (1.0, 0.0)]], "c") + (
            converter.tag_ink([[(0.0, 1.0), (1.0, 1.0)]], "k")
        )
        moves = [
            {"type": "pen_down", "contour": 0},
            {"type": "draw", "contour": 0},
            {"type": "pen_up", "contour": 0},
            {"type": "travel", "contour": 1},
            {"type": "pen_down", "contour": 1},
            {"type": "draw", "contour": 1},
            {"type": "pen_up", "contour": 1},
            {"type": "pen_down", "contour": 1},
            {"type": "draw", "contour": 1},
        ]
        summary = window.ink_engage_summary(contours, moves)
        self.assertIn("C: 1", summary)
        self.assertIn("M: 0", summary)
        self.assertIn("Y: 0", summary)
        self.assertIn("K: 2", summary)
        # Untagged artwork leaves the preview data area unchanged.
        self.assertEqual(
            window.ink_engage_summary([[(0.0, 0.0), (1.0, 0.0)]], moves), ""
        )

    def test_cmyk_preview_contours_carry_ink_tags(self):
        import converter_core as converter
        from PIL import Image

        window = self.module.MainWindow()
        self.addCleanup(window.close)
        folder = tempfile.mkdtemp(prefix="cmyk-preview-tags-")
        self.addCleanup(shutil.rmtree, folder, ignore_errors=True)
        image_path = str(Path(folder) / "inks.png")
        image = Image.new("RGB", (40, 40), (255, 255, 255))
        for x in range(0, 20):
            for y in range(0, 20):
                image.putpixel((x, y), (0, 255, 255))      # cyan
            for y in range(20, 40):
                image.putpixel((x, y), (255, 0, 255))      # magenta
        for x in range(20, 40):
            for y in range(0, 20):
                image.putpixel((x, y), (255, 255, 0))      # yellow
            for y in range(20, 40):
                image.putpixel((x, y), (0, 0, 0))          # black
        image.save(image_path)
        window.svg_path.setText(image_path)
        window.show_tool("CMYK")
        tab = window.stack.currentWidget()
        tab.page_w.setValue(40)
        tab.page_h.setValue(40)
        tab.margin.setValue(4)
        tab.pitch.setValue(4.0)
        tab.max_marks.setValue(300)
        path, source = window.resolve_active_source()
        self.assertIs(source, tab)
        window.pending_source_tab = tab
        contours = window.load_preview_contours(
            path, window.settings_for_source(tab)
        )
        self.assertEqual(
            {getattr(contour, "ink", None) for contour in contours},
            set(converter.CHANNELS),
        )

    def test_cmyk_preview_keeps_all_registration_crosses_after_auto_fit(self):
        from PIL import Image

        window = self.module.MainWindow()
        self.addCleanup(window.close)
        folder = tempfile.mkdtemp(prefix="cmyk-preview-crosses-")
        self.addCleanup(shutil.rmtree, folder, ignore_errors=True)
        image_path = str(Path(folder) / "blank.png")
        Image.new("RGB", (32, 32), "white").save(image_path)

        window.svg_path.setText(image_path)
        window.show_tool("CMYK")
        tab = window.stack.currentWidget()
        tab.page_w.setValue(60)
        tab.page_h.setValue(60)
        tab.margin.setValue(4)
        tab.pitch.setValue(4.0)
        tab.registration_marks.setChecked(True)
        path, source = window.resolve_active_source()
        window.pending_source_tab = source
        worker = self.module.PreviewWorker(
            window,
            path,
            window.settings_for_source(source),
        )
        finished = []
        failed = []
        worker.finished.connect(finished.append)
        worker.failed.connect(failed.append)

        worker.run()

        self.assertEqual(failed, [])
        self.assertEqual(len(finished), 1)
        contours = finished[0][1]
        marks = {}
        for contour in contours:
            mark_id = getattr(contour, "registration_mark_id", None)
            if mark_id is not None:
                marks.setdefault(getattr(contour, "ink", None), set()).add(
                    mark_id
                )
        self.assertEqual(
            marks,
            {
                channel: {
                    "CORNER-NE",
                    "CORNER-NW",
                    "CORNER-SE",
                    "CORNER-SW",
                }
                for channel in self.module.converter.CHANNELS
            },
        )
        fitted_settings = finished[0][0]
        planning_radius = self.module.converter.planning_envelope(
            fitted_settings
        )["planning_radius_mm"]
        mark_contours = [
            contour
            for contour in contours
            if getattr(contour, "registration_mark_id", None) is not None
        ]
        mark_radius = max(
            math.hypot(x, y)
            for contour in mark_contours
            for x, y in contour
        )
        self.assertLessEqual(mark_radius, planning_radius + 1e-6)
        self.assertGreater(mark_radius, planning_radius * 0.5)
        self.assertTrue(
            all(
                self.module.converter.distance(
                    contour[0],
                    contour[-1],
                )
                >= 1.0
                for contour in mark_contours
            )
        )

    def test_gl_preview_builds_buffers_for_ink_colors(self):
        import converter_core as converter

        window = self.module.MainWindow()
        self.addCleanup(window.close)
        contours = converter.tag_ink([[(0.0, 0.0), (1.0, 0.0)]], "c") + (
            converter.tag_ink([[(0.0, 1.0), (1.0, 1.0)]], "k")
        )
        moves = [
            {
                "type": "draw",
                "strategy": "y_theta",
                "contour": index,
                "bed_start": (0.0, float(index)),
                "bed_end": (1.0, float(index)),
                "duration_ms": 100.0,
            }
            for index in range(2)
        ]
        window.gl_preview.set_preview(
            contours, moves, converter.Settings(), center=(0.0, 0.0)
        )
        self.assertIn("artwork_color", window.gl_preview.vertex_arrays)
        self.assertEqual(window.gl_preview.color_vertex_counts["artwork"], 4)
        self.assertEqual(window.gl_preview.color_vertex_counts["drawn_path"], 4)
        # Untagged artwork keeps the uniform single-colour preview.
        window.gl_preview.set_preview(
            [[(0.0, 0.0), (1.0, 0.0)]], moves[:1], converter.Settings(), center=(0.0, 0.0)
        )
        self.assertNotIn("artwork_color", window.gl_preview.vertex_arrays)

    def test_preview_shaders_compile_when_gl_is_available(self):
        from PySide6.QtGui import QOffscreenSurface, QOpenGLContext
        from PySide6.QtOpenGL import QOpenGLShader, QOpenGLShaderProgram

        context = QOpenGLContext()
        if not context.create():
            self.skipTest("no OpenGL context on this platform")
        surface = QOffscreenSurface()
        surface.create()
        if not context.makeCurrent(surface):
            self.skipTest("offscreen OpenGL surface unavailable")
        program = QOpenGLShaderProgram()
        self.assertTrue(
            program.addShaderFromSourceCode(
                QOpenGLShader.Vertex, self.module.PREVIEW_VERTEX_SHADER
            )
        )
        self.assertTrue(
            program.addShaderFromSourceCode(
                QOpenGLShader.Fragment, self.module.PREVIEW_FRAGMENT_SHADER
            )
        )
        program.bindAttributeLocation("p", 0)
        program.bindAttributeLocation("ink_color", 1)
        self.assertTrue(program.link(), program.log())
        self.assertGreaterEqual(program.uniformLocation("use_vertex_color"), 0)

    def test_preview_finished_hook_runs_for_the_previewed_tab(self):
        window = self.module.MainWindow()
        self.addCleanup(window.close)
        window.show_tool("CMYK")
        tab = window.stack.currentWidget()
        calls = []
        tab.on_preview_finished = lambda: calls.append("planned")
        window.preview_tab = tab
        window.preview_succeeded = True
        window.preview_thread_finished()
        self.assertEqual(calls, ["planned"])
        # A failed or cancelled preview must not start background planning.
        window.preview_succeeded = False
        window.preview_thread_finished()
        self.assertEqual(calls, ["planned"])

    def test_artwork_scale_survives_the_generator_pipeline(self):
        window = self.module.MainWindow()
        self.addCleanup(window.close)
        window.show_tool("Flow Field")
        flow = window.stack.currentWidget()
        flow.page_w.setValue(120)
        flow.page_h.setValue(120)
        flow.spacing.setValue(8.0)
        flow.step.setValue(2.0)
        flow.max_steps.setValue(40)
        flow.scale.setValue(20)
        flow.margin.setValue(4)

        def drawn_width():
            path, _tab = window.resolve_active_source()
            contours = window.load_contours(
                path, window.settings_for_source(flow)
            )
            xs = [point[0] for contour in contours for point in contour]
            return max(xs) - min(xs)

        full = drawn_width()
        flow.scale_pct.setValue(50)
        half = drawn_width()
        self.assertAlmostEqual(half / full, 0.5, delta=0.05)

    def test_import_export_and_preview_stay_outside_the_tools(self):
        window = self.module.MainWindow()
        self.addCleanup(window.close)
        for widget in (
            window.preview_button,
            window.gl_preview,
            window.slider,
        ):
            self.assertFalse(
                window.stack.isAncestorOf(widget),
                f"{widget} is hidden with the tool page it lives in",
            )

    def test_preview_and_cancel_live_in_the_preview_panel(self):
        window = self.module.MainWindow()
        self.addCleanup(window.close)
        self.assertTrue(window.preview_panel.isAncestorOf(window.preview_button))
        self.assertTrue(
            window.preview_panel.isAncestorOf(window.cancel_preview_button)
        )
        self.assertTrue(hasattr(window, "save_action"))

    def test_preview_panel_has_a_red_motion_lines_toggle(self):
        window = self.module.MainWindow()
        self.addCleanup(window.close)
        self.assertTrue(
            window.preview_panel.isAncestorOf(window.preview_motion_check)
        )
        self.assertTrue(window.preview_motion_check.isChecked())
        window.preview_motion_check.setChecked(False)
        self.assertFalse(window.gl_preview.show_pen_down_path)
        self.assertFalse(window.show_pen_down_path.isChecked())
        # The sidebar checkbox and the menu action stay in sync both ways.
        window.show_pen_down_path.setChecked(True)
        self.assertTrue(window.preview_motion_check.isChecked())
        self.assertTrue(window.gl_preview.show_pen_down_path)

    def test_preview_panel_has_an_ink_simulation_toggle(self):
        window = self.module.MainWindow()
        self.addCleanup(window.close)
        self.assertTrue(
            window.preview_panel.isAncestorOf(window.ink_sim_check)
        )
        self.assertFalse(window.ink_sim_check.isChecked())
        self.assertFalse(window.gl_preview.ink_simulation)
        window.ink_sim_check.setChecked(True)
        self.assertTrue(window.gl_preview.ink_simulation)

    def test_gl_preview_builds_multiply_neutral_hidden_inks(self):
        import converter_core as converter

        window = self.module.MainWindow()
        self.addCleanup(window.close)
        contours = converter.tag_ink([[(0.0, 0.0), (1.0, 0.0)]], "c") + (
            converter.tag_ink([[(0.0, 1.0), (1.0, 1.0)]], "k")
        )
        window.gl_preview.set_preview(
            contours,
            [],
            converter.Settings(),
            center=(0.0, 0.0),
            visible_inks={"c"},
        )
        solid = window.gl_preview.vertex_arrays["artwork_solid_color"]
        self.assertEqual(solid[3], 1.0)          # cyan multiplies fully
        self.assertEqual(tuple(solid[8:12]), (1.0, 1.0, 1.0, 0.0))
        pale = window.gl_preview.vertex_arrays["artwork_color"]
        self.assertEqual(pale[11], 0.0)          # hidden ink still hidden

    def test_command_list_is_removed_and_preview_fills_the_rest(self):
        window = self.module.MainWindow()
        self.addCleanup(window.close)
        self.assertFalse(hasattr(window, "command_list"))
        self.assertEqual(window.main_split.count(), 2)
        self.assertIs(window.main_split.widget(0), window.stack)
        self.assertIs(window.main_split.widget(1), window.preview_panel)
        window.resize(1500, 950)
        window.show()
        self.app.processEvents()
        tools_width, preview_width = window.main_split.sizes()
        self.assertLessEqual(tools_width, 420)
        self.assertGreater(preview_width, tools_width * 2)

    def test_resolve_active_source_returns_the_convert_artwork(self):
        window = self.module.MainWindow()
        self.addCleanup(window.close)
        handle = tempfile.NamedTemporaryFile(
            suffix=".svg", delete=False, mode="w", encoding="utf-8"
        )
        handle.write('<svg xmlns="http://www.w3.org/2000/svg"/>')
        handle.close()
        self.addCleanup(os.unlink, handle.name)
        window.svg_path.setText(handle.name)
        path, tab = window.resolve_active_source()
        self.assertEqual(path, handle.name)
        self.assertIs(tab, window.convert_root)

    def test_switching_tools_marks_the_preview_stale(self):
        window = self.module.MainWindow()
        self.addCleanup(window.close)
        window.moves = [{"gcode": "G1"}]
        window.preview_tab = window.convert_root
        window.show_tool("Flow Field")
        self.assertTrue(window.tab_preview_stale)
        self.assertFalse(window.stale_warning.isHidden())
        window.show_tool("Convert")
        self.assertFalse(window.tab_preview_stale)
        self.assertTrue(window.stale_warning.isHidden())

    def test_generator_svg_runs_through_the_converter_pipeline(self):
        window = self.module.MainWindow()
        self.addCleanup(window.close)
        window.show_tool("Flow Field")
        flow = window.stack.currentWidget()
        flow.page_w.setValue(60)
        flow.page_h.setValue(60)
        flow.spacing.setValue(8.0)
        flow.step.setValue(2.0)
        flow.max_steps.setValue(40)
        flow.scale.setValue(20)
        flow.margin.setValue(4)
        path, tab = window.resolve_active_source()
        self.assertIs(tab, flow)
        contours = window.load_contours(path, window.settings())
        self.assertGreater(len(contours), 0)


if __name__ == "__main__":
    unittest.main()
