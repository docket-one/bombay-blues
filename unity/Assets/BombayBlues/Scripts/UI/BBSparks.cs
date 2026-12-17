using UnityEngine;

namespace BombayBlues.UI
{
    // A one-off burst of sparks that falls a little and fades (design.md 6: sparks are for games and
    // onboarding only). material: an additive particle material, built by the scene's setup.
    public static class BBSparks
    {
        public static void Burst(Transform parent, Vector3 at, Color colour, int count, Material material)
        {
            if (BBFade.ReduceMotion) return;
            var go = new GameObject("Sparks");
            go.transform.SetParent(parent, false);
            go.transform.position = at;
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.duration = 0.1f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1f, 3f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.07f);
            main.startColor = new ParticleSystem.MinMaxGradient(colour, Color.Lerp(colour, Color.white, 0.6f));
            main.gravityModifier = 0.3f;
            main.stopAction = ParticleSystemStopAction.Destroy;
            main.maxParticles = count;
            var emission = system.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.08f;
            var size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            system.Play();
        }
    }
}
