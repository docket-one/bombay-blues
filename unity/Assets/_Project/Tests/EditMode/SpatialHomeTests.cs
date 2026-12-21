using BombayBlues.Input;
using BombayBlues.Shell;
using BombayBlues.UI;
using CardboardXR.Interaction;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace CardboardXR.Stereo.Tests
{
    public class SpatialHomeTests
    {
        [Test]
        public void ContactFollowsDisplayedRayAtThePanelForBothEyes()
        {
            foreach (float x in new[] { -.4f, 0f, .4f })
            foreach (float y in new[] { -.2f, 0f, .2f })
            {
                var ray = new Ray(new Vector3(.2f,.3f,.1f),new Vector3(x,y,1));
                var hit = ray.GetPoint(2);
                var finger = ray.GetPoint(.35f) + Vector3.left*.02f;
                var marker = BBHandCursor.ContactPoint(ray,2,finger,true);
                foreach (float offset in new[] { -.032f, .032f })
                {
                    var eye = ray.origin + Vector3.right*offset;
                    Assert.Less(Vector3.Distance(marker-eye,hit-eye),.0001f);
                }
                var free = BBHandCursor.ContactPoint(ray,100,finger,false);
                Assert.AreEqual(Vector3.Distance(finger,ray.origin),Vector3.Distance(free,ray.origin),.0001f);
            }
        }

        [Test]
        public void HomeHasEqualAppIconsAndKeepsAllActionsReachable()
        {
            var root = new GameObject("Home test");
            try
            {
                string clicked = "";
                var rail = System.Array.ConvertAll(new[]{"Library","Store","Your room","Settings"},
                    name=>new BBLauncher.Tile {Title=name,Open=()=>clicked=name});
                var panel=BBHomePanel.Build(root.transform,false,rail,name=>clicked=name);
                BBPlace.Around(panel,Vector3.zero,0,-6,BBLauncher.k_Distance);
                Assert.AreEqual(2,panel.position.magnitude,.001f);
                Assert.AreEqual(50,BBPlace.Degrees(panel.rect.width*panel.localScale.x,2),.2f);
                Assert.AreEqual(((RectTransform)panel.Find("Browser")).rect.size,
                    ((RectTransform)panel.Find("Cinema")).rect.size);
                Canvas.ForceUpdateCanvases();
                var canvas=panel.GetComponent<GazeCanvas>();
                var buttons=panel.GetComponentsInChildren<Button>();
                Assert.AreEqual(16,buttons.Length);
                var tiles = panel.GetComponentsInChildren<BBAppArtwork>();
                Assert.AreEqual(12,tiles.Length);
                var regions = new System.Collections.Generic.HashSet<Rect>();
                foreach (var tile in tiles)
                {
                    Assert.IsNotNull(tile.texture);
                    Assert.AreSame(tiles[0].texture,tile.texture);
                    Assert.IsFalse(tile.raycastTarget);
                    Assert.IsTrue(regions.Add(tile.uvRect));
                    Assert.AreEqual(new Vector2(42,42),tile.rectTransform.rect.size);
                }
                Assert.IsTrue(panel.Find("Browser/Badge").GetComponent<BBAppArtwork>().uvRect.Contains(new Vector2(.125f,.83f)));
                Assert.IsTrue(panel.Find("Friends/Badge").GetComponent<BBAppArtwork>().uvRect.Contains(new Vector2(.875f,.16f)));
                foreach (var button in buttons)
                {
                    var rect=(RectTransform)button.transform;
                    Assert.GreaterOrEqual(rect.rect.height,56);
                    var ray=new Ray(Vector3.zero,rect.position);
                    Assert.IsTrue(canvas.Raycast(ray,3,out var hit,out _),button.name);
                    Assert.AreSame(button,hit.GetComponentInParent<Button>(),button.name);
                    button.onClick.Invoke();
                    Assert.AreEqual(button.name,clicked);
                }
            }
            finally { Object.DestroyImmediate(root); }
        }
    }
}
