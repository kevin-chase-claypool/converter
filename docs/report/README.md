# System Integration in Robotics — report

[Project index](https://github.com/kevin-chase-claypool/converter#project-index) · [Main directory](../GUIDE.md) · [Lab notes](../BENCH.md) · [Design decisions](../DECISIONS.md)

Working area for the end-of-semester report on this project. Drop drafts, figures,
and exports here.

## Final paper

The submission-ready Systems Integration in Robotics paper is available in
three forms:

- [`System_Integration_Robotics_Paper.pdf`](System_Integration_Robotics_Paper.pdf)
  - fixed-layout submission copy;
- [`System_Integration_Robotics_Paper.docx`](System_Integration_Robotics_Paper.docx)
  - editable Word copy;
- [`System_Integration_Robotics_Paper.md`](System_Integration_Robotics_Paper.md)
  - canonical text source.

The paper treats the host planner, operator application, motion controller,
and toolhead controller as black boxes. It evaluates their interfaces,
commissioning sequence, failures, corrective actions, verified results, and
remaining qualification work.

The 21-page render uses a cover, a main body, references, and three appendices.
It includes the verified bed-ratio, registration, force-calibration, M3/M5
handshake, emergency-stop, mechanical repair, and compensated-error results.
Appendix B maps the paper's evidence to the seven ABET Criterion 3 student
outcomes without claiming unobserved teamwork evidence. Open risks are stated
explicitly, including the unverified 200 ms clearance behavior, the rare
handshake timeout, outer compensation extrapolation, and incomplete loaded
electrical and thermal characterization.

Regenerate the DOCX and figure assets with
[`build_system_integration_paper.py`](build_system_integration_paper.py) with the
project dependencies installed. Math blocks use standard `$$...$$` LaTeX in
the Markdown source and are converted to editable Word equations through the
bundled Node.js runtime and Microsoft Office's `MML2OMML.XSL`. Set
`REPORT_NODE`, `REPORT_NODE_MODULES`, or `MML2OMML_XSL` when those tools are not
at their standard locations. The generated PDF was exported through Microsoft
Word because the packaged documentation renderer could not locate LibreOffice.
The final DOCX passed an accessibility audit with no findings, and all rendered
pages were visually inspected.

Use [`LAB_NOTE_TEMPLATE.md`](LAB_NOTE_TEMPLATE.md) for bench work. Keep dated
notes under `lab-notes/` so measurements and design changes can be cited later.
The project-wide chronology is maintained in
[`../project/ENGINEERING_LOG.md`](../project/ENGINEERING_LOG.md); use it to build
the report timeline, locate supporting commits or lab evidence, and discuss
setbacks, troubleshooting, rejected designs, and lessons learned in sequence.

The report is about **integrating the subsystems** into one working pipeline:
host conversion software → motion controller → force-controlled pen. The repo is
organized along those subsystem lines so each maps to a report section. Use the
level-0 and level-1 system names and seams from
[`../architecture/SYSTEM_ARCHITECTURE.md`](../architecture/SYSTEM_ARCHITECTURE.md)
when the report defines system boundaries.

## Progress presentation

[`Theta_Pen_Plotter_Summer_Progress_Update.pptx`](Theta_Pen_Plotter_Summer_Progress_Update.pptx)
is the professor-facing summer-progress update. It gives the high-level machine
architecture, homing and P100 sequence, force-controlled M3/M5 print cycle,
and remaining commissioning gates. Its P100 map supports hover or click on any
of the six process cards during Slide Show; a matching detail view opens, with
a **Back to overview** control.

The rendered slide set used for review is kept beside it in
`docs/report/Theta_Pen_Plotter_Summer_Progress_Update/` as `slide-1.png`
through `slide-13.png`.

## Suggested outline

1. **Introduction / goal** — polar pen plotter: SVG in, drawn artwork out.
2. **System architecture** — the level-1 systems and their seams in
   `../architecture/SYSTEM_ARCHITECTURE.md`; the block diagram in the root
   `README.md`; the G-code, M3/M5, and load-cell interfaces.
3. **Host software** (`software/`) — use the `converter_core/` split to explain
   settings, SVG geometry, XY+theta kinematics, planning, G-code emission, and the
   OpenGL preview as separate integration responsibilities.
4. **Motion control** (`firmware/grblhal/`) — why grblHAL, axis configuration, the
   motor-degree `A` convention and the 12:1 pulley ratio.
5. **Pen pressure subsystem** (`firmware/pen_pressure/`) — the force loop and the
   LIFT/ENGAGE override contract; the settle handshake.
6. **Integration decisions & trade-offs** — pull from `../HANDOFF.md`
   ("Debugging history", "Known soft spots", "Goals / roadmap").
7. **Results** — calibration, sample prints, runtime-estimate vs actual. The
   force-calibration results must include the raw-data provenance and figure
   set in [`FORCE_CALIBRATION_RESULTS.md`](FORCE_CALIBRATION_RESULTS.md).
8. **Future work** — items still open in the roadmap.

Use `../HANDOFF.md` for converter history and tradeoffs, current subsystem
documents for present behavior, and the dated change notes for the original
code-refactor evidence. `../SIMPLIFICATION_PLAN.md` is an archived snapshot,
not a current design source.
