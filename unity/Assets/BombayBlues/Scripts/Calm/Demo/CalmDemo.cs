using System.IO;
using CardboardXR.Demos;
using CardboardXR.Interaction;
using UnityEngine;

namespace BombayBlues.Calm
{
    public class CalmDemo : Demo
    {
        [SerializeField] CalmWorld m_World;
        public void Configure(CalmWorld world) => m_World = world;

        public override void OnDemoEnter(CoreServices core)
        {
            m_World.Done += core.Demos.ExitToLobby;
            var saves = Path.Combine(Application.persistentDataPath, "calm-preview");
            m_World.Begin(core.Head, saves, canvas => canvas.gameObject.AddComponent<GazeCanvas>());
        }

        public override void OnDemoExit(CoreServices core)
        {
            m_World.Done -= core.Demos.ExitToLobby;
            m_World.Leave();
        }
    }
}
