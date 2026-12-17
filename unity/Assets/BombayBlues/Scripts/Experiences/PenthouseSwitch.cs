using BombayBlues.UI;
using BombayBlues.World;
using UnityEngine;
using UnityEngine.EventSystems;

namespace BombayBlues.Experiences
{
    // A switch is part of the furnishing. All input routes use the core pointer dispatcher.
    public sealed class PenthouseSwitch : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
    {
        public enum Control { Lamp, Curtain, Outlook }
        public Control Mode;
        public Renderer Surface;
        public BBLamps Lamps;
        public int LampIndex;
        public Renderer Sky;
        public GameObject Rain;
        public Texture Sunset;
        public Renderer[] Reflectors;

        string Key => "Penthouse." + gameObject.name;
        MaterialPropertyBlock block;
        void Awake() => block = new MaterialPropertyBlock();
        float target, amount;
        bool hover;
        Color emission, light;
        Quaternion rest;

        void Start()
        {
            target = amount = Mathf.Clamp01(PlayerPrefs.GetFloat(Key, 0));
            rest = transform.localRotation;
            emission = Surface.sharedMaterial.GetColor("_Emission");
            if (Mode == Control.Lamp) light = Lamps.ColorOf(LampIndex);
            Apply();
        }

        public void OnPointerClick(PointerEventData data)
        {
            target = Mode == Control.Lamp ? (target < .1f ? .6f : target < .9f ? 1 : 0) : 1 - target;
            PlayerPrefs.SetFloat(Key, target);
            PlayerPrefs.Save();
            if (Mode == Control.Outlook) { amount = target; Apply(); }
        }

        public void OnPointerEnter(PointerEventData data) { hover = true; Highlight(); }
        public void OnPointerExit(PointerEventData data) { hover = false; Highlight(); }

        void LateUpdate()
        {
            if (Mode == Control.Curtain)
            {
                float drift = BBFade.ReduceMotion ? 0 : .018f * Mathf.Sin(Time.time * 1.18f + transform.localPosition.x * 2);
                transform.localRotation = rest * Quaternion.AngleAxis(drift * 57.3f, Vector3.right);
            }
            if (amount == target) return;
            amount = BBFade.ReduceMotion ? target : Mathf.MoveTowards(amount, target, Time.deltaTime * (Mode == Control.Lamp ? 4 : 1));
            Apply();
        }

        void Highlight()
        {
            Surface.GetPropertyBlock(block);
            float power = Mode == Control.Lamp ? 1 - amount : 1;
            block.SetColor("_Emission", emission * power + (hover ? new Color(.17f,.09f,.035f) : Color.black));
            Surface.SetPropertyBlock(block);
        }

        void Apply()
        {
            Highlight();
            if (Mode == Control.Lamp)
                Lamps.SetColor(LampIndex, light * (1 - amount));
            if (Mode == Control.Curtain)
                transform.localScale = new Vector3(Mathf.Lerp(1, 3.2f, Mathf.SmoothStep(0, 1, amount)), 1, 1);
            if (Mode != Control.Outlook) return;
            bool dusk = amount > .5f;
            Texture view = dusk ? Sunset : Sky.sharedMaterial.mainTexture;
            float yaw = dusk ? -60f : Sky.sharedMaterial.GetFloat("_Yaw");
            Rain.SetActive(!dusk);
            Sky.GetPropertyBlock(block);
            block.SetTexture("_MainTex", view);
            block.SetFloat("_Yaw", yaw);
            Sky.SetPropertyBlock(block);
            foreach (var surface in Reflectors)
            {
                surface.GetPropertyBlock(block);
                block.SetTexture("_Reflection", view);
                block.SetFloat("_ReflectionYaw", yaw);
                surface.SetPropertyBlock(block);
            }
        }
    }
}
