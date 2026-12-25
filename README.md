# Orbit AI Browser

Orbit is a Windows x64 desktop browser for using several AI chats side by side.
Each pane has its own address bar and navigation. Switch between columns, rows
and a grid, or use Control to share a prompt with selected chats.

## Screenshots

**Two-pane launchpad** · Choose a different AI or enter a web address in each pane.

[![Two Orbit launchpads side by side with independent address bars and AI shortcuts](screenshots/launchpad.png)](screenshots/launchpad.png)

**Nine-pane grid** · Arrange nine views in three rows and three columns.

[![Nine color-coded Orbit panes in a three-by-three grid](screenshots/grid.png)](screenshots/grid.png)

**Nine columns with Master Control** · View nine panes side by side and use the shared prompt box to send a message to selected chats.

[![Nine Orbit launchpads in columns above the Master Control panel and shared prompt box](screenshots/columns.png)](screenshots/columns.png)

## Build on Windows

1. Use 64-bit Windows with .NET Framework 4.8 and the [Edge WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/).
2. Get the [Microsoft.Web.WebView2 1.0.3719.77 SDK](https://www.nuget.org/packages/Microsoft.Web.WebView2/1.0.3719.77) from NuGet using Download package. Rename the downloaded .nupkg to .zip and extract it.
3. Open Command Prompt in this source folder. Run `build.cmd "C:\path\to\extracted-package"` using the directory containing lib and runtimes. If the package is already in your default NuGet cache, simply run `build.cmd`.
4. Start `Orbit.exe`. Keep both generated DLLs beside it. Close Orbit before rebuilding.

## Privacy and use

Orbit uses a shared WebView2 profile for all views. AI services are independent
third parties. Review your selection before sending. Live fill shares drafts
before submission. Website updates can affect automated filling and sending.
DeepSeek Harness is optional and must be installed separately.

## Using Orbit
Double-click Orbit.exe. Keep both DLL files beside it. Windows x64 with
.NET Framework 4.8 and the Microsoft Edge WebView2 runtime is expected.

Each launch starts with two blank launchpads. Click a service or type
a website address and press Enter. Click inside a site to type prompts,
upload files or follow links. Each site controls its own account and features.
Ctrl+L inside a page selects its address bar. Use the house for the launchpad.

New view opens another launchpad. Grid, Columns and Rows arrange all
views. Scroll if the minimum view sizes exceed your screen.
The two opposing arrows move a view one place forward, wrapping to
the first position. The frame button focuses a view and the grid icon
restores the others. Hover over any toolbar button for its function.
The x closes a view immediately. Finish or save drafts before closing.

Each view has independent navigation. All views share one WebView2
profile in %LOCALAPPDATA%\OrbitAI\Browser, separate from your regular
browser. Sign-ins may persist. Open pages and layouts reset on exit.
Some providers may restrict sign-in in embedded browsers or require a popup.

Use New view repeatedly to open more panes. Select Muse AI on any launchpad to open https://muse.ai/.
Meta AI, DeepSeek chat and Higgsfield are also available on every launchpad.

DeepSeek Chat opens the website. DeepSeek Harness docks the installed
Windows app in the pane. If already open, its existing window moves here.
Use Release Harness to desktop before switching back to web navigation.
Closing the pane also releases Harness. One Harness window is shared.

Harness stays a native window positioned over the pane for keyboard input.
Click its chat field to type. Release it before moving it separately.

Orbit sizes Harness to the normal pane bounds. Use focus for more space. Internal scrollbars are a fallback if a window refuses the requested size.



## Control pane
Open the chats you want, then click Control in the top bar.
Check individual pane numbers or Master to select all recognized AI sites
and docked Harness. Custom HTTPS sites require individual selection.
Selection includes checked panes hidden by focus mode. Check the list
before sending. Navigation can clear selection.

Type a shared prompt. Enter adds a line. Fill copies the prompt into
eligible chat boxes. Live fill sends drafts to checked pages after a
600 ms pause, even before submission. Leave it off to compose privately.
Hiding Control disables Live fill. Clearing a live draft can clear text
previously filled by Orbit. Separate drafts are left in place.

Send fills and clicks a recognized send button on each selected chat.
Successful clicks uncheck their panes. Verify replies on each site.
A click does not confirm delivery. Sites may use credits or run actions.
If a site reports a missing editor or button, open its chat or send manually.
Harness must expose an editable chat field and Send message button to
Windows accessibility. Orbit uses a temporary local copy of its process
for that action. No added software or API keys are needed.
The build embeds route.js. Run Orbit.exe --test-control for local tests.

## Delivery status
Orbit checks the filled text again after the page updates, waits for
the send control, and never retries a click after issuing it.
Submitted means the editor cleared. Page changed means the site
navigated after the click. Check send means the click was issued but
Orbit could not verify the result. Always check the reply before retrying.
Orbit.exe --columns opens nine AI sites plus a launchpad for Harness.
If a sign-in dialog appears after sending, check the pane for Sign in required. Sign in directly and confirm whether the message was submitted before retrying.

