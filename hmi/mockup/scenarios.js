/*
 * Local-only fixtures for the parallel HMI mockup.
 * No production HMI code reads this file.
 */
window.HMI_MOCKUP_SCENARIOS = {
  compare: {
    label: "Compare single G-code and CMYK package",
    packages: [
      {
        id: "pkg-compare",
        kind: "package",
        name: "Golden Sunset Winter Family Selfie",
        profileId: "converter-v2-native-cmyk",
        uploadedAt: "2026-12-17T15:48:00",
        printMode: "Upload and print",
        channels: {
          Y: { state: "Completed", progress: 100 },
          C: { state: "Completed", progress: 100 },
          M: { state: "Ready", progress: 0 },
          K: { state: "Uploaded", progress: 0 }
        }
      }
    ],
    singles: [
      {
        id: "single-compare",
        kind: "single",
        name: "black-pen-poster.gcode",
        profileId: "plotter-profile",
        uploadedAt: "2026-12-17T15:30:00",
        state: "Ready",
        motionMode: "XY only",
        lines: 12480,
        bytes: 438220
      }
    ]
  },
  mixed: {
    label: "Mixed queue, single files, and past prints",
    packages: [
      {
        id: "pkg-golden",
        kind: "package",
        name: "Golden Sunset Winter Family Selfie",
        profileId: "converter-v2-native-cmyk",
        uploadedAt: "2026-12-17T14:10:00",
        printMode: "Upload and print",
        channels: {
          Y: { state: "Completed", progress: 100 },
          C: { state: "Completed", progress: 100 },
          M: { state: "Ready", progress: 0 },
          K: { state: "Uploaded", progress: 0 }
        }
      },
      {
        id: "pkg-demo",
        kind: "package",
        name: "HMI Queue Demo",
        profileId: "hmi-demo-profile",
        uploadedAt: "2026-12-17T15:48:00",
        printMode: "Upload only",
        channels: {
          Y: { state: "Uploaded", progress: 0 },
          C: { state: "Uploaded", progress: 0 },
          M: { state: "Uploaded", progress: 0 },
          K: { state: "Uploaded", progress: 0 }
        }
      },
      {
        id: "pkg-proof",
        kind: "package",
        name: "Sunset Color Proof",
        profileId: "converter-v2-native-cmyk",
        uploadedAt: "2026-12-16T18:05:00",
        printMode: "Upload and print",
        channels: {
          Y: { state: "Completed", progress: 100 },
          C: { state: "Completed", progress: 100 },
          M: { state: "Completed", progress: 100 },
          K: { state: "Completed", progress: 100 }
        }
      }
    ],
    singles: [
      {
        id: "single-black",
        kind: "single",
        name: "black-pen-poster.gcode",
        profileId: "plotter-profile",
        uploadedAt: "2026-12-17T15:30:00",
        state: "Ready",
        motionMode: "XY only",
        lines: 12480,
        bytes: 438220
      },
      {
        id: "single-cal",
        kind: "single",
        name: "calibration-card.gcode",
        profileId: "plotter-profile",
        uploadedAt: "2026-12-16T17:40:00",
        state: "Completed",
        motionMode: "Xθ / Yθ",
        lines: 2840,
        bytes: 96410
      }
    ]
  },
  active: {
    label: "Active package only",
    packages: [
      {
        id: "pkg-active",
        kind: "package",
        name: "Golden Sunset Winter Family Selfie",
        profileId: "converter-v2-native-cmyk",
        uploadedAt: "2026-12-17T15:48:00",
        printMode: "Upload and print",
        channels: {
          Y: { state: "Completed", progress: 100 },
          C: { state: "Completed", progress: 100 },
          M: { state: "Ready", progress: 0 },
          K: { state: "Uploaded", progress: 0 }
        }
      }
    ],
    singles: []
  },
  single: {
    label: "Single G-code only",
    packages: [],
    singles: [
      {
        id: "single-ready",
        kind: "single",
        name: "black-pen-poster.gcode",
        profileId: "plotter-profile",
        uploadedAt: "2026-12-17T15:48:00",
        state: "Ready",
        motionMode: "XY only",
        lines: 12480,
        bytes: 438220
      }
    ]
  },
  completed: {
    label: "Past prints only",
    packages: [
      {
        id: "pkg-proof",
        kind: "package",
        name: "Sunset Color Proof",
        profileId: "converter-v2-native-cmyk",
        uploadedAt: "2026-12-16T18:05:00",
        printMode: "Upload and print",
        channels: {
          Y: { state: "Completed", progress: 100 },
          C: { state: "Completed", progress: 100 },
          M: { state: "Completed", progress: 100 },
          K: { state: "Completed", progress: 100 }
        }
      }
    ],
    singles: [
      {
        id: "single-cal",
        kind: "single",
        name: "calibration-card.gcode",
        profileId: "plotter-profile",
        uploadedAt: "2026-12-16T17:40:00",
        state: "Completed",
        motionMode: "Xθ / Yθ",
        lines: 2840,
        bytes: 96410
      }
    ]
  },
  empty: {
    label: "Empty explorer",
    packages: [],
    singles: []
  }
};
