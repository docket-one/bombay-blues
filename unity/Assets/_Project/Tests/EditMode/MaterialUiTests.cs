using BombayBlues.UI;
using NUnit.Framework;
using UnityEngine;

namespace CardboardXR.Stereo.Tests
{
    public class MaterialUiTests
    {
        [Test]
        public void DpFollowsAndroidXrTimesTheCardboardScale()
        {
            var scale = BBTheme.CardboardScale;
            try
            {
                BBTheme.CardboardScale = 1f;
                // Android XR: 1024 dp at 1.75 m is perceived as 1556 mm.
                Assert.AreEqual(1.556f, BBTheme.DpToMeters(1024f, 1.75f), 0.002f);
                BBTheme.CardboardScale = 1.6f;
                Assert.AreEqual(1.556f * 1.6f, BBTheme.DpToMeters(1024f, 1.75f), 0.004f);
                // Angular: twice as far, twice as big.
                Assert.AreEqual(2f * BBTheme.DpToMeters(56f, 1f), BBTheme.DpToMeters(56f, 2f), 1e-6f);
            }
            finally
            {
                BBTheme.CardboardScale = scale;
            }
        }

        [Test]
        public void TextColorsAreLegibleOnTheirSurfaces()
        {
            Assert.GreaterOrEqual(BBTheme.Contrast(BBTheme.OnSurface, BBTheme.SurfaceContainerHigh), 4.5f);
            Assert.GreaterOrEqual(BBTheme.Contrast(BBTheme.OnSurfaceVariant, BBTheme.SurfaceContainerHigh), 4.5f);
            Assert.GreaterOrEqual(BBTheme.Contrast(BBTheme.OnPrimary, BBTheme.Primary), 4.5f);
            Assert.GreaterOrEqual(BBTheme.Contrast(BBTheme.OnSecondaryContainer, BBTheme.SecondaryContainer), 4.5f);
            Assert.GreaterOrEqual(BBTheme.Contrast(BBTheme.InverseOnSurface, BBTheme.InverseSurface), 4.5f);
        }

        [Test]
        public void NoTextIsSmallerThanXrsMinimum()
        {
            foreach (BBTheme.Type type in System.Enum.GetValues(typeof(BBTheme.Type)))
                Assert.GreaterOrEqual(BBTheme.Style(type).size, 14f, type.ToString());
        }

        [Test]
        public void CornersAreDrawnAtTheirRadius()
        {
            // The sprite's corner is k_Radius pixels; at the multiplier it spans the radius in units.
            Assert.AreEqual(BBShapes.k_Radius, BBShapes.PixelsPerUnitMultiplier(32f) * 32f, 1e-4f);
            var sprite = BBShapes.CreateRound();
            try
            {
                Assert.AreEqual(new Vector4(BBShapes.k_Radius, BBShapes.k_Radius, BBShapes.k_Radius, BBShapes.k_Radius), sprite.border);
                var texture = sprite.texture;
                Assert.AreEqual(0f, texture.GetPixel(0, 0).a, 0.01f, "outside the circle");
                Assert.AreEqual(1f, texture.GetPixel(BBShapes.k_Size / 2, BBShapes.k_Size / 2).a, 0.01f, "the middle");
            }
            finally
            {
                Object.DestroyImmediate(sprite.texture);
                Object.DestroyImmediate(sprite);
            }
        }

        [Test]
        public void StateLayerFollowsHoverAndPress()
        {
            Assert.AreEqual(0f, BBStateLayer.Target(false, false, true));
            Assert.AreEqual(BBTheme.k_HoverOpacity, BBStateLayer.Target(true, false, true));
            Assert.AreEqual(BBTheme.k_PressedOpacity, BBStateLayer.Target(true, true, true));
            Assert.AreEqual(0f, BBStateLayer.Target(true, true, false), "nothing shows on a disabled element");
        }

        [Test]
        public void ButtonsTakeTheirVariantsColors()
        {
            var filled = BBButton.Colors(BBButton.Variant.Filled, false, true, Color.white);
            Assert.AreEqual(BBTheme.Primary, filled.container);
            Assert.AreEqual(BBTheme.OnPrimary, filled.content);
            var tonal = BBButton.Colors(BBButton.Variant.Tonal, false, true, Color.white);
            Assert.AreEqual(BBTheme.SecondaryContainer, tonal.container);
            // A selected toggle reads as on.
            Assert.AreEqual(BBTheme.Primary, BBButton.Colors(BBButton.Variant.Tonal, true, true, Color.white).container);
            var toolbarOn = BBButton.Colors(BBButton.Variant.Toolbar, true, true, Color.white);
            var toolbarOff = BBButton.Colors(BBButton.Variant.Toolbar, false, true, Color.white);
            Assert.AreEqual(BBTheme.SecondaryContainer, toolbarOn.container);
            Assert.AreEqual(0f, toolbarOff.container.a);
            var disabled = BBButton.Colors(BBButton.Variant.Filled, false, false, Color.white);
            Assert.AreEqual(BBTheme.k_DisabledContent, disabled.content.a, 1e-5f);
            Assert.AreEqual(BBTheme.k_DisabledContainer, disabled.container.a, 1e-5f);
            var swatch = BBButton.Colors(BBButton.Variant.Swatch, true, true, Color.red);
            Assert.AreEqual(Color.red, swatch.container);
            Assert.AreEqual(BBTheme.Primary, swatch.outline);
        }

        [Test]
        public void EveryIconHasASprite()
        {
            var assets = BBAssets.Instance;
            if (assets == null || assets.Icons == null || assets.Icons.Length == 0)
                Assert.Ignore("The BB kit's assets haven't been made yet (they are with the first build)");
            foreach (var name in BBIcons.Names)
                Assert.IsNotNull(BBIcons.Get(name), name);
        }

        [Test]
        public void EveryTextFaceHasAFont()
        {
            var assets = BBAssets.Instance;
            if (assets == null || assets.Regular == null)
                Assert.Ignore("The BB kit's assets haven't been made yet (they are with the first build)");
            foreach (BBTheme.Face face in System.Enum.GetValues(typeof(BBTheme.Face)))
                Assert.IsNotNull(assets.Font(face), face.ToString());
            Assert.AreNotEqual(assets.Regular, assets.Display, "titles are set in the display face");
        }
    }
}
