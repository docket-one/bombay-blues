using BombayBlues.Experiences;
using CardboardXR.Demos;
using UnityEditor;
using UnityEngine;

namespace ProjectBootstrap
{
    // Escape's places: each a real three-dimensional place built from code (NatureKit), with its own weather,
    // sound, title card and something to touch. No photographs or panoramas. Listed on the launcher's Escape
    // page, in Order.
    abstract class EscapeSetup : DemoSetup
    {
        protected abstract string Id { get; }
        protected abstract string Title { get; }
        protected abstract string Tagline { get; }
        protected abstract string Where { get; }
        protected abstract string Art { get; }
        protected abstract string[] Guide { get; }
        protected virtual (float rain, float surf, float wind) Sound => (0f, 0f, 0f);
        // A line under the title card: what there is to do here.
        protected virtual string Hint => "";

        public override DemoCatalog.Entry Entry => new()
        {
            Id = Id,
            Title = Title,
            Description = $"{Title}: {Where}. {Tagline}.",
            Tagline = Tagline,
            Icon = "escape",
            Category = "escape",
            Art = WorldBuilder.Tile(Art),
            Tint = new Color(0.2f, 0.4f, 0.35f),
            Requirements = new DemoRequirements { SixDof = Need.Off, Passthrough = Need.Off, Hands = Need.On },
        };

        public override void BuildScene(string folder)
        {
            var environment = DemoAssets.Environment();
            var life = BuildPlace(environment.transform, folder);
            var (rain, surf, wind) = Sound;
            var ambience = WorldBuilder.Ambience(environment.transform, rain, 0f, surf, wind);
            var demo = new GameObject("Escape").AddComponent<EscapeDemo>();
            var serialized = new SerializedObject(demo);
            serialized.FindProperty("m_Place").stringValue = Title;
            serialized.FindProperty("m_Where").stringValue = Where;
            serialized.FindProperty("m_Hint").stringValue = Hint;
            serialized.FindProperty("m_Life").objectReferenceValue = life;
            serialized.FindProperty("m_Ambience").objectReferenceValue = ambience;
            var cues=serialized.FindProperty("m_Guide");
            cues.arraySize=Guide.Length;
            for(int i=0;i<Guide.Length;i++)cues.GetArrayElementAtIndex(i).stringValue=Guide[i];
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        // The place itself, all of it real geometry, and what in it lives.
        protected abstract EscapeLife BuildPlace(Transform parent, string folder);
    }
}
