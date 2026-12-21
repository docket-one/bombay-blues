using BombayBlues.Platform;
using BombayBlues.UI;
using UnityEngine;

namespace BombayBlues.Input
{
    // Both hands' picking up, holding, triggering and throwing of BBGrabbables (design.md 6, the hand
    // interaction engine). A grip (BBGestures.Gesture.Grip) within k_GripReach of one takes it; a pinch
    // takes a small one within its PinchRadius of the pinch point, when PinchRouter routes the pinch to
    // a grab (BBHandPinch), so a button under the cursor always wins. Held, it follows the hand every frame
    // (the tracker's prediction already covers the camera's delay, so no smoothing lag is added), easing
    // into place over k_SnapSeconds when it's a prop that snaps to the grip. Curling the index while
    // gripping is the trigger. Let go, it keeps the hand's velocity over the last 100 ms; a hand lost for
    // k_LostSeconds drops what it held. A hand that holds something doesn't point (BBHandCursor.IsBusy).
    // Every grab, release and trigger is heard, and felt where the phone can (Haptics). Logs [Grab].
    [DefaultExecutionOrder(-90)]
    public class BBGrabber : MonoBehaviour
    {
        const float k_GripReach = 0.12f;
        const float k_SnapSeconds = 0.08f;
        const float k_LostSeconds = 0.3f;

        [SerializeField] BBGestures m_Gestures;

        sealed class Held
        {
            public BBGrabbable Item;
            public bool ByPinch;
            public Pose Offset;
            public Pose From;
            public float Since;
            public float LostSince = -1f;
            public bool WasKinematic;
        }

        readonly Held[] m_Held = new Held[2];
        readonly Collider[] m_Hits = new Collider[16];

        public static BBGrabber Instance { get; private set; }

        public bool IsHolding(int hand) => m_Held[hand] != null;

        void OnEnable()
        {
            Instance = this;
            BBGestures.Started += OnStarted;
            BBGestures.Ended += OnEnded;
            BBHandCursor.IsBusy = IsHolding;
        }

        void OnDisable()
        {
            BBGestures.Started -= OnStarted;
            BBGestures.Ended -= OnEnded;
            for (var i = 0; i < m_Held.Length; i++)
                Release(i, Vector3.zero);
            if (Instance == this)
                Instance = null;
            BBHandCursor.IsBusy = null;
        }

        // Whether a pinch by this hand now would take something (PinchRouter's canGrab).
        public bool CanPinchGrab(int hand) => !CardboardXR.Interaction.GazePointer.SystemInputActive && m_Held[hand] == null && Find(hand, byPinch: true) != null;

        // The pinch was routed to a grab: take what's in reach of the pinch point.
        public void GrabByPinch(int hand)
        {
            if (m_Held[hand] == null && Find(hand, byPinch: true) is { } item)
                Take(hand, item, byPinch: true);
        }

        void OnStarted(int hand, BBGestures.Gesture gesture)
        {
            if (CardboardXR.Interaction.GazePointer.SystemInputActive) return;
            if (gesture == BBGestures.Gesture.Grip && m_Held[hand] == null && Find(hand, byPinch: false) is { } item)
                Take(hand, item, byPinch: false);
            else if (gesture == BBGestures.Gesture.Fist && m_Held[hand] is { ByPinch: false, LostSince: < 0f } held && held.Item != null)
            {
                held.Item.RaiseTriggered(hand);
                Haptics.Tick();
            }
        }

        void OnEnded(int hand, BBGestures.Gesture gesture)
        {
            if (gesture == BBGestures.Gesture.Grip && m_Held[hand] is { ByPinch: false } && m_Gestures != null && m_Gestures.IsTracking(hand))
                Release(hand, m_Gestures.Velocity(hand));
        }

        void Update()
        {
            if (m_Gestures == null)
            {
                for (var i = 0; i < m_Held.Length; i++)
                    Release(i, Vector3.zero);
                return;
            }
            var now = Time.unscaledTime;
            for (var hand = 0; hand < m_Held.Length; hand++)
            {
                var held = m_Held[hand];
                if (held == null)
                    continue;
                if (held.Item == null)
                {
                    m_Held[hand] = null;
                    continue;
                }
                if (!m_Gestures.IsTracking(hand))
                {
                    if (held.LostSince < 0f)
                        held.LostSince = now;
                    if (now - held.LostSince > k_LostSeconds)
                        Release(hand, Vector3.zero);
                    continue;
                }
                // A missing hand isn't an intentional throw. Recheck the grip on return.
                bool open = held.ByPinch
                    ? m_Gestures.Feed == null || !m_Gestures.Feed.IsPinchingHand(hand)
                    : !m_Gestures.IsGrip(hand);
                if (open || (held.LostSince >= 0f && now - held.LostSince > k_LostSeconds))
                {
                    bool cancelled = held.LostSince >= 0f ||
                        (held.ByPinch && (!m_Gestures.Feed || !m_Gestures.Feed.Released(hand)));
                    Release(hand, cancelled ? Vector3.zero : m_Gestures.Velocity(hand));
                    continue;
                }
                held.LostSince = -1f;
                Follow(hand, held, now);
            }
        }

        Pose HandPose(int hand, bool byPinch)
        {
            var grip = m_Gestures.GripPose(hand);
            return byPinch ? new Pose(m_Gestures.Tracker.Hands[hand].PinchPoint, grip.rotation) : grip;
        }

        void Follow(int hand, Held held, float now)
        {
            var handPose = HandPose(hand, held.ByPinch);
            var target = new Pose(handPose.position + handPose.rotation * held.Offset.position, handPose.rotation * held.Offset.rotation);
            var t = held.Item.SnapToGrip ? Mathf.Clamp01((now - held.Since) / k_SnapSeconds) : 1f;
            var eased = BBEase.EaseOut(t);
            var position = Vector3.Lerp(held.From.position, target.position, eased);
            var rotation = Quaternion.Slerp(held.From.rotation, target.rotation, eased);
            var body = held.Item.Body;
            if (body != null)
            {
                body.MovePosition(position);
                body.MoveRotation(rotation);
            }
            held.Item.transform.SetPositionAndRotation(position, rotation);
        }

        // The nearest free thing in reach of the hand's grip (or its pinch point, for small things).
        BBGrabbable Find(int hand, bool byPinch)
        {
            if (m_Gestures == null || !m_Gestures.IsTracking(hand))
                return null;
            var handPose = HandPose(hand, byPinch);
            var count = Physics.OverlapSphereNonAlloc(handPose.position, byPinch ? 0.08f : k_GripReach, m_Hits,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
            BBGrabbable best = null;
            var bestDistance = float.MaxValue;
            for (var i = 0; i < count; i++)
            {
                var item = m_Hits[i].GetComponentInParent<BBGrabbable>();
                if (item == null || item.IsHeld || (byPinch && item.PinchRadius <= 0f))
                    continue;
                var distance = Vector3.Distance(m_Hits[i].ClosestPoint(handPose.position), handPose.position);
                if (byPinch && distance > item.PinchRadius)
                    continue;
                if (distance < bestDistance)
                {
                    best = item;
                    bestDistance = distance;
                }
            }
            return best;
        }

        void Take(int hand, BBGrabbable best, bool byPinch)
        {
            var handPose = HandPose(hand, byPinch);
            var itemTransform = best.transform;
            var offset = best.SnapToGrip
                ? best.GripOffset
                : new Pose(Quaternion.Inverse(handPose.rotation) * (itemTransform.position - handPose.position),
                    Quaternion.Inverse(handPose.rotation) * itemTransform.rotation);
            var held = new Held
            {
                Item = best,
                ByPinch = byPinch,
                Offset = offset,
                From = new Pose(itemTransform.position, itemTransform.rotation),
                Since = Time.unscaledTime,
            };
            if (best.Body != null)
            {
                held.WasKinematic = best.Body.isKinematic;
                best.Body.isKinematic = true;
            }
            m_Held[hand] = held;
            best.Hand = hand;
            best.RaiseGrabbed(hand);
            BBSound.Play(BBSound.Event.Select, itemTransform.position);
            Haptics.Tick();
            Debug.Log($"[Grab] Hand {hand + 1} took {best.name} by {(byPinch ? "pinch" : "grip")}");
        }

        void Release(int hand, Vector3 velocity)
        {
            var held = m_Held[hand];
            m_Held[hand] = null;
            if (held?.Item == null)
                return;
            var item = held.Item;
            item.Hand = -1;
            if (item.Body != null)
            {
                item.Body.isKinematic = held.WasKinematic;
                if (!item.Body.isKinematic)
                    item.Body.linearVelocity = velocity;
            }
            item.RaiseReleased(hand, velocity);
            Debug.Log($"[Grab] Hand {hand + 1} let go of {item.name} at {velocity.magnitude:F2} m/s");
        }
    }
}
