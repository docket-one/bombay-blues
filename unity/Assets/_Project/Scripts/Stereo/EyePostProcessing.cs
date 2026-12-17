using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CardboardXR.Stereo
{
    // The eyes' post-processing, made in code because the scenes are generated and StereoRig creates the
    // eye cameras at runtime: tonemapping, a light bloom for the emissive fixtures (emission at 1.0 in a
    // camera that clips it is why they read as flat cream rectangles), a vignette and a grade.
    // Mobile-cheap by design: URP's bloom at the resolution it already runs at with high quality
    // filtering off, and no depth of field, motion blur or SSAO, which cost more than they return on a
    // Mali GPU drawing two eyes. The "post" launch option (0) turns all of it off, back to the path
    // without it.
    public static class EyePostProcessing
    {
        // The one global volume the eye cameras share. Made by StereoRig, which owns and destroys it.
        public static GameObject CreateVolume(Transform parent)
        {
            var volumeObject = new GameObject("Post Processing");
            volumeObject.transform.SetParent(parent, false);
            var volume = volumeObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 0f;
            volume.sharedProfile = BuildProfile();
            return volumeObject;
        }

        // Turns it on for one eye camera, HDR with it: bloom and tonemapping only have values above 1 to
        // work on in an HDR camera, which draws into its own buffer and copies it to the eye texture, one
        // full-screen pass per eye. That is what this costs (StereoRig.CreateEye has the measurement).
        public static void Enable(Camera eye)
        {
            eye.allowHDR = true;
            eye.GetUniversalAdditionalCameraData().renderPostProcessing = true;
        }

        // Takes the volume and the profile it made with it.
        public static void DestroyVolume(GameObject volumeObject)
        {
            if (volumeObject == null)
                return;
            if (volumeObject.TryGetComponent<Volume>(out var volume) && volume.sharedProfile != null)
                Object.Destroy(volume.sharedProfile);
            Object.Destroy(volumeObject);
        }

        static VolumeProfile BuildProfile()
        {
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = "Eye Post Processing";

            // Neutral rather than ACES: it keeps the warm palette's colours where they are, and costs less.
            var tonemapping = profile.Add<Tonemapping>();
            tonemapping.mode.Override(TonemappingMode.Neutral);

            // Only what's brighter than 0.9 blooms, so the lamp shades and the cove light glow and the
            // rest of the room doesn't.
            var bloom = profile.Add<Bloom>();
            bloom.threshold.Override(0.9f);
            bloom.intensity.Override(0.55f);
            bloom.scatter.Override(0.6f);
            bloom.tint.Override(new Color(1f, 0.85f, 0.7f));
            bloom.highQualityFiltering.Override(false);

            // Holds the eye on what's in front of it, as the viewer's lenses do.
            var vignette = profile.Add<Vignette>();
            vignette.color.Override(Color.black);
            vignette.center.Override(new Vector2(0.5f, 0.5f));
            vignette.intensity.Override(0.25f);
            vignette.smoothness.Override(0.4f);

            // A grade: a little more contrast and a touch less saturation, so the warm inside and the cool
            // outside separate.
            var grade = profile.Add<ColorAdjustments>();
            grade.postExposure.Override(0.05f);
            grade.contrast.Override(8f);
            grade.saturation.Override(-5f);
            return profile;
        }
    }
}
