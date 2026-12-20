using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CardboardXR.Interaction
{
    // Cardboard's gaze input. A ray from the middle of the head picks what the user looks at, and a
    // screen tap, which is what a viewer's button does, clicks it. Targets get the standard UI pointer
    // events (enter, exit, down, up and click), so Buttons on world-space canvases with a GazeCanvas
    // work, and so do colliders with handlers such as GazeHighlight. A tap that lands on screen-space
    // UI goes to that UI instead. Holding the tap invokes OnHold instead of clicking; the calibration
    // scene recenters with it. Real surfaces, such as detected planes, don't hide world-space UI or
    // clickable objects behind them: in VR those are seen and the surfaces aren't, and in passthrough
    // they draw over the surfaces. Other virtual things behind a real surface, like a virtual room's
    // walls, stay hidden, so the surface can still be pointed at. Another ray, such as a tracked
    // hand's, can point instead of the head (RayOverride).
    public class GazePointer : MonoBehaviour
    {
        [SerializeField] GazeReticle m_Reticle;
        [Tooltip("Invoked when the screen is held instead of tapped.")]
        [SerializeField] UnityEvent m_OnHold = new();
        [SerializeField] float m_MaxDistance = 20f;
        [SerializeField] LayerMask m_PhysicsMask = Physics.DefaultRaycastLayers;
        [Tooltip("Layers of real surfaces, which don't hide world-space UI or clickable objects behind them.")]
        [SerializeField] LayerMask m_RealSurfaceMask;
        [SerializeField] float m_HoldSeconds = 1f;

        static readonly List<RaycastResult> s_ScreenHits = new();
        static readonly RaycastHit[] s_Hits = new RaycastHit[16];

        PointerEventData m_EventData;
        PointerEventData m_ScreenEventData;
        GameObject m_Target;
        GameObject m_Pressed;
        bool m_Held;
        bool m_ClickCancelled;
        bool m_TapOnScreenUi;
        float m_PressTime;

        public UnityEvent OnHold => m_OnHold;

        public LayerMask RealSurfaceMask
        {
            get => m_RealSurfaceMask;
            set => m_RealSurfaceMask = value;
        }

        // What the gaze is on: a collider's GameObject or a Graphic's, or null.
        // The system menu owns the pointer while open. Never aim through
        // its empty space or dispatch its closing key to the underlying app.
        public static System.Func<Transform> SystemPanel;
        static int consumedFrame = -1;
        public static void ConsumeSystemInput() => consumedFrame = Time.frameCount;
        public static bool SystemInputActive => consumedFrame == Time.frameCount || SystemPanel?.Invoke() != null;

        public static bool AllowedByPanel(GameObject target, Transform panel) =>
            !panel || (target && target.transform.IsChildOf(panel));
        public bool TrialInputBlocked { get; private set; }

        public void BlockTrialInput(bool blocked)
        {
            TrialInputBlocked = blocked;
            if (!blocked) return;
            CancelPress();
            SetTarget(null, default);
        }

        public GameObject Target => AllowedByPanel(m_Target,SystemPanel?.Invoke()) ? m_Target : null;

        // The distance to the target along the ray, or the maximum distance when there's none.
        public float TargetDistance { get; private set; }


        public GazeReticle Reticle => m_Reticle;

        // A ray to point with instead of the head's forward line.
        public Ray? RayOverride { get; set; }

        PointerEventData EventData =>
            m_EventData ??= new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };

        void OnDisable()
        {
            Release(click: false);
            SetTarget(null, default);
        }

        void Update()
        {
            UpdateGaze();
            UpdateTrigger();
        }

        // Finds what the head points at, sends enter and exit events when that changes, and moves the
        // reticle onto it.
        public void UpdateGaze()
        {
            var ray = RayOverride ?? new Ray(transform.position, transform.forward);
            var found = Raycast(ray, out var result);
            SetTarget(found ? result.gameObject : null, result);
            TargetDistance = found ? result.distance : m_MaxDistance;
            if (m_Reticle == null)
                return;
            // The reticle sits on the head's forward line, so it hides while another ray points.
            var showReticle = !RayOverride.HasValue;
            if (m_Reticle.gameObject.activeSelf != showReticle)
                m_Reticle.gameObject.SetActive(showReticle);
            m_Reticle.SetTarget(TargetDistance, IsInteractive(m_Target));
        }

        // What a ray would hit, without changing the target: the hand cursor tries rays around its own
        // to find a nearby control to settle on (sticky targets).
        public bool Peek(Ray ray, out GameObject target, out float distance)
        {
            var found = Raycast(ray, out var result);
            target = found ? result.gameObject : null;
            distance = found ? result.distance : m_MaxDistance;
            return found;
        }

        // Presses the target, as the viewer's button touching the screen does.
        public void TriggerDown()
        {
            if (TrialInputBlocked || m_Held || !AllowedByPanel(m_Target,SystemPanel?.Invoke()))
                return;

            m_Held = true;
            m_ClickCancelled = false;
            m_PressTime = Time.unscaledTime;
            var eventData = EventData;
            eventData.eligibleForClick = true;
            eventData.pointerPressRaycast = eventData.pointerCurrentRaycast;
            eventData.rawPointerPress = m_Target;
            // Like the UI input modules: the press goes to the nearest down handler up the hierarchy,
            // or else to the click handler.
            m_Pressed = null;
            if (m_Target != null)
            {
                m_Pressed = ExecuteEvents.ExecuteHierarchy(m_Target, eventData, ExecuteEvents.pointerDownHandler);
                if (m_Pressed == null)
                    m_Pressed = ExecuteEvents.GetEventHandler<IPointerClickHandler>(m_Target);
            }
            eventData.pointerPress = m_Pressed;
            Debug.Log($"[Gaze] Pressed {(m_Target != null ? m_Target.name : "nothing")} {TargetDistance:F2} m away");
        }

        // Releases the press, and clicks if the gaze is still on what was pressed.
        public void TriggerUp() => Release(click: true);
        public void CancelPress() => Release(click: false);

        GameObject dwelling;
        Vector3 anchor;
        float started;
        Vector3? dwellLock;

        // Keep the lock across fades and replacement canvases. Button presses still work.
        public void RequireNewAim()
        {
            dwellLock = transform.forward;
            dwelling = null;
            if (m_Reticle) m_Reticle.DwellProgress = 0;
        }

        public bool WaitingForNewAim => dwellLock.HasValue;
        public static float DwellSeconds
        {
            get => Mathf.Clamp(PlayerPrefs.GetFloat("BB.Dwell", 1.8f), 1.2f, 3f);
            set => PlayerPrefs.SetFloat("BB.Dwell", Mathf.Clamp(value, 1.2f, 3f));
        }

        // Require a stable fixation. A changed label on a held button must not fire twice.
        public void Dwell(bool enabledForMode)
        {
            if (m_Reticle) m_Reticle.DwellProgress = 0;
            if (dwellLock.HasValue)
            {
                if (!enabledForMode || Vector3.Angle(dwellLock.Value, transform.forward) < 2f) return;
                dwellLock = null;
            }
            var target = enabledForMode && !m_Held && IsInteractive(m_Target)
                ? ExecuteEvents.GetEventHandler<IPointerClickHandler>(m_Target) : null;
            if (target != dwelling || !target)
            {
                dwelling = target;
                started = Time.unscaledTime;
                anchor = transform.forward;
                return;
            }
            if (Vector3.Angle(anchor, transform.forward) > 1.3f)
            {
                started = Time.unscaledTime;
                anchor = transform.forward;
                return;
            }
            float delay = DwellSeconds;
            if (target.name is "Remove" or "App" or "Allow" or "Share" or "Delete" or "Action" or "Record")
                delay = Mathf.Max(delay, 3f);
            if (target.name == "Home" || target.name.EndsWith(" Home", System.StringComparison.Ordinal) ||
                target.name is "Exit" or "Leave" or "Return home")
                delay = Mathf.Max(delay, 3f);
            float progress = Mathf.Clamp01((Time.unscaledTime - started) / delay);
            if (m_Reticle) m_Reticle.DwellProgress = progress;
            if (progress >= 1f)
            {
                RequireNewAim();
                Debug.Log("[Gaze] Dwell selection");
                TryControllerClick();
            }
        }

        // One gamepad click uses the same press/target checks, but never releases a hand or viewer press.
        public bool TryControllerClick()
        {
            if (!isActiveAndEnabled || m_Held || Target == null)
                return false;
            TriggerDown();
            TriggerUp();
            return true;
        }

        void Release(bool click)
        {
            if (!m_Held)
                return;

            m_Held = false;
            var eventData = EventData;
            if (m_Pressed != null)
                ExecuteEvents.Execute(m_Pressed, eventData, ExecuteEvents.pointerUpHandler);

            var clickHandler = Target != null ? ExecuteEvents.GetEventHandler<IPointerClickHandler>(m_Target) : null;
            if (click && !m_ClickCancelled && eventData.eligibleForClick && m_Pressed != null && m_Pressed == clickHandler)
            {
                ExecuteEvents.Execute(clickHandler, eventData, ExecuteEvents.pointerClickHandler);
                Debug.Log($"[Gaze] Clicked {clickHandler.name}");
            }

            eventData.eligibleForClick = false;
            eventData.pointerPress = null;
            eventData.rawPointerPress = null;
            m_Pressed = null;
            // Pressing a Button selects it, which would keep it tinted after the gaze moves on.
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(null);
        }

        void UpdateTrigger()
        {
            var pointer = Pointer.current;
            if (pointer == null)
                return;

            if (pointer.press.wasPressedThisFrame)
            {
                m_TapOnScreenUi = IsOverScreenUi(pointer.position.ReadValue());
                if (!m_TapOnScreenUi)
                    TriggerDown();
            }

            if (m_Held && !m_ClickCancelled && Time.unscaledTime - m_PressTime >= m_HoldSeconds)
            {
                // A hold replaces the click.
                m_ClickCancelled = true;
                m_OnHold.Invoke();
                Debug.Log("[Gaze] Held");
            }

            if (pointer.press.wasReleasedThisFrame && !m_TapOnScreenUi)
                TriggerUp();
        }

        // The nearest collider or GazeCanvas graphic along the ray, except that a real surface doesn't
        // hide a graphic or clickable object behind it.
        bool Raycast(Ray ray, out RaycastResult result)
        {
            result = default;
            if (TrialInputBlocked) return false;
            // How far away a graphic can be and still be hit.
            var canvasReach = m_MaxDistance;
            var panel = SystemPanel?.Invoke();
            if (!panel && PhysicsRaycast(ray, out var hit))
            {
                if (!IsRealSurface(hit.collider))
                    canvasReach = hit.distance;
                result = new RaycastResult
                {
                    gameObject = hit.collider.gameObject,
                    distance = hit.distance,
                    worldPosition = hit.point,
                    worldNormal = hit.normal,
                };
            }

            var canvases = GazeCanvas.Active;
            for (var i = 0; i < canvases.Count; i++)
            {
                if (panel && !canvases[i].transform.IsChildOf(panel)) continue;
                if (!canvases[i].Raycast(ray, canvasReach, out var graphic, out var distance))
                    continue;
                canvasReach = distance;
                result = new RaycastResult
                {
                    gameObject = graphic.gameObject,
                    distance = distance,
                    worldPosition = ray.GetPoint(distance),
                    worldNormal = -graphic.transform.forward,
                };
            }

            return result.gameObject != null;
        }

        // The nearest collider along the ray, or, if that's a real surface, the nearest clickable
        // virtual object behind it if there is one.
        bool PhysicsRaycast(Ray ray, out RaycastHit hit)
        {
            hit = default;
            var count = Physics.RaycastNonAlloc(ray, s_Hits, m_MaxDistance, m_PhysicsMask, QueryTriggerInteraction.Ignore);
            var nearest = -1;
            var nearestClickable = -1;
            for (var i = 0; i < count; i++)
            {
                if (nearest < 0 || Nearer(s_Hits[i], s_Hits[nearest]))
                    nearest = i;
                if (!IsRealSurface(s_Hits[i].collider) && IsInteractive(s_Hits[i].collider.gameObject) &&
                    (nearestClickable < 0 || s_Hits[i].distance < s_Hits[nearestClickable].distance))
                    nearestClickable = i;
            }
            if (nearest < 0)
                return false;

            hit = s_Hits[IsRealSurface(s_Hits[nearest].collider) && nearestClickable >= 0 ? nearestClickable : nearest];
            return true;
        }

        bool IsRealSurface(Collider collider) => (m_RealSurfaceMask.value & (1 << collider.gameObject.layer)) != 0;

        // Hits this close along the ray, in meters, count as level, and a real surface wins among
        // them. The virtual room's floor is lined up with the detected one, so the two are coplanar,
        // and which was nearer changed from frame to frame on rounding alone: every change sent exit
        // and enter events, and the floor's highlight flickered. Centimeters, not millimeters, since
        // at a shallow angle a few millimeters
        // between the floors becomes centimeters along the ray.
        const float k_LevelDistance = 0.05f;

        bool Nearer(RaycastHit a, RaycastHit b)
        {
            if (Mathf.Abs(a.distance - b.distance) <= k_LevelDistance && IsRealSurface(a.collider) != IsRealSurface(b.collider))
                return IsRealSurface(a.collider);
            return a.distance < b.distance;
        }

        // Like BaseInputModule.HandlePointerExitAndEnter: objects the gaze left get exit events and
        // the new ones get enter events, up to the ancestor they share.
        void SetTarget(GameObject target, RaycastResult result)
        {
            var eventData = EventData;
            eventData.pointerCurrentRaycast = result;
            if (target == m_Target)
                return;

            var shared = SharedAncestor(m_Target, target);
            for (var t = m_Target != null ? m_Target.transform : null; t != null && t != shared; t = t.parent)
                ExecuteEvents.Execute(t.gameObject, eventData, ExecuteEvents.pointerExitHandler);

            m_Target = target;
            eventData.pointerEnter = target;
            for (var t = target != null ? target.transform : null; t != null && t != shared; t = t.parent)
                ExecuteEvents.Execute(t.gameObject, eventData, ExecuteEvents.pointerEnterHandler);
        }

        static Transform SharedAncestor(GameObject a, GameObject b)
        {
            if (a == null || b == null)
                return null;
            for (var t = a.transform; t != null; t = t.parent)
            {
                if (b.transform.IsChildOf(t))
                    return t;
            }
            return null;
        }

        // Whether clicking the target would do something, which grows the reticle into a ring.
        public static bool IsInteractive(GameObject target)
        {
            if (target == null)
                return false;
            var handler = ExecuteEvents.GetEventHandler<IPointerClickHandler>(target);
            if (handler == null)
                return false;
            return !handler.TryGetComponent<Selectable>(out var selectable) || selectable.IsInteractable();
        }

        // Screen-space UI, such as the viewer setup button, takes taps before the gaze does.
        bool IsOverScreenUi(Vector2 position)
        {
            var eventSystem = EventSystem.current;
            if (eventSystem == null)
                return false;
            m_ScreenEventData ??= new PointerEventData(eventSystem);
            m_ScreenEventData.position = position;
            // World-space canvases have no GraphicRaycaster, so only screen-space UI can be hit.
            eventSystem.RaycastAll(m_ScreenEventData, s_ScreenHits);
            return s_ScreenHits.Count > 0;
        }
    }
}
