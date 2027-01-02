# Developing Machy

Install the .NET 10 SDK. Run these commands from the repository root.

```sh
dotnet restore
dotnet build -c Release
dotnet test -c Release --no-build
dotnet run --project src/Machy.Desktop
```

Every pull request runs `dotnet test -c Release` on Windows. The UI tests use Avalonia Headless with Skia. To capture screenshots, set `MACHY_CAPTURE_DIR` to an existing directory before running tests. Tests use temporary files and a simulated Player service. They do not install Roblox or open a browser.

Publish a self-contained Windows x64 build with the following command.

```sh
dotnet publish src/Machy.Desktop -c Release -r win-x64 --self-contained true -o artifacts/win-x64
```

### Material 3 Expressive development preview

Exit Machy from the tray first. Only one instance can run. From a Debug build, use the following command.

```sh
dotnet run --project src/Machy.Desktop -- --expressive-preview
```

To test a self-contained x64 build on Windows, publish with the preview flag enabled.

```sh
dotnet publish src/Machy.Desktop -c Release -r win-x64 --self-contained true -p:MachyExpressivePreview=true -o artifacts/expressive
artifacts/expressive/Machy.exe --expressive-preview
```

Launching without the argument opens Machy UI. Normal Release builds ignore the argument. The preview is per process and uses the same settings, profiles, launch services and navigation history. Changes to settings in the preview are real. The preview covers the rail, About, Home, Game Details with its public server browser, and Settings.

The preview uses Avalonia's Skia renderer. The 35 Material outlines come from [AndroidX MaterialShapes](https://developer.android.com/reference/kotlin/androidx/compose/material3/MaterialShapes) via Compose Multiplatform Desktop. The Apache 2.0 attribution and source version are in `Expressive/MaterialContours.cs`. To regenerate the data on Linux with JDK 21, run `scripts/export-material-contours.sh`. Building and running the app require no JVM.

The rail samples all outlines with enough space for the upright icon in any orientation. Each page or Settings section change excludes the previous target, even in flight. Moving down turns clockwise and moving up turns counterclockwise. Repeated selections, theme changes and layout updates keep the selected shape. Try jumping between Appearance and Roblox Player, then reverse halfway, scroll through Settings, and use Tab, Space, Ctrl+K and Escape. Check the expanded rail at minimum size and 100%, 125% and 150% scaling.

Home uses the same featured games, thumbnail cache, launch commands and library as Machy UI. The Expressive stage samples each decoded cover at 16 × 9 for the gradient and Play colour. Mono keeps these neutral. Check the following in the preview.

- Start with a cold cache or offline. Check that sleeping Machi, launch, profile selection and Browse games are accessible, then reconnect and retry. The library should stay in place as covers arrive.
- Switch covers quickly with the thumbnails or a horizontal swipe. Check the game title, profile, Play target and details, then pause and resume. Try a long profile list with the wheel and keyboard.
- Browse games, hover a tile, open details and go back. Check search, recent games, refresh and Back to top. Try Snow, Mono, Reduce motion, Performance mode and minimizing to the tray on Home and About.

Game Details loads on first use and borrows the decoded gallery from the shared experience model. The centre image widens as you drag. Reversing a move preserves the position and speed of the strip. To check the preview, open a game from Home and try the following.

- Move through the gallery using the arrows, a horizontal drag, a horizontal swipe or Shift + wheel. With a gallery button focused, use Left and Right. Expand the image and restore it. Try a game with a single image and retry when artwork is unavailable.
- Choose a launch profile, pin the game and set a rating. Reopen the page to check the saved rating. Select the same star to clear it.
- Open Servers. Compare the sort options, toggle Exclude full servers and check Refresh. Show All gives the list its own scroll area and loads additional results near the end. Check that full instances cannot be joined and that Back restores the library position.

Settings loads its Expressive presentation on first visit. The page opts into `Expressive/ControlStyles.axaml` locally. This keeps the native switch, radio group, slider and combo box input and automation behavior. The two interfaces share preference commands, the font list, the backdrop preview and the music settings bindings.

- Open Settings and change Light, Dark and System. Watch Machi and the miniature while changing themes. Reverse the preview with the arrows. Switch to Mono and back to check that the highlight returns.
- Drag Motion blur and adjust it with the arrow keys. Test the shortcut and font menus with F4, Escape, the mouse and a trackpad. Check that scrolling a long menu leaves the page in place.
- Use each Settings rail destination. Try the Performance mode switch and check that your original motion settings return when you turn it off. Check the music controls and Roblox Player actions at minimum width, then restart in Machy UI and verify the saved preferences.

Headless tests check the trajectories and rendered controls. Collect cold and warm frame times on a high-refresh Windows display before choosing a renderer for later screens. At 240 Hz each frame has about 4.17 ms.

### Codex attribution

Run `sh scripts/setup-codex-attribution.sh` once from the repository root in Git Bash or a Unix shell to enable the optional commit hook for your clone. It preserves the primary author and adds `Co-authored-by: codex <codex@openai.com>` to commits made in a Codex session. Ordinary terminal commits stay unchanged.

For a manual commit that includes Codex work, use `MACHY_CODEX_COAUTHOR=1 git commit`. Use `MACHY_CODEX_COAUTHOR=0 git commit` to opt out for one commit. GitHub web edits and squash merges run outside this hook. Keep the trailer in the final commit message when squashing.

### Milestone releases

Set the desktop project version and add release notes in `docs/releases/vX.Y.Z.md` for the milestone. Push the matching `vX.Y.Z` tag to run the Windows milestone workflow. It tests the app, builds the ZIP and publishes it to GitHub Releases with a SHA-256 checksum. A regular branch push does not publish a release.

For manual publishing from the tested commit on Linux, run `scripts/package-windows.sh vX.Y.Z` to create a clean ZIP and SHA-256 checksum under `artifacts`. The script requires `zip` and `unzip`. After pushing the matching Git tag to GitHub, an authenticated maintainer can run `scripts/publish-release.sh vX.Y.Z` with GitHub CLI to attach and publish the package. The publisher works with a new or draft release and refuses to replace a published version.

### UI performance

All pages apply the first wheel movement immediately, then use Avalonia frame callbacks and elapsed time for smooth scrolling. Vertical scroll edges fade only where content continues. Skia adds a light blur in the edge strips when the drawing surface is available. Windows uses Avalonia’s default hardware acceleration and composition options, with software rendering available as a fallback. The actual frame rate depends on the display and graphics driver. Theme previews reuse temporary images during a slide and return to vector rendering at rest.

### Machi artwork

The mascot poses live in [Machi.axaml](../src/Machy.Desktop/Views/Machi.axaml). Replace the contents of any pose template to update its illustration. Keep the scarf on `SolidAccent` so it follows Appearance settings.

[Machy.svg](../src/Machy.Desktop/Assets/Machy.svg) is the source for the transparent 256 px PNG and the Windows ICO (256, 128, 64, 48, 40, 32, 24, 20 and 16 px). If the face changes, align the wink in `Views/StartupMark.cs` with the right eye in the SVG.

### Project structure

- **Machy.Core** contains profile data, atomic JSON writes, version discovery, installer validation, process launch and per-version recovery, public game metadata and local join detection.
- **Machy.Desktop** contains the Avalonia application, themed views and MVVM commands. The application supplies a platform service through `IBootstrapper`. Window-specific behavior such as animations, sizing and title bar actions stays in the view.
- **Machy.Tests** exercises discovery, storage, recovery, launch decisions, error handling and rendered UI interactions.

### Adding a page

Register each internal sidebar page in `Section` and wire its view into `MainWindow`. The sidebar, search, page transitions and theme preview rotation use the same order defined by `NavigationItem.Pages`. Give the new entry an icon in `NavigationItem` with both outlined and filled paths in `Glyph` and a text-free layout in `ThemePreview.DrawPage`. The preview uses a generic layout until the custom one is ready. External Roblox links open in a browser and stay outside the rotation.

### Nested corners

Use `Views/SurfaceGeometry.cs` for rounded cards containing another rounded surface. The outer radius equals the inner radius plus the distance between the outer edges, including the border stroke. The `group inset`, `group roomy` and `group panel` styles provide 8, 12 and 16 units of inset around a 10-unit inner radius. Put gaps between siblings on their panel so the first and last items keep the same edge spacing. Check the hover and expanded states at compact and full widths.

### Music Player

The desktop and UI test projects target the Windows SDK for the media session APIs. The default window starts a Windows watcher only on supported Windows systems. The injectable window constructor keeps headless tests independent of the machine's real playback. `MusicHost` connects the visible window to `IMediaSession` and owns the cover bitmaps. `MusicPlayer` renders the mini, portrait and top bar layouts, handles gestures and emits commands. Docking switches layouts at zero opacity between two short blur fades. A click on the docked title creates a temporary portrait popover that shares the session and cover bitmaps. The top bar stays interactive. Media events update the timeline independently of artwork. At release, seeking sends a single position to the source app.

On Windows, start a track with a long title. Try pause, resume, previous, next and a seek in both views. Switch the active app, check a non-seekable stream and stop playback. Pull away during the two-second docking hold and check the glow fades. Dock the player, open the title, then press Escape. Hold the title for 300 ms and drag down to detach. Check position after resizing and reopening Machy. Verify Reduce motion, minimize, tray restore and reopening with a different track.

### Windows verification checklist

Use a standard Windows account with the desktop Player. Confirm setup passes signature verification, refresh detects the installation, and Launch opens Player with the selected profile. Check the Windows tray, title, backdrops, Studio detection and Discord status if available. Test reversible global settings and media packs against a backup. Check that another launch while Player is open leaves the client settings untouched. After closing Player, restore the settings and compare with the original JSON. Also check the native window controls, scaling and minimize-on-launch behavior. Switch between a preset and a custom profile from Home, reopen the picker, then restart Machy and check the saved selection. On a high-refresh display, try rapid scroll reversals and sidebar navigation with different window backdrops.

## License

Apache 2.0. Machy is independent of Roblox Corporation. Roblox and its marks belong to their respective owners. Live thumbnails come from Roblox.
