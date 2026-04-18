using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Tracks which audio zone the gesture cursor is hovering over and speaks
/// the zone label and position hint via pre-assigned AudioClips.
///
/// Attach to any panel GameObject that needs audio zones.
/// Assign zones, audioSource, and holdStillClip in the Inspector.
/// </summary>
public class AudioZoneManager : MonoBehaviour
{
    // ── Serialisable zone definition ─────────────────────────────────────────

    [Serializable]
    public class AudioZone
    {
        public RectTransform zone;
        [Tooltip("Spoken label, e.g. 'Hot Drinks'")]
        public string spokenLabel;
        [Tooltip("Spatial hint, e.g. 'Top left'")]
        public string positionHint;
        [Tooltip("TTS clip for the label (assign pre-rendered clip)")]
        public AudioClip labelClip;
        [Tooltip("TTS clip for the position hint")]
        public AudioClip positionClip;
    }

    // ── Inspector ─────────────────────────────────────────────────────────────
    [SerializeField] private AudioZone[] zones;
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip   holdStillClip;

    // Time after entering a zone before "hold still" is spoken
    private const float HoldStillDelay = 0.5f;
    // Delay between label clip and position clip
    private const float PositionHintDelay = 0.3f;

    // ── Private state ─────────────────────────────────────────────────────────
    private int   _hoveredZoneIndex = -1;
    private float _hoverTimer;
    private bool  _holdStillSpoken;

    private Coroutine _pendingHintCoroutine;

    // ── Unity lifecycle ───────────────────────────────────────────────────────

    private void Update()
    {
        Vector2 cursorPos = GestureManager.CurrentCursorPos;
        int     newZone   = GetZoneAtPos(cursorPos);

        if (newZone != _hoveredZoneIndex)
        {
            // Left previous zone
            if (_pendingHintCoroutine != null)
            {
                StopCoroutine(_pendingHintCoroutine);
                _pendingHintCoroutine = null;
            }

            _hoveredZoneIndex = newZone;
            _hoverTimer       = 0f;
            _holdStillSpoken  = false;

            if (newZone >= 0)
            {
                // Entered a new zone — play label then position hint
                _pendingHintCoroutine = StartCoroutine(PlayEntryHints(zones[newZone]));
            }
        }
        else if (newZone >= 0)
        {
            // Still in same zone — advance timer
            _hoverTimer += Time.deltaTime;

            if (_hoverTimer >= HoldStillDelay && !_holdStillSpoken)
            {
                _holdStillSpoken = true;
                PlayClip(holdStillClip);
                Speak(zones[newZone].positionHint + " — hold still");
            }
        }
    }

    // ── Public static utility ─────────────────────────────────────────────────

    /// <summary>
    /// Placeholder for future TTS engine integration.
    /// Currently logs to the console.
    /// </summary>
    public static void Speak(string text)
    {
        Debug.Log("[TTS] " + text);
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private int GetZoneAtPos(Vector2 screenPos)
    {
        if (zones == null) return -1;

        for (int i = 0; i < zones.Length; i++)
        {
            if (zones[i] == null || zones[i].zone == null) continue;

            if (RectTransformUtility.RectangleContainsScreenPoint(zones[i].zone, screenPos, null))
                return i;
        }
        return -1;
    }

    private IEnumerator PlayEntryHints(AudioZone zone)
    {
        // Play label clip immediately
        if (zone.labelClip != null)
        {
            PlayClip(zone.labelClip);
            Speak(zone.spokenLabel);
            yield return new WaitForSeconds(PositionHintDelay);
        }

        // Play position clip after short delay
        if (zone.positionClip != null)
        {
            PlayClip(zone.positionClip);
            Speak(zone.positionHint);
        }
    }

    private void PlayClip(AudioClip clip)
    {
        if (audioSource != null && clip != null)
            audioSource.PlayOneShot(clip);
    }
}
