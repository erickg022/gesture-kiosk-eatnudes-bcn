import asyncio
import websockets
import cv2
import json
import math
import mediapipe as mp
from mediapipe.tasks import python
from mediapipe.tasks.python import vision
import numpy as np
import urllib.request
import os
import time

MODEL_PATH = "hand_landmarker.task"
if not os.path.exists(MODEL_PATH):
    print("Downloading hand landmarker model...")
    urllib.request.urlretrieve(
        "https://storage.googleapis.com/mediapipe-models/hand_landmarker/hand_landmarker/float16/1/hand_landmarker.task",
        MODEL_PATH
    )
    print("Model downloaded!")

connected_clients = set()

# --- Velocity tracking state ---
prev_wrist_x = None
prev_mid_y   = None
prev_time    = None
last_cursor_time = 0.0
CURSOR_INTERVAL  = 1.0 / 30.0   # 30 fps cursor messages

SWIPE_THRESHOLD = 0.25           # normalized units/sec


def is_extended(lm, tip, pip):
    """True when fingertip is above its PIP joint (smaller y = higher on screen)."""
    return lm[tip].y < lm[pip].y


def get_gesture(lm, wrist_vx, scroll_delta):
    """
    Returns (name, x, y, confidence, scroll_delta, finger_count).
    Priority: swipe_left/right → two_finger_scroll → thumbs_up →
              open_palm → index_point → finger_count → none
    """
    index_ext  = is_extended(lm, 8,  6)
    middle_ext = is_extended(lm, 12, 10)
    ring_ext   = is_extended(lm, 16, 14)
    pinky_ext  = is_extended(lm, 20, 18)
    four_count = sum([index_ext, middle_ext, ring_ext, pinky_ext])

    # --- Swipe left ---
    if wrist_vx is not None and wrist_vx < -SWIPE_THRESHOLD:
        conf = min(1.0, abs(wrist_vx) / 0.5)
        return "swipe_left", round(1.0 - lm[0].x, 4), round(lm[0].y, 4), round(conf, 2), 0.0, four_count

    # --- Swipe right ---
    if wrist_vx is not None and wrist_vx > SWIPE_THRESHOLD:
        conf = min(1.0, wrist_vx / 0.5)
        return "swipe_right", round(1.0 - lm[0].x, 4), round(lm[0].y, 4), round(conf, 2), 0.0, four_count

    # --- Two-finger scroll (index + middle extended, ring + pinky NOT) ---
    if index_ext and middle_ext and not ring_ext and not pinky_ext:
        clamped_delta = round(max(-2.0, min(2.0, scroll_delta)), 4)
        return "two_finger_scroll", round(1.0 - lm[8].x, 4), round(lm[8].y, 4), 0.88, clamped_delta, four_count

    # --- Thumbs up ---
    thumb_high     = lm[4].y < lm[3].y < lm[2].y and lm[4].y < lm[0].y
    fingers_curled = not index_ext and not middle_ext and not ring_ext and not pinky_ext
    if thumb_high and fingers_curled:
        return "thumbs_up", round(1.0 - lm[4].x, 4), round(lm[4].y, 4), 0.90, 0.0, four_count

    # --- Open palm (all 4 non-thumb fingers extended) ---
    if four_count == 4:
        palm_x = round(1.0 - np.mean([lm[i].x for i in [0, 5, 9, 13, 17]]), 4)
        palm_y = round(np.mean([lm[i].y for i in [0, 5, 9, 13, 17]]), 4)
        return "open_palm", palm_x, palm_y, 0.92, 0.0, four_count

    # --- Index point (ONLY index extended) ---
    if index_ext and not middle_ext and not ring_ext and not pinky_ext:
        return "index_point", round(1.0 - lm[8].x, 4), round(lm[8].y, 4), 0.90, 0.0, four_count

    # --- Finger count fallback (1-4 fingers, no other gesture matched) ---
    if four_count > 0:
        return "finger_count", round(1.0 - lm[8].x, 4), round(lm[8].y, 4), 0.80, 0.0, four_count

    # --- None (fist or no hand) ---
    return "none", 0.0, 0.0, 0.0, 0.0, 0


async def broadcast(msg: str):
    if not connected_clients:
        return
    dead = set()
    for client in list(connected_clients):
        try:
            await client.send(msg)
        except Exception:
            dead.add(client)
    connected_clients.difference_update(dead)


async def handler(websocket):
    connected_clients.add(websocket)
    print("Unity connected!")
    try:
        await websocket.wait_closed()
    finally:
        connected_clients.discard(websocket)
        print("Unity disconnected.")


async def camera_loop():
    global prev_wrist_x, prev_mid_y, prev_time, last_cursor_time

    # VIDEO mode is required for camera loops — IMAGE mode silently drops frames
    base_options = python.BaseOptions(model_asset_path=MODEL_PATH)
    options = vision.HandLandmarkerOptions(
        base_options=base_options,
        running_mode=vision.RunningMode.VIDEO,   # ← critical fix
        num_hands=1,
        min_hand_detection_confidence=0.7,
        min_hand_presence_confidence=0.5,
        min_tracking_confidence=0.5
    )
    detector = vision.HandLandmarker.create_from_options(options)

    cap = cv2.VideoCapture(0)
    if not cap.isOpened():
        print("[ERROR] Could not open camera!")
        return
    print("Camera started! Show your hand gestures.")

    while True:
        ret, frame = cap.read()
        if not ret:
            await asyncio.sleep(0.01)
            continue

        now = time.time()
        dt = (now - prev_time) if prev_time is not None else 0.016
        dt = max(dt, 1e-4)   # guard against division by zero
        prev_time = now

        rgb = cv2.cvtColor(frame, cv2.COLOR_BGR2RGB)
        mp_image = mp.Image(image_format=mp.ImageFormat.SRGB, data=rgb)
        timestamp_ms = int(now * 1000)
        result = detector.detect_for_video(mp_image, timestamp_ms)  # VIDEO mode call

        if result.hand_landmarks:
            lm = result.hand_landmarks[0]

            # --- Wrist x velocity (for swipe detection) ---
            wrist_x  = lm[0].x
            wrist_vx = ((wrist_x - prev_wrist_x) / dt) if prev_wrist_x is not None else None
            prev_wrist_x = wrist_x

            # --- Midpoint y velocity (for two-finger scroll) ---
            mid_y        = (lm[8].y + lm[12].y) / 2.0
            scroll_delta = ((mid_y - prev_mid_y) / dt) if prev_mid_y is not None else 0.0
            prev_mid_y   = mid_y

            gesture_name, gx, gy, confidence, sd, fcount = get_gesture(
                lm, wrist_vx, scroll_delta
            )

            # --- DEBUG: print every detected frame ---
            print(f"Detected: {gesture_name:<18} x:{gx:.3f}  y:{gy:.3f}  conf:{confidence:.2f}  clients:{len(connected_clients)}")

            # --- Gesture message (every frame) ---
            # pinch_distance: normalized dist between thumb tip (4) and index tip (8)
            pinch_dist = round(math.sqrt(
                (lm[4].x - lm[8].x) ** 2 + (lm[4].y - lm[8].y) ** 2), 4)

            gesture_msg = json.dumps({
                "type":           "gesture",
                "name":           gesture_name,
                "x":              gx,
                "y":              gy,
                "confidence":     confidence,
                "scroll_delta":   sd,
                "finger_count":   fcount,
                "pinch_distance": pinch_dist
            })
            await broadcast(gesture_msg)

            # --- Cursor message (open_palm only, 30 fps) ---
            if gesture_name == "open_palm" and (now - last_cursor_time) >= CURSOR_INTERVAL:
                cursor_msg = json.dumps({
                    "type": "cursor",
                    "x":    gx,
                    "y":    gy
                })
                await broadcast(cursor_msg)
                last_cursor_time = now

        else:
            # Reset velocity state when no hand detected
            prev_wrist_x = None
            prev_mid_y   = None

            # --- DEBUG: print no-hand frames (throttled to 1/sec to avoid spam) ---
            if int(now) != getattr(camera_loop, '_last_no_hand_print', -1):
                print(f"No hand detected  (clients: {len(connected_clients)})")
                camera_loop._last_no_hand_print = int(now)

            await broadcast(json.dumps({
                "type":         "gesture",
                "name":         "none",
                "x":            0.0,
                "y":            0.0,
                "confidence":   0.0,
                "scroll_delta": 0.0,
                "finger_count": 0
            }))

        cv2.imshow("NUDES Gesture Cam (Q to quit)", frame)
        if cv2.waitKey(1) & 0xFF == ord('q'):
            break

        await asyncio.sleep(0.016)

    cap.release()
    cv2.destroyAllWindows()


async def main():
    print("Starting NUDES gesture server on ws://localhost:8080 ...")
    async with websockets.serve(handler, "localhost", 8080):
        await camera_loop()


asyncio.run(main())
