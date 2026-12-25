# Bombay Blues content and sound plan

[Spatial experience plan](spatial-quality-plan.md) · [Interactive concept](spatial-preview.html) · [Listen to Marine Drive](../unity/Assets/_Project/Audio/Resources/BBSounds/marine-drive.ogg)

This is a proposed publishing sequence. The [approved inventory in Revision 6](build-plan.md#revision-6-17-dec-founder-a-premium-games-platform-five-flagships-first) controls scope. None of the entries below implies release readiness.

## What a visitor sees

| Surface | First visit | Returning visit | Sound |
| --- | --- | --- | --- |
| Startup and Home | Monsoon Penthouse, short hands tutorial, twelve equal app icons and [direct phone access](headset-apps.md) | Keep positions stable. Put recent installs and unfinished activities in Library. Keep private titles hidden until selected. | Marine Drive introduction and full theme |
| Library and Store | Installed items, storage, curated game and experience rows. Offer Cinema as a first download when empty. | Continue, ready offline, updates, interrupted downloads and new releases | Continue without restarting. Yield to trailer audio. |
| Your Room | Brightness, scan guidance, pinning, draggable windows and hand practice | Restore valid placements or offer rescan | Low theme while browsing. Prioritize environmental awareness. |
| Cinema and Mirror | Local film, flat or gentle curve, My Phone or Together. Explain protected surfaces before sharing. | Resume with confirmation, seating and screen preferences | Low theme in the picker. Silence it for films, phone audio and conversation. |
| Browser | A stereo web window with address and search input, an in-headset keyboard and page navigation | Open a fresh window and retain the WebView site storage | Pause the theme for page audio. |
| Friends | A side panel open by default with explicitly selected contacts and the Marine Drive player below | Dictate locally, review, open a draft in Messages and confirm there | Suppress music for speech. No automatic sending. |
| Music | Theme, Low, Off and Phone. Show Android player controls. | Remember the selected mode | Phone mode replaces the theme. Controls target Android's active player. |
| ScreenSnap and settings | Device only or full system, timer, Stop, public folder and recording status | Last settings, link to phone files | Low theme in navigation. Keep the score out of recordings. |
| Experiences and games | Only show playable titles as installed. Show an explicit download action for published titles. | Continue saved sessions and offer meaningful replay | Fade out the shell score. Give each experience its own authored ambience, music and feedback. |

## Five flagship deliveries

1. **Home** — Monsoon Penthouse in rain and at sunset. Furnish all six directions, support lamp and curtain settings, and validate the dock, hand interaction and room transition. Ship only essential default assets in the base.
2. **Cinema** — Personal library, flat and curved presentation, immersive formats, shared viewing and a protected-content explanation. Verify sustained playback, synchronization, subtitles, resume and social privacy independently.
3. **Blackout** — One tactical mission with briefing, approach, combat, an objective, extraction, failure, retry and results. Use directional sound and clear threat cues.
4. **Night Circuit** — One complete circuit, readable cockpit, tuned handling, practice, timed laps, personal best and retry. Mix motor pitch, grip and braking feedback against a restrained race score.
5. **Dead Frequency** — One complete chapter with exploration, radio clues, escalating danger, a resolution, checkpoint recovery and replay. Use radio texture, spatial cues and intentional silence.

The founder owns those five. The co-founder owns the shared Immersive engine and can develop it independently against fixed source clips. Keep Cinema's normal playback available while depth conversion is under evaluation.

## Independent releases

| Owner | Product | First meaningful content package |
| --- | --- | --- |
| Co-founder | Escapes | Separate Beach, Monsoon, Himalaya and Calm Garden packages. Animated water, rainfall, moving cloud layers and a distinct garden with wildlife. Use local environmental audio. |
| Co-founder | Drone Racer | Neon city and tropical courses with gates, laps, timed runs, ghost comparison and replay. Offer headset comfort settings. |
| Co-founder | Abyss | A dive with oxygen management, discovery, hazards and a return to safety |
| Co-founder | Orbital | Flight training followed by a navigation and combat objective |
| Co-founder | The Ruins | An explorable ruin with traversal, a puzzle, encounter and reward |
| Co-founder | Wildwater | A fishing location with casting, retrieval, fish behavior and a catch record |
| Founder | Dead Signal | A resource and exploration loop with a signal objective and return route |
| Founder | Clubhouse | One complete sports match with practice, scoring, multiplayer and rematch |
| Founder | Memories | Private photo and video viewing from phone files with no automatic uploads |
| Founder | Mirror Together | Invite-only rooms, host permissions, shared viewing, spatial conversation and reconnect |

The three flagship games plus seven follow-on games make ten. Experiences, tutorials and system tools remain separate. The order within each owner's follow-on work is proposed.

## Publishing and review

- Keep the base near the 100–200 MB target where feasible. Measure the actual install, download and unpacked sizes separately. Include one small shared music asset. Deliver optional levels, environment art, localized narration and game scores in their respective packs.
- For each title prepare original cover art, a short pitch, three real screenshots, a 15–30 second gameplay trailer, device requirements, download size, comfort and input notes, offline support and save behavior. Label previews explicitly. Hide unavailable features from production navigation.
- Verify install, interruption, integrity, upgrade, removal, retained saves, offline launch and return Home. Publish a versioned manifest with dependencies and rollback information. Feature a release only when the current device can use it.
- Rotate the Store featured slot when a verified release arrives. Prioritize a continuing session on subsequent visits. Review stale promotions, broken media and download failures weekly. No fictitious friend activity or achievements.
- Add account-based friends only with mutual invitations, block and report, opt-in presence, authenticated message delivery, deletion and privacy controls. Local phone favorites are an interim way to reach friends. Add direct Spotify account features only after provider registration and authorization. No login is required for the bundled theme.

## Music direction

**Marine Drive** is an original 96-second stereo loop at 120 BPM. A four-bar melodic signature leads into driving bass and percussion at 0:16. A quieter break at 0:48 leads back into the hook at 1:04. The ending transitions into the opening. The score generator lives in [design/sounds](../design/sounds/marine_drive.py). Keep selection tones separate. Test the mix on phone speakers and headphones, and verify background music, focus loss, pause and resume on hardware before release.
