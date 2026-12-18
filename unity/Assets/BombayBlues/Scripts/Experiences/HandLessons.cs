using System.Collections;
using BombayBlues.Input;
using BombayBlues.UI;
using CardboardXR.Demos;
using CardboardXR.Hands;
using CardboardXR.Interaction;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace BombayBlues.Experiences
{
    // Hand lessons (design.md 8, step 9; founder, 9 Dec: "the gestures are not clear to me"): every hand
    // gesture, one at a time. A ghost hand loops the gesture beside your own hand, the card says what it
    // does, and you practise it on a live target until it works (twice, or once for recenter). A success
    // shows sparks and plays the success sound, then the next lesson starts. Skip is always there, and
    // Leave goes home. Opened from Quick settings → Gestures; onboarding will run the same lessons.
    // "Point to press a near button" joins when direct touch (R8.3) is built: a lesson for a gesture
    // that does nothing yet would only confuse. Logs [Lessons].
    public class HandLessons : Demo, IPinchHandler
    {
        public const string Id = "hand-lessons";

        enum Kind { Aim, Pinch, Drag, GripFist, PalmUp, PalmHold, ThumbsUp, Swipe, DoublePinch }

        sealed class Lesson
        {
            public Kind Kind;
            public string Title;
            public string Body;
            public int Times;
            public float Period;
        }

        static readonly Lesson[] k_Lessons =
        {
            new() { Kind = Kind.Aim, Title = "Your hand is the pointer", Times = 1, Period = 3.2f,
                Body = "Raise your hand in front of you. The cursor sits just above it, and moves as your hand moves. Point it at the orb." },
            new() { Kind = Kind.Pinch, Title = "Pinch to select", Times = 2, Period = 2f,
                Body = "Touch your thumb and index fingertips together, then open. Pinch with the cursor on the orb." },
            new() { Kind = Kind.Drag, Title = "Pinch and drag", Times = 2, Period = 3.2f,
                Body = "Pinch the orb and keep your fingers together while you move your hand. Open over the ring to drop. You can move a menu this way too." },
            new() { Kind = Kind.GripFist, Title = "Grip, then squeeze", Times = 2, Period = 3.2f,
                Body = "Curl your middle, ring and little fingers to hold a prop like the blaster. Make a fist to fire. Grip a blank panel edge to move it and squeeze to let go." },
            new() { Kind = Kind.PalmUp, Title = "Palm toward you", Times = 2, Period = 3f,
                Body = "Turn your palm toward your face, then away. A menu button appears by your thumb: pinch it any time for Home and Quick settings." },
            new() { Kind = Kind.PalmHold, Title = "Hold your palm to recenter", Times = 1, Period = 3f,
                Body = "Keep your palm toward you and hold it still. A ring fills for 2 seconds, then everything turns to face you." },
            new() { Kind = Kind.ThumbsUp, Title = "Thumbs up", Times = 2, Period = 2.4f,
                Body = "Make a fist with your thumb pointing up and hold it a moment. Use it over paused Cinema controls to resume or on an installed app’s details to open it." },
            new() { Kind = Kind.Swipe, Title = "Swipe", Times = 2, Period = 2.2f,
                Body = "Sweep an open hand quickly to the side. It turns to the next or previous page, photo or track." },
            new() { Kind = Kind.DoublePinch, Title = "Double pinch", Times = 2, Period = 2.4f,
                Body = "Pinch twice, quickly. On a blank area of a window, this enlarges and centres it. Repeat to restore." },
        };

        const float k_HoverSeconds = 0.5f;
        const float k_DropRadius = 0.13f;
        const float k_NextDelay = 1f;
        const float k_OrbDistance = 1.3f;
        const float k_OrbPitch = -10f;
        const float k_RingSide = 0.36f;

        [SerializeField] BBGhostHand m_Ghost;
        [SerializeField] Transform m_Orb;
        [SerializeField] Transform m_Ring;
        [SerializeField] Material m_SparkMaterial;

        CoreServices m_Core;
        BBHandCursor m_Cursor;
        Vector3 m_Center;
        float m_Yaw;
        Quaternion m_Turn;
        int m_Index;
        int m_Done;
        float m_Hover;
        float m_LessonStart;
        bool m_Finished;
        bool m_Dragging;
        float m_RingSign = 1f;
        Vector3 m_OrbHome;
        Coroutine m_Next;

        RectTransform m_Card;
        TMP_Text m_Step;
        TMP_Text m_Title;
        TMP_Text m_Body;
        TMP_Text m_Progress;
        BBButton m_Skip;
        BBButton m_Leave;

        Lesson Current => k_Lessons[m_Index];

        public override void OnDemoEnter(CoreServices core)
        {
            m_Core = core;
            m_Cursor = FindAnyObjectByType<BBHandCursor>();
            m_Center = core.Head.position;
            m_Yaw = core.Head.eulerAngles.y;
            m_Turn = Quaternion.Euler(0f, m_Yaw, 0f);
            m_OrbHome = m_Center + Quaternion.Euler(-k_OrbPitch, m_Yaw, 0f) * Vector3.forward * k_OrbDistance;
            m_Orb.gameObject.AddComponent<Orb>().Owner = this;
            BuildCard();
            PinchRouter.Handler = this;
            BBGestures.Started += OnGesture;
            BBHandEvents.PalmShown += OnPalmShown;
            BBHandEvents.Recentered += OnRecentered;
            Begin(0);
        }

        public override void OnDemoExit(CoreServices core)
        {
            StopAllCoroutines();
            BBGestures.Started -= OnGesture;
            BBHandEvents.PalmShown -= OnPalmShown;
            BBHandEvents.Recentered -= OnRecentered;
        }

        void BuildCard()
        {
            var size = new Vector2(540f, 280f);
            m_Card = BB.Canvas("Lesson", transform, size, 1.7f, BBTheme.SurfaceContainer, BBTheme.k_ShapePanel);
            m_Card.gameObject.AddComponent<GazeCanvas>();
            m_Step = BB.Text("Step", m_Card, "", BBTheme.Type.Caption, new Vector2(0f, 108f), new Vector2(size.x - 48f, 20f),
                BBTheme.OnSurfaceVariant);
            m_Title = BB.Text("Title", m_Card, "", BBTheme.Type.Title1, new Vector2(0f, 74f), new Vector2(size.x - 48f, 44f));
            m_Body = BB.Text("Body", m_Card, "", BBTheme.Type.Body, new Vector2(0f, 4f), new Vector2(size.x - 56f, 92f),
                BBTheme.OnSurfaceVariant);
            m_Progress = BB.Text("Progress", m_Card, "", BBTheme.Type.Callout, new Vector2(0f, -62f), new Vector2(size.x - 48f, 24f),
                BBTheme.AccentText);
            m_Leave = BB.Button("Leave", m_Card, "Leave", BBButton.Variant.Text, new Vector2(-150f, -108f), Leave, "home", 160f);
            m_Skip = BB.Button("Skip", m_Card, "Skip", BBButton.Variant.Tonal, new Vector2(150f, -108f), Skip, "chevron-right", 160f);
            var direction = Quaternion.Euler(-12f, m_Yaw, 0f) * Vector3.forward;
            m_Card.SetPositionAndRotation(m_Center + direction * 1.7f, Quaternion.LookRotation(direction, Vector3.up));
        }

        void Begin(int index)
        {
            m_Index = index;
            m_Done = 0;
            m_Hover = 0f;
            m_Dragging = false;
            m_Finished = false;
            m_LessonStart = Time.unscaledTime;
            m_Next = null;
            var lesson = Current;
            m_Step.text = $"Lesson {index + 1} of {k_Lessons.Length}";
            m_Title.text = lesson.Title;
            m_Body.text = lesson.Body;
            m_Skip.Text = index + 1 < k_Lessons.Length ? "Skip" : "Finish";
            var orb = lesson.Kind is Kind.Aim or Kind.Pinch or Kind.Drag;
            m_Orb.gameObject.SetActive(orb);
            m_Orb.position = m_OrbHome;
            m_Ring.gameObject.SetActive(lesson.Kind == Kind.Drag);
            PlaceRing();
            m_Ghost.Shown = true;
            Debug.Log($"[Lessons] Lesson {index + 1}: {lesson.Title}");
        }

        void Finish()
        {
            m_Finished = true;
            m_Orb.gameObject.SetActive(false);
            m_Ring.gameObject.SetActive(false);
            m_Ghost.Shown = false;
            m_Step.text = "Done";
            m_Title.text = "You know every gesture";
            m_Body.text = "Find these lessons again in Quick settings, under Gestures. Palm toward you and pinch opens Quick settings.";
            m_Progress.text = "";
            m_Skip.Text = "Again";
            m_Leave.Text = "Home";
            BBSound.Play(BBSound.Event.Success, m_Card.position);
            Debug.Log("[Lessons] All lessons done");
        }

        void Skip()
        {
            if (m_Finished)
            {
                m_Leave.Text = "Leave";
                Begin(0);
                return;
            }
            if (m_Next != null)
                StopCoroutine(m_Next);
            Debug.Log($"[Lessons] Skipped lesson {m_Index + 1}");
            if (m_Index + 1 < k_Lessons.Length)
                Begin(m_Index + 1);
            else
                Finish();
        }

        void Leave() => m_Core.Demos.ExitToLobby();

        void Update()
        {
            if (m_Card == null || m_Finished)
                return;
            var t = (Time.unscaledTime - m_LessonStart) % Current.Period;
            AnimateGhost(Current.Kind, t);

            var handSeen = m_Cursor != null && m_Cursor.IsActive;
            m_Progress.text = m_Next != null ? "Nice!"
                : !handSeen ? "Raise your hand in front of the phone's camera"
                : Current.Times > 1 ? $"{m_Done} of {Current.Times} done" : "";

            if (Current.Kind == Kind.Aim && m_Next == null)
            {
                var on = handSeen && m_Core.Gaze.Target == m_Orb.gameObject;
                m_Hover = on ? m_Hover + Time.unscaledDeltaTime : 0f;
                if (m_Hover >= k_HoverSeconds)
                    Succeed(m_Orb.position);
            }
            if (Current.Kind is Kind.Aim or Kind.Pinch or Kind.Drag)
            {
                var hovered = m_Core.Gaze.Target == m_Orb.gameObject || m_Dragging;
                var scale = Mathf.MoveTowards(m_Orb.localScale.x, hovered ? 1.15f : 1f, Time.unscaledDeltaTime * 2f);
                m_Orb.localScale = Vector3.one * scale;
            }
            if (m_Dragging && m_Cursor != null && m_Cursor.TryGetAim(m_Cursor.CursorHand, out var ray))
            {
                var to = ray.origin + ray.direction * k_OrbDistance;
                m_Orb.position = Vector3.Lerp(m_Orb.position, to, 1f - Mathf.Exp(-Time.unscaledDeltaTime / 0.05f));
            }
        }

        // The ghost hand beside where your own hand rests: a little left of centre, below the orb.
        void AnimateGhost(Kind kind, float t)
        {
            var forward = m_Turn * Vector3.forward;
            var right = m_Turn * Vector3.right;
            var place = m_Center + m_Turn * new Vector3(-0.17f, -0.2f, 0.5f);
            // Fingers ahead and a little up, the back of the hand up and turned out: a hand about to point.
            var ready = Quaternion.LookRotation(m_Turn * new Vector3(0f, 0.35f, 1f), m_Turn * new Vector3(-0.45f, 1f, -0.3f));
            var palmToYou = Quaternion.LookRotation(Vector3.up, forward);
            var backToYou = Quaternion.LookRotation(Vector3.up, -forward);
            var shape = BBGhostHand.Shape.Relaxed;
            var rotation = ready;
            switch (kind)
            {
                case Kind.Aim:
                    place += right * (0.07f * Mathf.Sin(t / Current.Period * Mathf.PI * 2f));
                    break;
                case Kind.Pinch:
                    shape = BBGhostHand.Shape.Lerp(BBGhostHand.Shape.Relaxed, BBGhostHand.Shape.Pinched,
                        Keys(t, 0f, 0f, 0.6f, 0f, 0.85f, 1f, 1.25f, 1f, 1.5f, 0f));
                    break;
                case Kind.Drag:
                    shape = BBGhostHand.Shape.Lerp(BBGhostHand.Shape.Relaxed, BBGhostHand.Shape.Pinched,
                        Keys(t, 0f, 0f, 0.5f, 0f, 0.75f, 1f, 2.2f, 1f, 2.45f, 0f));
                    place += right * Keys(t, 0f, -0.07f, 0.8f, -0.07f, 2f, 0.08f, 2.6f, 0.08f, 3.2f, -0.07f);
                    break;
                case Kind.GripFist:
                    var grip = BBGhostHand.Shape.Lerp(BBGhostHand.Shape.Relaxed, BBGhostHand.Shape.Grip,
                        Keys(t, 0f, 0f, 0.5f, 0f, 0.8f, 1f, 2.6f, 1f, 2.9f, 0f));
                    shape = BBGhostHand.Shape.Lerp(grip, BBGhostHand.Shape.Fist, Keys(t, 0f, 0f, 1.2f, 0f, 1.4f, 1f, 1.9f, 1f, 2.1f, 0f));
                    break;
                case Kind.PalmUp:
                    shape = BBGhostHand.Shape.Open;
                    rotation = Quaternion.AngleAxis(Keys(t, 0f, 0f, 0.6f, 0f, 1.3f, 180f, 2.3f, 180f, 2.9f, 0f), Vector3.up) * backToYou;
                    place += Vector3.up * 0.1f;
                    break;
                case Kind.PalmHold:
                    shape = BBGhostHand.Shape.Open;
                    rotation = palmToYou;
                    place += Vector3.up * 0.1f;
                    break;
                case Kind.ThumbsUp:
                    shape = BBGhostHand.Shape.Lerp(BBGhostHand.Shape.Relaxed, BBGhostHand.Shape.ThumbUp,
                        Keys(t, 0f, 0f, 0.5f, 0f, 0.9f, 1f, 2f, 1f, 2.3f, 0f));
                    // The back of the hand to the right, so the thumb points up.
                    rotation = Quaternion.LookRotation(forward, right);
                    break;
                case Kind.Swipe:
                    shape = BBGhostHand.Shape.Open;
                    // Fingers up, the palm facing the way it sweeps.
                    rotation = Quaternion.LookRotation(Vector3.up, right);
                    place += Vector3.up * 0.08f + right * Keys(t, 0f, 0.1f, 0.5f, 0.1f, 0.75f, -0.12f, 1.3f, -0.12f, 2.2f, 0.1f);
                    break;
                case Kind.DoublePinch:
                    shape = BBGhostHand.Shape.Lerp(BBGhostHand.Shape.Relaxed, BBGhostHand.Shape.Pinched,
                        Keys(t, 0f, 0f, 0.5f, 0f, 0.62f, 1f, 0.75f, 1f, 0.87f, 0f, 1f, 0f, 1.12f, 1f, 1.25f, 1f, 1.37f, 0f));
                    break;
            }
            m_Ghost.Place(place, rotation);
            m_Ghost.Pose(shape);
        }

        // A value from (time, value) keys, eased in and out between them, held after the last.
        public static float Keys(float t, params float[] keys)
        {
            if (t <= keys[0])
                return keys[1];
            for (var i = 2; i < keys.Length; i += 2)
            {
                if (t > keys[i])
                    continue;
                var span = keys[i] - keys[i - 2];
                var u = span > 0f ? Mathf.SmoothStep(0f, 1f, (t - keys[i - 2]) / span) : 1f;
                return Mathf.Lerp(keys[i - 1], keys[i + 1], u);
            }
            return keys[^1];
        }

        void Succeed(Vector3 at)
        {
            if (m_Next != null || m_Finished)
                return;
            m_Done++;
            BBSparks.Burst(transform, at, BBTheme.Primary, 36, m_SparkMaterial);
            BBSound.Play(BBSound.Event.Success, at);
            Debug.Log($"[Lessons] {Current.Title}: {m_Done} of {Current.Times}");
            if (m_Done >= Current.Times)
                m_Next = StartCoroutine(NextAfterDelay());
            else if (Current.Kind == Kind.Drag)
                m_Orb.position = m_OrbHome;
        }

        IEnumerator NextAfterDelay()
        {
            yield return new WaitForSecondsRealtime(k_NextDelay);
            m_Next = null;
            if (m_Index + 1 < k_Lessons.Length)
                Begin(m_Index + 1);
            else
                Finish();
        }

        // Where the sparks for a hand gesture go: just under the card, where the eye already is.
        Vector3 CardFoot => m_Card.position + Vector3.down * 0.3f;

        void OnGesture(int hand, BBGestures.Gesture gesture)
        {
            if (m_Finished)
                return;
            var kind = Current.Kind;
            if ((kind == Kind.GripFist && gesture == BBGestures.Gesture.Fist)
                || (kind == Kind.ThumbsUp && gesture == BBGestures.Gesture.ThumbsUp)
                || (kind == Kind.Swipe && gesture is BBGestures.Gesture.SwipeLeft or BBGestures.Gesture.SwipeRight)
                || (kind == Kind.DoublePinch && gesture == BBGestures.Gesture.DoublePinch))
                Succeed(CardFoot);
        }

        void OnPalmShown()
        {
            if (!m_Finished && Current.Kind == Kind.PalmUp)
                Succeed(CardFoot);
        }

        void OnRecentered()
        {
            if (!m_Finished && Current.Kind == Kind.PalmHold)
                Succeed(CardFoot);
        }

        void OnOrbClicked()
        {
            if (!m_Finished && Current.Kind == Kind.Pinch)
                Succeed(m_Orb.position);
        }

        // Drag: a hand pinch that starts on the orb holds it until the fingers open.
        public bool TryBeginPinch(GameObject gazeTarget, PinchSource source)
        {
            if (m_Finished || Current.Kind != Kind.Drag || m_Next != null || gazeTarget != m_Orb.gameObject || source != PinchSource.Hand)
                return false;
            m_Dragging = true;
            BBSound.Play(BBSound.Event.Select, m_Orb.position);
            return true;
        }

        public void EndPinch()
        {
            if (!m_Dragging)
                return;
            m_Dragging = false;
            if (Vector3.Distance(m_Orb.position, m_Ring.position) <= k_DropRadius)
            {
                m_Orb.position = m_Ring.position;
                Succeed(m_Ring.position);
                m_RingSign = -m_RingSign;
                if (m_Next == null)
                    PlaceRing();
            }
        }

        void PlaceRing()
        {
            var direction = (m_OrbHome - m_Center).normalized;
            m_Ring.SetPositionAndRotation(m_OrbHome + m_Turn * Vector3.right * (k_RingSide * m_RingSign),
                Quaternion.LookRotation(direction, Vector3.up));
        }

        // The orb's click: a pinch with the cursor on it (PinchRouter's click route).
        sealed class Orb : MonoBehaviour, IPointerClickHandler
        {
            public HandLessons Owner;

            public void OnPointerClick(PointerEventData eventData) => Owner.OnOrbClicked();
        }
    }
}
