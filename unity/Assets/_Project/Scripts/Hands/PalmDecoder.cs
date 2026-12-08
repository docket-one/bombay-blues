using UnityEngine;

namespace CardboardXR.Hands
{
    // A palm the detector found, in the detector input's normalized coordinates: 0 to 1 across and
    // down the square input.
    public struct Palm
    {
        public float score;
        public Vector2 center;
        public Vector2 size;
        public Vector2 wrist;
        public Vector2 middleKnuckle;
    }

    // Decodes MediaPipe's BlazePalm detector output. Each of 2016 SSD anchors over the 192-pixel
    // input has a score logit and 18 values: the box center and size, then seven keypoints, as
    // offsets in input pixels.
    public static class PalmDecoder
    {
        public const int InputSize = 192;
        public const int AnchorCount = 2016;
        public const int ValuesPerAnchor = 18;
        // Keypoint 0 is the wrist and keypoint 2 the middle finger's knuckle.
        const int k_WristOffset = 4;
        const int k_MiddleKnuckleOffset = 8;

        // MediaPipe's anchor layout for this model: a 24x24 grid (stride 8) with 2 anchors per cell,
        // then a 12x12 grid (stride 16) with 6, each anchor at its cell's center. Anchors all have
        // unit size, so offsets are only scaled by the input size.
        public static Vector2[] CreateAnchors()
        {
            var anchors = new Vector2[AnchorCount];
            var i = 0;
            foreach (var (grid, perCell) in new[] { (24, 2), (12, 6) })
            {
                for (var y = 0; y < grid; y++)
                {
                    for (var x = 0; x < grid; x++)
                    {
                        var center = new Vector2((x + 0.5f) / grid, (y + 0.5f) / grid);
                        for (var a = 0; a < perCell; a++)
                            anchors[i++] = center;
                    }
                }
            }
            return anchors;
        }

        // The best palms, up to palms.Length of them, highest score first, each reaching minScore. Many
        // anchors fire on one hand, so an anchor whose palm centre lies inside a palm already taken (within
        // half its box) is the same hand and is passed over: a non-maximum suppression on centres, which
        // is all two hands need. boxes holds AnchorCount * ValuesPerAnchor values and scores AnchorCount
        // logits. Returns how many were found.
        public static int Decode(float[] boxes, float[] scores, Vector2[] anchors, float minScore, Palm[] palms)
        {
            var logit = Mathf.Log(minScore / (1f - minScore));
            var count = 0;
            // Few anchors pass the threshold, so picking the best remaining each round is cheap.
            s_Taken.Clear();
            for (var round = 0; round < 8 && count < palms.Length; round++)
            {
                var best = -1;
                for (var i = 0; i < AnchorCount; i++)
                {
                    if (scores[i] >= logit && (best < 0 || scores[i] > scores[best]) && !IsTaken(i))
                        best = i;
                }
                if (best < 0)
                    break;
                Take(best);
                var palm = Read(boxes, scores, anchors, best);
                var same = false;
                for (var k = 0; k < count && !same; k++)
                {
                    var half = Mathf.Max(palms[k].size.x, palms[k].size.y) / 2f;
                    same = Vector2.Distance(palm.center, palms[k].center) < half;
                }
                if (!same)
                    palms[count++] = palm;
                // Every anchor of a hand already found is passed over too.
                for (var i = 0; i < AnchorCount; i++)
                {
                    if (scores[i] < logit || IsTaken(i))
                        continue;
                    var center = anchors[i] + new Vector2(boxes[i * ValuesPerAnchor], boxes[i * ValuesPerAnchor + 1]) / InputSize;
                    for (var k = 0; k < count; k++)
                    {
                        if (Vector2.Distance(center, palms[k].center) < Mathf.Max(palms[k].size.x, palms[k].size.y) / 2f)
                        {
                            Take(i);
                            break;
                        }
                    }
                }
            }
            return count;

            bool IsTaken(int i) => s_Taken.Contains(i);
            void Take(int i) => s_Taken.Add(i);
        }

        // Anchors already used by Decode (main thread only).
        static readonly System.Collections.Generic.HashSet<int> s_Taken = new();

        static Palm Read(float[] boxes, float[] scores, Vector2[] anchors, int index)
        {
            var anchor = anchors[index];
            var o = index * ValuesPerAnchor;
            return new Palm
            {
                score = Sigmoid(scores[index]),
                center = anchor + new Vector2(boxes[o], boxes[o + 1]) / InputSize,
                size = new Vector2(boxes[o + 2], boxes[o + 3]) / InputSize,
                wrist = anchor + new Vector2(boxes[o + k_WristOffset], boxes[o + k_WristOffset + 1]) / InputSize,
                middleKnuckle = anchor + new Vector2(boxes[o + k_MiddleKnuckleOffset], boxes[o + k_MiddleKnuckleOffset + 1]) / InputSize,
            };
        }

        public static float Sigmoid(float x) => 1f / (1f + Mathf.Exp(-x));
    }
}
