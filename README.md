# 🖐 Touchless Gesture Kiosk — NUDES BCN

> A touchless restaurant ordering kiosk built for NUDES BCN (Barcelona) using real-time hand and facial gesture detection. Designed from the ground up for accessibility — including blind and motor-impaired users — the system replaces every touch interaction with a gesture, requiring nothing but a webcam and a screen.

**Built with:** Python · MediaPipe · Unity 2022+ · WebSocket · C# · Computer Vision

> ⚠️ Status: Near-complete WIP. Core gesture pipeline, navigation flow, and ordering system are fully functional. UI polish in progress.

---

## ✨ What It Does

A customer walks up to the kiosk. No touching required. The camera reads their hands and face in real time — navigating categories, selecting items, choosing sizes, and confirming orders all through a defined gesture vocabulary. The Python backend handles all computer vision and streams gesture events over WebSocket into a Unity 2D front-end that renders the full ordering UI with live product data.

Built specifically with blind and motor-impaired users in mind — every interaction has been designed so that the system responds to deliberate, natural gestures rather than precise pointing.

---

## 🤌 Gesture Vocabulary

| Gesture | Action |
|---|---|
| **Open palm / cursor** | Navigate — moves the on-screen cursor |
| **Pinch** | Select — confirms a highlighted item or option |
| **Thumbs up** | Confirm — finalizes an order or step |
| **Hand flip** | Go back / cancel current selection |
| **Scroll** | Browse items within a category |
| **Facial gestures** | Accessibility triggers — alternative input for users with limited hand mobility |

---

## 🛠 Architecture

```
Webcam feed
     ↓
Python (MediaPipe) — landmark detection, gesture classification
     ↓ WebSocket (localhost)
Unity 2D front-end — UI rendering, state machine, product data
     ↓
Ordering flow: Category Grid → Item Panel → Size Selection → Confirmation
```

### Python layer (`gesture_server.py`)
- MediaPipe Hands + Face Mesh running in real time
- 21 hand landmarks tracked per frame per hand
- Gesture classifier maps landmark geometry to gesture events
- Facial gesture detection as secondary input channel
- Streams classified gesture events over WebSocket to Unity

### Unity layer
- NativeWebSocket client receives gesture events
- 4-state UI flow: **Category Grid → Item Panel → Size Selection → Order Confirmation**
- Hover detection with dwell timer — no accidental selections
- Animated transitions between states
- Dynamic product data loaded at runtime
- Designed for a fixed kiosk screen (landscape, large format)

---

## 📁 Project Structure

```
gesture-kiosk-nudes/
├── gesture_server/
│   ├── gesture_server.py      ← Python — MediaPipe + WebSocket server
│   ├── gesture_classifier.py  ← Landmark geometry → gesture event mapping
│   ├── requirements.txt       ← mediapipe, websockets, opencv-python
│   └── README_server.md
├── UnityProject/
│   ├── Assets/
│   │   ├── Scripts/           ← C# — WebSocket client, UI state machine, gesture handler
│   │   ├── Scenes/            ← Main kiosk scene
│   │   ├── Prefabs/           ← Category cards, item panels, UI components
│   │   └── Data/              ← Product data (JSON)
│   ├── Packages/
│   └── ProjectSettings/
└── README.md
```

---

## 🚀 Running the Project

### 1. Python gesture server

```bash
cd gesture_server
pip install -r requirements.txt
python gesture_server.py
```

Requires a connected webcam. The server starts on `ws://localhost:8080` by default.

### 2. Unity front-end

1. Open `UnityProject/` in **Unity 2022 LTS** or later
2. Install **NativeWebSocket** via Package Manager (or Unity Asset Store)
3. Ensure the gesture server is running before entering Play mode
4. Hit **Play** — the UI connects automatically and responds to incoming gesture events

---

## ♿ Accessibility Design

This kiosk was designed with accessibility as the primary constraint, not an afterthought:

- **No touch required** — the entire ordering flow is completable without any physical contact with the screen
- **Facial gestures as fallback** — users with limited or no hand mobility can navigate using facial expressions alone
- **Dwell-based selection** — hovering over an element for a defined period triggers selection, so no snap gesture is required
- **High-contrast UI** — all panels designed for visibility at kiosk distance under varied lighting
- **Deliberate gesture vocabulary** — gestures chosen for being natural and distinct from each other to minimize false positives

---

## 🎯 Context

**Client:** NUDES BCN — a premium wellness food bar in Barcelona serving smoothies, açaí bowls, and health-forward food.

The brief started as a novel ordering interface but evolved into an accessibility-first design challenge: what does a kiosk look like when it's built for someone who cannot touch a screen? The gesture vocabulary was designed iteratively — tested for false positive rates, fatigue, and intuitiveness for first-time users. The Python/Unity split was chosen so the CV layer could be developed and debugged independently from the UI layer.

---

## 👤 Author

**Erick García de Anda** — Creative Technologist & Founder, [Nodo Studio](https://www.linkedin.com/in/erickgarciad)

AR/XR · Gesture Interfaces · Interactive Installations · AI Pipelines
