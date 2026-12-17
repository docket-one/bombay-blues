using BombayBlues.UI;
using CardboardXR.Demos;
using CardboardXR.Interaction;
using TMPro;
using UnityEngine;

namespace BombayBlues.Experiences
{
    // Last Light: a small window board on a Bombay rooftop panorama. No moving camera.
    public sealed class DioramaPuzzle : Demo
    {
        const int Reset = 9, Next = 10, Home = 11;
        const float Distance = 1.65f;
        [SerializeField] Material m_DioramaMaterial;
        DioramaFacade facade;
        static readonly string[] Places = { "Byculla at Blue Hour", "Girgaon After Rain", "Dadar Before Dawn" };
        readonly BBButton[] controls = new BBButton[12];
        readonly TMP_Text[] labels = new TMP_Text[DioramaBoard.Windows];
        DioramaDwell dwell;
        DioramaBoard board;
        CoreServices services;
        RectTransform panel;
        TMP_Text place, status, hold;

        public override void OnDemoEnter(CoreServices core)
        {
            services = core;
            dwell = new DioramaDwell();
            var head = core.Head;
            var yaw = Quaternion.Euler(0f, head.eulerAngles.y, 0f);
            panel = BB.Canvas("Last Light", transform, new Vector2(530, 436), Distance, BBTheme.Surface);
            panel.SetPositionAndRotation(head.position + yaw * new Vector3(-.43f, -.22f, Distance), yaw);
            if (m_DioramaMaterial != null)
            {
                facade = new GameObject("Lit architectural model").AddComponent<DioramaFacade>();
                facade.transform.SetParent(transform, false);
                facade.transform.SetPositionAndRotation(head.position + yaw * new Vector3(.57f,-.46f,1.76f),yaw);
                facade.Build(m_DioramaMaterial);
            }
            panel.gameObject.AddComponent<GazeCanvas>();

            BB.Text("Experience", panel, "LAST LIGHT", BBTheme.Type.LargeTitle, new Vector2(0, 180), new Vector2(500, 46), BBTheme.AccentText);
            place = BB.Text("Place", panel, "", BBTheme.Type.Headline, new Vector2(0, 136), new Vector2(500, 29));
            BB.Text("Rule", panel, "A window flips its neighbours. Light all nine.", BBTheme.Type.Body,
                new Vector2(0, 109), new Vector2(490, 30), BBTheme.OnSurfaceVariant);
            for (int i = 0; i < DioramaBoard.Windows; i++)
            {
                int id = i;
                var p = new Vector2((i % 3 - 1) * 110, 64 - (i / 3) * 58);
                controls[i] = BB.Card("Window " + (i + 1), panel, p, new Vector2(96, 50),
                    BBButton.Variant.Outlined, () => Direct(id));
                labels[i] = BB.Text("Window state", (RectTransform)controls[i].transform, "", BBTheme.Type.Headline,
                    Vector2.zero, new Vector2(94, 45), BBTheme.OnSurface);
            }
            status = BB.Text("Move count", panel, "", BBTheme.Type.Headline, new Vector2(0, -95), new Vector2(490, 29));
            hold = BB.Text("Gaze progress", panel, "Tap, pinch, or hold your gaze to choose.", BBTheme.Type.Body,
                new Vector2(0, -123), new Vector2(500, 28), BBTheme.OnSurfaceVariant);
            controls[Reset] = BB.Button("Restart", panel, "Restart", BBButton.Variant.Outlined, new Vector2(-165, -176), () => Direct(Reset), width: 148f);
            controls[Next] = BB.Button("Next", panel, "Next", BBButton.Variant.Filled, new Vector2(0, -176), () => Direct(Next), width: 148f);
            controls[Home] = BB.Button("Home", panel, "Home", BBButton.Variant.Text, new Vector2(165, -176), () => Direct(Home), "home", 148f);
            board = new DioramaBoard(0);
            RenderBoard();
            Debug.Log("[DioramaPuzzle] Last Light entered in a stationary scene");
        }

        void Update()
        {
            if (services == null || panel == null || board == null) return;
            var gaze = services.Gaze;
            // A hand ray can click, but it cannot trigger head dwell. Brief stalls don't fill a timer.
            var target = gaze != null && !gaze.RayOverride.HasValue ? gaze.Target : null;
            int index = -1;
            if (target != null)
                for (int i = 0; i < controls.Length; i++)
                    if (controls[i] != null && controls[i].Interactable &&
                        (target.transform == controls[i].transform || target.transform.IsChildOf(controls[i].transform)))
                    { index = i; break; }
            if (dwell.Step(index, Mathf.Min(Time.unscaledDeltaTime, .10f))) Activate(index);
            if (hold != null)
                hold.text = dwell.Progress > 0f ? "Selecting  " + Mathf.FloorToInt(dwell.Progress * 100) + "%" :
                    "Tap, pinch, or hold your gaze to choose.";
        }

        void Direct(int id)
        {
            if (services == null) return;
            if (dwell.AcceptDirect(id)) Activate(id);
        }

        void Activate(int id)
        {
            if (id == Home) { services.Demos.ExitToLobby(); return; }
            if (id == Reset) board.Reset();
            else if (id == Next && board.Solved) board = new DioramaBoard(board.Level + 1);
            else if (!board.Press(id)) return;
            RenderBoard();
        }

        void RenderBoard()
        {
            place.text = board.Level < Places.Length ? Places[board.Level] + "    " + (board.Level + 1) + " / " + Places.Length : "After Hours  ·  Board " + (board.Level - Places.Length + 1);
            for (int i = 0; i < DioramaBoard.Windows; i++)
            {
                bool lit = board.IsLit(i);
                labels[i].text = lit ? "LIT" : "DARK";
                labels[i].color = lit ? (board.Solved ? BBTheme.OnSurface : BBTheme.InverseOnSurface) : BBTheme.OnSurfaceVariant;
                controls[i].Selected = lit;
                if (facade != null) facade.Light(i, lit);
                controls[i].Interactable = !board.Solved;
            }
            controls[Next].Interactable = board.Solved;
            controls[Next].Text = board.Level == DioramaBoard.LevelCount - 1 ? "After Hours" : "Next";
            status.text = board.Solved ? "All lit in " + board.Moves + " moves" : "Moves: " + board.Moves;
        }

        public override void OnDemoExit(CoreServices core)
        {
            services = null;
            if (panel != null) Destroy(panel.gameObject);
            if (facade != null) Destroy(facade.gameObject);
            facade = null;
            panel = null;
        }
    }
}
