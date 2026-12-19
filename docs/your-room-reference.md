# Your Room reference review

The five supplied frames match the interaction examples in [Brenpoly's CardboardXR guide](https://github.com/brenpoly/CardboardXR#using-the-app). The [linked video](https://www.youtube.com/watch?v=XtNmiTohUcs) was unavailable for direct playback during review. This comparison uses the supplied frames, the author's guide and the project's own history. No motion quality or latency is inferred from stills.

Bombay Blues imported upstream revision 2cb46a2 in 09340d6. Inspect the files at that commit before porting anything. Keep the current shell, Android hand model, catalogue and on-demand packages intact.

| Reference | What the source does | What to verify in Bombay Blues |
|---|---|---|
| Palm menu | The palm summons controls. The user looks at a target and pinches. The panel follows head turns with a delay. | BBPalmMenu opens Quick settings. Give Your Room a compact labelled toolbar. Keep fingertip touch available. When the palm summons the menu, keep the aim stable as the thumb and index close. |
| Air Paint | A pinch feeds tracked positions into a continuous stroke. | Use a development-only fingertip trace to measure jitter and lost samples without shipping another catalogue item. Historical files live under unity/Assets/_Project/Demos/Paint. |
| Library and room scan | AppLibrary sits above the toolbar. Scan Room calls RoomBoundary.ToggleScan. | The current dock lacks that control. Bind the scan action to the real scan state, show surface count and provide a way to stop even while scanning pauses hands. Keep the approved screen distance. |
| Cube interaction | AnchorPlacer creates anchors on detected surfaces and reanchors moved objects. | Use a development-only placement test. Place a marker on a desk, move the head sideways, grab, release and verify it stays on the desk. A camera-relative hand pose cannot establish a room anchor. |
| Architecture | One camera supplies passthrough and hand images. Head tracking, surface detection and hand input run separately. | On Android log detected surfaces, valid world poses, hand sample rate, input events and thermal state independently. Camera frames alone do not prove a usable room. |

## What changed

Commit 7379da0 removed the original library, settings summoner and Paint demo as part of the Bombay Blues UI change. Commit 70c2286 removed AnchorPlacer. RoomBoundary and hand tracking remain. The original PassthroughController set MonoEyes during passthrough. Reduced stereo separation in the current build is a separate experiment. Evaluate it for comfort using the same scene and gestures.

## First acceptance check

In the headset point at a tile away from head centre, hover and press it once. Summon the menu with an open palm and pinch once. Verify that the intended control highlights and no other panel receives a click. Repeat with each hand and in dim light. Record missed or duplicate events and outline displacement. Then verify world anchoring separately. Do not count a run with no tracked hand as success.
