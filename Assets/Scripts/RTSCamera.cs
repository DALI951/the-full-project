using UnityEngine;

/// <summary>
/// RTSCamera — Rock-solid Age of Empires IV RTS camera:
/// - ZERO rubber-banding/sticking! Detects external position moves (Minimap click, Focus, Spawn) automatically
/// - Smooth damped WASD / arrow / screen-edge pan + middle-mouse drag
/// - Dynamic AoE4 zoom-pitch curve (36° close-up to 54° tactical overview)
/// - 'H' hotkey smoothly focuses your Town Center
/// </summary>
public class RTSCamera : MonoBehaviour
{
    public static bool SkipNextFrame { get; set; } = false;

    [Header("Pan")]
    [SerializeField] private float panSpeed          = 28f;
    [SerializeField] private float panDamping        = 14f;
    [SerializeField] private float edgePanThreshold  = 10f;
    [SerializeField] private bool  useEdgePan        = true;

    [Header("Zoom & AoE4 Dynamic Pitch")]
    [SerializeField] private float zoomSpeed         = 10f;
    [SerializeField] private float zoomDamping       = 12f;
    [SerializeField] private float minHeight         = 10f;
    [SerializeField] private float maxHeight         = 44f;
    [SerializeField] private float closePitchDeg     = 36f;
    [SerializeField] private float farPitchDeg       = 54f;

    [Header("Map Clamp")]
    [SerializeField] private float edgeAccessPadding = 8f;

    private Vector3 targetPos;
    private Vector3 lastAppliedPos;
    private float targetHeight;
    private bool initialized;
    private Vector3 lastMousePos;

    private void Awake()
    {
        targetPos = transform.position;
        targetHeight = Mathf.Clamp(transform.position.y > 1f ? transform.position.y : 22f, minHeight, maxHeight);
        targetPos.y = targetHeight;
        lastAppliedPos = transform.position;
        initialized = true;
    }

    /// <summary>Immediately moves camera to an exact camera world position (used by MinimapSystem).</summary>
    public void JumpToPosition(Vector3 newCamPos)
    {
        newCamPos.y = Mathf.Clamp(newCamPos.y > 1f ? newCamPos.y : targetHeight, minHeight, maxHeight);
        newCamPos = ClampVector(newCamPos);
        targetPos = newCamPos;
        targetHeight = newCamPos.y;
        transform.position = newCamPos;
        lastAppliedPos = newCamPos;
        initialized = true;
    }

    public void SetCameraPosition(int playerIndex)
    {
        Vector3 focus = Vector3.zero;
        SpawnAreaManager area = FindObjectOfType<SpawnAreaManager>();
        if (area != null)
        {
            focus = area.GetSpawnPosition(playerIndex);
            Vector3 toCenter = Vector3.zero - focus;
            if (toCenter.sqrMagnitude > 0.001f)
                focus += toCenter.normalized * 4f;
        }
        FocusWorldPoint(focus, snap: true);
    }

    public void FocusWorldPoint(Vector3 focus, bool snap = false)
    {
        float y = Mathf.Clamp(targetHeight > 1f ? targetHeight : 22f, minHeight, maxHeight);
        ApplyZoomPitch(y, immediate: snap);

        Vector3 fwd = transform.forward;
        Vector3 desired;
        if (fwd.y < -0.05f)
        {
            float distToGround = (y - focus.y) / -fwd.y;
            desired = new Vector3(focus.x - fwd.x * distToGround, y, focus.z - fwd.z * distToGround);
        }
        else
        {
            desired = new Vector3(focus.x, y, focus.z - 16f);
        }

        targetPos = ClampVector(desired);
        targetHeight = y;
        if (snap)
        {
            transform.position = targetPos;
            lastAppliedPos = targetPos;
        }
        initialized = true;
    }

    private void Update()
    {
        if (!initialized) Awake();

        // CRITICAL: If another script (MinimapSystem, SelectionManager, etc.) moved transform.position directly,
        // adopt that position immediately so the camera NEVER snaps or gets stuck at its old location!
        if ((transform.position - lastAppliedPos).sqrMagnitude > 0.01f)
        {
            targetPos = ClampVector(transform.position);
            targetHeight = Mathf.Clamp(targetPos.y, minHeight, maxHeight);
            targetPos.y = targetHeight;
            lastAppliedPos = transform.position;
        }

        if (!SkipNextFrame)
        {
            HandleHomeHotkey();
            HandlePan();
            HandleMiddleMouseDrag();
            HandleZoom();
        }
        SkipNextFrame = false;

        targetPos.y = targetHeight;
        targetPos = ClampVector(targetPos);

        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        Vector3 next = Vector3.Lerp(transform.position, targetPos, 1f - Mathf.Exp(-panDamping * dt));
        transform.position = ClampVector(next);
        lastAppliedPos = transform.position;

        ApplyZoomPitch(transform.position.y, immediate: false);
    }

    private void HandleHomeHotkey()
    {
        if (!Input.GetKeyDown(KeyCode.H)) return;
        HomeSite[] homes = FindObjectsOfType<HomeSite>();
        for (int i = 0; i < homes.Length; i++)
        {
            if (homes[i] != null && homes[i].OwnerPlayerId == PlayerColorManager.LocalPlayerIndex)
            {
                FocusWorldPoint(homes[i].transform.position, snap: false);
                AudioManager.Instance?.PlayUIClick();
                return;
            }
        }
        SetCameraPosition(PlayerColorManager.LocalPlayerIndex);
    }

    private void HandlePan()
    {
        Vector3 move = Vector3.zero;
        if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow))    move += Vector3.forward;
        if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow))  move += Vector3.back;
        if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow))  move += Vector3.left;
        if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) move += Vector3.right;

        if (useEdgePan && Application.isFocused)
        {
            Vector2 m = Input.mousePosition;
            bool insideScreen = m.x > 1f && m.x < Screen.width - 1f &&
                                m.y > 1f && m.y < Screen.height - 1f;
            if (insideScreen)
            {
                if (m.x < edgePanThreshold)                 move += Vector3.left;
                if (m.x > Screen.width  - edgePanThreshold) move += Vector3.right;
                if (m.y < edgePanThreshold)                 move += Vector3.back;
                if (m.y > Screen.height - edgePanThreshold) move += Vector3.forward;
            }
        }

        if (move.sqrMagnitude > 0.001f)
        {
            float zoomScale = Mathf.Lerp(0.75f, 1.45f, Mathf.InverseLerp(minHeight, maxHeight, targetHeight));
            Vector3 forwardXZ = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            Vector3 rightXZ = Vector3.ProjectOnPlane(transform.right, Vector3.up).normalized;
            Vector3 worldDir = (forwardXZ * move.z + rightXZ * move.x).normalized;
            targetPos += worldDir * (panSpeed * zoomScale * Mathf.Min(Time.unscaledDeltaTime, 0.05f));
        }
    }

    private void HandleMiddleMouseDrag()
    {
        if (Input.GetMouseButtonDown(2))
        {
            lastMousePos = Input.mousePosition;
        }
        else if (Input.GetMouseButton(2))
        {
            Vector3 delta = Input.mousePosition - lastMousePos;
            lastMousePos = Input.mousePosition;
            float dragFactor = targetHeight * 0.0022f;
            Vector3 forwardXZ = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            Vector3 rightXZ = Vector3.ProjectOnPlane(transform.right, Vector3.up).normalized;
            targetPos -= (rightXZ * delta.x + forwardXZ * delta.y) * dragFactor;
        }
    }

    private void HandleZoom()
    {
        float scroll = Input.GetAxis("Mouse ScrollWheel");
        if (Mathf.Approximately(scroll, 0f)) return;
        targetHeight = Mathf.Clamp(targetHeight - scroll * zoomSpeed * 4.5f, minHeight, maxHeight);
    }

    private void ApplyZoomPitch(float currentHeight, bool immediate)
    {
        float t = Mathf.InverseLerp(minHeight, maxHeight, currentHeight);
        float desiredPitch = Mathf.Lerp(closePitchDeg, farPitchDeg, Mathf.SmoothStep(0f, 1f, t));
        Vector3 eul = transform.eulerAngles;
        Quaternion targetRot = Quaternion.Euler(desiredPitch, eul.y, 0f);
        if (immediate)
            transform.rotation = targetRot;
        else
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, 1f - Mathf.Exp(-zoomDamping * Mathf.Min(Time.unscaledDeltaTime, 0.05f)));
    }

    private Vector3 ClampVector(Vector3 pos)
    {
        if (MapBoundary.Instance == null) return pos;
        float limit = MapBoundary.Instance.CameraLimit + Mathf.Max(0f, edgeAccessPadding);
        pos.x = Mathf.Clamp(pos.x, -limit, limit);
        pos.z = Mathf.Clamp(pos.z, -limit, limit);
        return pos;
    }
}
