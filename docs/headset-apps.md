# Home grid and phone access

Home has four columns and three rows of equal icons. Each 42 dp illustrated app icon sits inside a 110 × 88 dp target. The 2 m panel keeps the same distance. A short label stays visible without hovering. The left rail holds Library, Store, Your Room and Settings. Install status is checked before opening an experience. Cinema gets the same space as any other app.

| Shortcut | In the headset | When Android takes over |
| --- | --- | --- |
| Browser | Select the address bar to search Google or open an HTTPS address. Use Back, Forward, Reload, Home, Up, Down and zoom. Select a page field and choose Type to enter text. | Android System WebView draws the page on an app-owned display. Browser closes when the activity pauses. Downloads, external URL schemes and site camera and microphone permissions are unavailable. |
| YouTube | Choose Mirror for Live Cinema. Use compatible playback and a Bluetooth controller where supported. | Open on phone uses the YouTube HTTPS link. Android selects an installed handler. Sign-in and any sharing prompt stay on the phone. |
| Files | Choose a directory once for this session. Navigate child folders, page four entries at a time and return to the parent. | Android handles the initial file or folder picker. Selecting a file hands a read-only URI to an external viewer. |
| Media | Open Cinema's video library, or choose Photo in Cinema. Keep aspect ratio, seating and screen controls. | An Android permission or photo picker can appear. |
| Phone apps | Page through launchable activities visible to Bombay Blues. Choose Mirror for private viewing. | Tapping a listed app opens it directly on the phone. Use Android Back or Recents to return. |
| Cinema, Mirror, Escapes, Gestures | Launch installed experiences, open details for missing packs or choose an environment. | Android approval is required to capture a compatible app. |
| ScreenSnap | Open capture controls. Keep the recording state visible while switching experiences. | Approval is required for protected system actions. |
| Friends, Music | Home opens with two favourite slots and Marine Drive controls in a shared side panel. Open the full list for up to five contacts. Select a contact, choose Dictate, check the transcription and choose Open Messages. | Selecting a contact or opening a messaging draft may require leaving VR. |

## Interaction and privacy

- Choose files and prepare a share before mounting where possible. No automatic recording or transfer. The file list is session-only. No all-files permission or broad package permission. Query launchable phone apps only when requested. Never log dynamic file names, package lists or contact labels.
- Android prompts and external activities are separate from the stereo interface. No simulated input into another application. Mirror does not bypass secure playback. Browser uses its own WebView session. It has no login integration with YouTube or the phone browser.
- Proposed follow-up work includes browser bookmarks, audio and document viewers, consented pinned locations and opt-in favorite apps. Validate per-app focus, hand scrolling, controller transport and thermal cost before publishing.
- Test local, cloud, empty, revoked and nested folders, selector cancellation, missing apps, long names and lost focus. Confirm contact privacy, soundtrack pause and resume, and return from external activities. Use only non-sensitive files during QA.

## Validation before making an app available

An icon needs a working primary action and an accessible way back. Verify the empty, unavailable, loading, recovery and repeat-use paths. Label any steps requiring a phone picker, permission or another app. Record Editor, native and headset results separately before marking the experience ready.

- Browser uses a [private display](https://developer.android.com/reference/android/hardware/display/DisplayManager#VIRTUAL_DISPLAY_FLAG_OWN_CONTENT_ONLY) and drains the [latest image](https://developer.android.com/reference/android/media/ImageReader#acquireLatestImage()) into a reusable 1024 × 640 RGBA buffer. Page refresh is capped at about 15 Hz and drops to 5 Hz under severe heat. These are page upload limits, independent of headset rendering. This path needs battery and frame pacing measurements. Test scrolling, keyboard cancellation, visible address changes, page errors, keyboard focus, pause and repeated reopen. Test both eyes and a link near each corner.
- Browser requests Google on opening and sends submitted searches there. WebView may retain cookies and site storage. Closing the panel ends the display session and does not clear browser storage. Do not use sensitive pages for QA. Test with the intended WebView versions before release.
- Friends displays locally saved contact names on Home, including during a Home recording. Use test contacts for QA. The Android contact picker and SMS editor remain external. Speech requires microphone permission and an available on-device recognizer and language model. Check partial results, a final draft, denied access, silence, retry and cancelling before handoff. Never send a test message to a real recipient.
- Confirm music pauses for a draft, resumes on close, and does not compete with page audio. Phone mode controls an already active media session. It does not connect a streaming account.
