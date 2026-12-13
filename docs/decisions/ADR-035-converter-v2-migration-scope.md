# ADR-035: Converter V2 migration scope and parity gate

- Status: accepted
- Date: 2026-12-13
- Related: ADR-019, ADR-020, ADR-024, ADR-034

## Context

Converter V2 has a working .NET desktop shell, typed SVG subset, GPU source
preview, device workflow, and Python planner bridge. It does not yet have a
native production conversion engine. The original Python application also
contains 20 generator tabs, a separate Kaleidoscope workspace, two embedded web
applications, compensation and registration logic, multi-file CMYK behavior,
and persistent per-artwork recipes.

Without an explicit scope, it is possible to describe the migration as complete
while silently omitting tools or accepting a different G-code result.

## Decision

Converter V2 completion means the default in-scope desktop workflow runs without
a Python runtime and preserves the documented machine contracts.

In scope:

- the core Convert workflow;
- all 20 generator tabs;
- the Kaleidoscope workspace;
- the Maps workspace;
- geometry, fill, image preparation, kinematics, G-code emission, source
  preview, planned-motion preview, persistence, compensation, registration,
  manifests, warnings, and cancellation;
- packaging and dependency/license support required for a Python-free release.

The machine-control track remains separate. Converter V2 does not own grblHAL,
the real sender transport, hardware authority, homing, registration execution,
or motion safety. The Pi sender and ioSender migration must satisfy their own
contracts before combined production release.

Plotterfun and Maps will remain their existing vendored web applications behind
an isolated WebView2 boundary. They will not be rewritten algorithm-by-algorithm
in C#. Their local asset trees, exported-SVG handoff, and offline behavior are
part of the parity gate.

Kaleidoscope will be a native Converter V2 workspace, but it may be delivered
after the core converter and generator waves. The Python application is not
retired until it passes the same parity requirements.

Python remains the behavioral oracle during migration. The native backend may
be selected per completed surface, but the Python process is removed from the
default workflow only through the final cutover gate.

## Parity gate

Before a native backend can replace a Python surface, all applicable evidence
must match:

- typed settings and resolved defaults;
- path counts, ordering, bounds, and tolerance behavior;
- G-code SHA-256 and structural command metrics;
- compensation, registration, A-schedule, and layer-set identities;
- generator and embedded-web asset identities;
- warnings, cancellation behavior, and supported-input diagnostics;
- representative physical-machine checks.

Intentional output changes require an updated oracle and a reviewed change note.
A stale baseline is a test failure, not an invitation to update it
automatically.

## Consequences

- The project has a finite definition of complete migration.
- Embedded JavaScript is preserved pragmatically rather than rewritten.
- The full generator and workspace scope is visible before core porting begins.
- Python remains packaged only as a temporary migration oracle and test
  dependency.
- The final native-default decision remains separate and must follow complete
  parity evidence.

## Verification

`v2/migration/scope.json` is the machine-readable scope source.
`v2/migration/parity-scenarios.json` defines the initial corpus.
`v2/tools/build_python_parity_baseline.py --check` regenerates and validates
the checked-in baseline. Converter V2 tests enforce baseline freshness, all 20
generator modules, all 23 scope surfaces, representative images, embedded web
assets, five planner scenarios, and a shared-A layer set.
