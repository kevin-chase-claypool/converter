/*
 * Local-only fixtures for the parallel HMI mockup.
 * No production HMI code reads this file.
 */
const retentionSingles = [
  ["2026-12-16T09:00:00", "Completed"],
  ["2026-12-16T10:00:00", "Completed"],
  ["2026-12-16T11:00:00", "Completed"],
  ["2026-12-16T12:00:00", "Completed"],
  ["2026-12-16T13:00:00", "Completed"],
  ["2026-12-16T14:00:00", "Completed"],
  ["2026-12-16T15:00:00", "Completed"],
  ["2026-12-17T12:00:00", "Completed"],
  ["2026-12-17T14:00:00", "Completed"],
  ["2026-12-17T15:30:00", "Ready"]
].map(function (entry, index) {
  const number = String(index + 1).padStart(2, "0");
  return {
    id: "single-retention-" + number,
    kind: "single",
    name: "archive-study-" + number + ".gcode",
    profileId: "plotter-profile",
    uploadedAt: entry[0],
    state: entry[1],
    motionMode: "XY only",
    lines: 2400 + (index * 137),
    bytes: 121000 + (index * 7100)
  };
});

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
    label: "Mixed queue, single files, and completed prints",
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
    label: "Completed prints only",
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
  retention: {
    label: "Retention cap · 12 uploads → newest 10",
    packages: [
      {
        id: "pkg-retention-expired",
        kind: "package",
        name: "Expired CMYK Package",
        profileId: "converter-v2-native-cmyk",
        uploadedAt: "2026-12-16T08:00:00",
        printMode: "Upload and print",
        channels: {
          Y: { state: "Completed", progress: 100 },
          C: { state: "Completed", progress: 100 },
          M: { state: "Completed", progress: 100 },
          K: { state: "Completed", progress: 100 }
        }
      },
      {
        id: "pkg-retention-active",
        kind: "package",
        name: "Retained Active CMYK Package",
        profileId: "converter-v2-native-cmyk",
        uploadedAt: "2026-12-17T16:00:00",
        printMode: "Upload and print",
        channels: {
          Y: { state: "Completed", progress: 100 },
          C: { state: "Completed", progress: 100 },
          M: { state: "Ready", progress: 0 },
          K: { state: "Uploaded", progress: 0 }
        }
      }
    ],
    singles: retentionSingles
  },
  empty: {
    label: "Empty explorer",
    packages: [],
    singles: []
  }
};
