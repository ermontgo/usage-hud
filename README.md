# Usage HUD

Usage HUD is a local companion for the accounts you already use while coding.

- **Cursor** shows the included-plan percent for the current billing period, and the reset time when the capsule or widget is expanded.
- **Copilot** shows premium requests used against your personal allowance.
- **Claude** shows the higher of the 5-hour and 7-day Claude Code windows. The expanded view lists both, plus an Opus week when Claude reports one.
- **Agents** shows how many Cursor cloud agents are running. An agent that just finished replaces that summary for about 8 seconds, then stays in the list for 12 hours.

Nothing is sent to a server this app operates. Credentials stay in the macOS Keychain or Windows PasswordVault.

The Mac notch capsule and the Windows 11 widget read the same `Hud.Core` snapshot.

## Mac

macOS has no public Dynamic Island API. Usage HUD draws its own capsule.

- On a notched display the resting capsule shares the camera housing and hangs a few points below it. The housing has no pixels, so the icons live in that lip. The window is not allowed to slide the rest of the way down into the desktop.
- On a display without a notch it sits in the menu bar, centered.
- Collapsed, each source is an icon plus its percent. Agents are an icon, filled while one is running. Names appear when the island is expanded.
- Hover expands it downward. Click pins it open. Right-click, or the buttons on the expanded capsule, opens Settings and Quit. There is no separate menu-bar icon.
- Only sources you have set up appear. Cursor appears after its browser sign-in, Copilot after a GitHub token or `gh auth token`, Claude after a Claude Code session, and agents after a Cursor API key.

A push to `main` runs the tests and publishes downloadable artifacts from GitHub Actions. A `v*` tag also attaches those files to a GitHub Release.

On a Mac, with Xcode's command-line tools and the .NET 10 SDK:

```bash
./scripts/publish-macos.sh
```

That writes `artifacts/UsageHUD-osx-arm64.zip` or `artifacts/UsageHUD-osx-x64.zip`, a self-contained `Usage HUD.app`. Pass both runtime names to build both. The shell looks for `Hud.Worker` next to itself, or the path in `USAGEHUD_WORKER`.

`cd macos && make app` still compiles only the Swift shell into `macos/Usage HUD.app`.

The worker listens on `127.0.0.1` and writes `~/Library/Application Support/UsageHUD/worker.json` with the port and a bearer token. That file is readable only by your user.

### Sign in

**Cursor usage** is a browser approval that Usage HUD owns. Settings opens `https://cursor.com/loginDeepControl` with a PKCE challenge and `redirectTarget=cli`. After you approve it, the app polls `https://api2.cursor.sh/auth/poll` and stores the refresh token in the Keychain. Later polls call `GetCurrentPeriodUsage` and refresh through `https://api2.cursor.sh/oauth/token` into that same store.

This is not the IDE session. Current Cursor installs keep the desktop token as `cursor-safe-storage` ciphertext in `state.vscdb`, and a copied `WorkosCursorSessionToken` cookie expires quickly. Usage HUD does not read either one, and it does not read an `agent login` session. Those stores belong to other apps, and rotating their refresh tokens can sign them out.

The included-usage call is a private Cursor endpoint. If it is rejected, the meter says so and Settings offers the approval step again.

**Cloud agents** use a separate Cursor API key from the Cursor dashboard. Paste it in Settings. It is stored in the Keychain. The key lists agents at `GET https://api.cursor.com/v1/agents`. It does not return the plan percent. An admin key is a team-spend credential and is not accepted as the personal meter.

**Copilot** uses `gh auth token` when the GitHub CLI is already signed in. Otherwise paste a GitHub token, or set `USAGEHUD_GITHUB_CLIENT_ID` (and `USAGEHUD_GITHUB_CLIENT_SECRET` when GitHub requires it) and use the device-code button. The meter reads `GET /users/{username}/settings/billing/premium_request/usage`. When Copilot is billed by an organization, that endpoint omits you. The capsule shows **Org plan** instead of a made-up percent.

**Claude** is read-only. On a Mac the worker reads the Keychain item `Claude Code-credentials` with `security`, which is how Claude Code writes it, or `~/.claude/.credentials.json`. It calls `GET https://api.anthropic.com/api/oauth/usage` and does not refresh the token. Refreshing rotates Claude Code's refresh token and can log Claude Code out. An expired token keeps the last reading and asks you to open Claude Code. An API-key login has no plan windows, so the meter says **API key**.

### How often it polls

Usage is read about once a minute. Claude is read at most every two minutes. Agents are read about every 15 seconds while one is running, and once a minute otherwise. A failed read keeps the last good snapshot and marks it stale.

## Windows

Windows uses the official Widgets board, the one opened from the taskbar. It is not a taskbar-gap overlay.

On Windows 11, with the .NET 10 SDK:

```powershell
./scripts/publish-windows.ps1
```

That writes `artifacts/UsageHUD-win-x64.msix` and `artifacts/UsageHUD-win-x64.cer`. Pass `win-arm64` as well to build that architecture. This Linux tree cannot compile the Windows project.

To sign every build with the same certificate, run `./scripts/new-windows-signing-cert.ps1` once. It writes `artifacts/signing/UsageHUD.cer`, `UsageHUD.pfx`, and the base64 secret value. Install the `.cer` once into Trusted Root Certification Authorities and Trusted People. Put the password and the base64 line into the `USAGEHUD_PFX_PASSWORD` and `USAGEHUD_PFX_BASE64` Actions secrets. Until `USAGEHUD_PFX_BASE64` is set, publish signs with `artifacts/signing/UsageHUD.pfx` when that file exists, and otherwise with a new self-signed certificate for that build.

Install the `.msix`. Opening Usage HUD from the Start menu opens the sign-in window. A sideloaded widget stays out of the board until Developer Mode is on: Settings, System, For developers. Then press Win+W, choose the plus beside your picture, and add **Usage HUD**. The small card shows only the sources that are set up. The medium card adds each source's detail and the agent list when an API key is saved. **Settings** on the card opens the WinUI window. A finished agent leads the card with "Done" until the next refresh.

Click **Settings** on the card. That opens the WinUI 3 window, which uses Mica, the system theme, and Segoe. Sign-in is the same Cursor browser approval, the same API key, and the same GitHub token. On Windows those secrets go in PasswordVault. Claude's credential file is `%USERPROFILE%\.claude\.credentials.json`. The Windows package does not use the Mac worker.

The widget provider's class id is `B7C2A1E4-5F30-4C1A-9D2E-8A6F0C3B71D4`. The Widgets host launches `Hud.Windows.exe -RegisterProcessAsComServer`.

## Tests

From the repo root, with the .NET 10 SDK:

```bash
dotnet test tests/Hud.Core.Tests/Hud.Core.Tests.csproj
```

The tests cover the Cursor login and refresh parsers, included-usage percent, agent classification, the eight-second done headline, Copilot's shared allowance, the org-plan response, Claude's tighter window, the API-key and expired-session cases, both Adaptive Card sizes, and a session that reads all four sources. They do not call the network.

The notch capsule and the pinned widget have to be checked on a Mac and on Windows 11.
