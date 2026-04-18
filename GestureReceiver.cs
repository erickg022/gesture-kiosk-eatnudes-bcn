using System;
using UnityEngine;
using NativeWebSocket;

/// <summary>
/// Connects to the Python MediaPipe WebSocket server (ws://localhost:8080),
/// deserialises incoming gesture/cursor JSON messages and fires typed static events.
/// Attach to the GestureManager GameObject alongside GestureManager.cs.
/// </summary>
public class GestureReceiver : MonoBehaviour
{
    // ── Public static events ────────────────────────────────────────────────
    /// <summary>Fired when a gesture packet arrives and passes the confidence gate.
    /// Args: gestureName, screenPos (pixels), confidence</summary>
    public static event Action<string, Vector2, float> OnGestureReceived;

    /// <summary>Fired every time a cursor packet arrives.</summary>
    public static event Action<Vector2> OnCursorMoved;

    /// <summary>Fired for two_finger_scroll gestures — passes the raw scroll_delta float.</summary>
    public static event Action<float> OnScrollReceived;

    /// <summary>Fired every gesture frame — normalized pinch distance thumb↔index (0–1).</summary>
    public static event Action<float> OnPinchDistanceReceived;

    // ── Constants ────────────────────────────────────────────────────────────
    private const string WsUrl          = "ws://localhost:8080";
    private const float  ConfidenceGate = 0.75f;

    // ── Private state ────────────────────────────────────────────────────────
    private WebSocket _ws;

    // ── Unity lifecycle ──────────────────────────────────────────────────────

    private async void Start()
    {
        _ws = new WebSocket(WsUrl);
        _ws.OnOpen    += OnOpen;
        _ws.OnMessage += OnMessage;
        _ws.OnError   += OnError;
        _ws.OnClose   += OnClose;
        await _ws.Connect();
    }

    private void Update()
    {
#if !UNITY_WEBGL || UNITY_EDITOR
        _ws?.DispatchMessageQueue();
#endif
    }

    private async void OnDestroy()
    {
        if (_ws != null && _ws.State == WebSocketState.Open)
            await _ws.Close();
    }

    // ── WebSocket callbacks ───────────────────────────────────────────────────

    private void OnOpen()  => Debug.Log("[GestureReceiver] WebSocket connected to " + WsUrl);
    private void OnError(string e) => Debug.LogError("[GestureReceiver] Error: " + e);
    private void OnClose(WebSocketCloseCode c) => Debug.Log("[GestureReceiver] Closed: " + c);

    private void OnMessage(byte[] data)
    {
        string json = System.Text.Encoding.UTF8.GetString(data);
        RawGestureMessage msg;
        try   { msg = JsonUtility.FromJson<RawGestureMessage>(json); }
        catch (Exception e) { Debug.LogWarning("[GestureReceiver] JSON error: " + e.Message); return; }
        if (msg == null) return;

        if (msg.type == "cursor")
        {
            OnCursorMoved?.Invoke(NormToScreen(msg.x, msg.y));
        }
        else if (msg.type == "gesture")
        {
            bool passes = string.Equals(msg.name, "none", StringComparison.OrdinalIgnoreCase)
                          || msg.confidence >= ConfidenceGate;
            if (passes)
            {
                Vector2 screenPos = NormToScreen(msg.x, msg.y);
                OnGestureReceived?.Invoke(msg.name, screenPos, msg.confidence);

                // Scroll delta — separate channel
                if (string.Equals(msg.name, "two_finger_scroll", StringComparison.OrdinalIgnoreCase))
                    OnScrollReceived?.Invoke(msg.scroll_delta);

                // Pinch distance — always fire when any gesture present
                OnPinchDistanceReceived?.Invoke(msg.pinch_distance);
            }
        }
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    /// <summary>
    /// Converts normalised MediaPipe coords to Unity screen-pixel coords.
    /// MediaPipe: x=0 left, x=1 right; y=0 top, y=1 bottom.
    /// Unity screen: x=0 left, y=0 bottom.
    /// </summary>
    private static Vector2 NormToScreen(float nx, float ny)
    {
        float screenX =        nx  * Screen.width;
        float screenY = (1f - ny)  * Screen.height;
        return new Vector2(screenX, screenY);
    }

    // ── Inner DTO ─────────────────────────────────────────────────────────────

    [Serializable]
    private class RawGestureMessage
    {
        public string type;
        public string name;
        public float  x;
        public float  y;
        public float  confidence;
        public float  scroll_delta;
        public int    finger_count;
        public float  pinch_distance;
    }
}
