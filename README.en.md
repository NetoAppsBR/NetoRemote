# NetoRemote

🇧🇷 [Português](README.md) | 🇺🇸 **English**

Automatically skip ads, intros, credits, and "Are you still watching?" prompts across your streaming sites — and optionally turn your phone into a **full remote mouse & controller** for your Windows PC.

Available in **Portuguese (default)** and **English** (switch languages anytime inside the browser extension, in the phone app's **More (`+`)** tab, or in the local PC panel).

No ads, no tracking, no subscriptions, and 100% free.

---

## How the project is split into 2 parts

Choose what you need:

| Part | What it does | Needs Windows app? |
|---|---|---|
| **Part 1 — Browser Extension** | Automatically skips ads, intros, recaps, credits (next episode), and confirms *"Are you still watching?"* on its own. | **No** — just load the extension in Chrome, Brave, or Edge. |
| **Part 2 — Remote Mouse & Control (Optional)** | Control mouse, keyboard, volume, media, VLC, and safe PC shutdown from your phone (or by voice via Alexa). | **Yes** — lightweight Windows 10/11 app + private Tailscale connection. |

> If you only want auto-skip in your browser, follow **Part 1** and ignore the rest.

---

## Part 1 — Browser Extension (works standalone)

### Features
- **Skip ads** automatically as soon as the official button appears (including YouTube).
- **Skip intros and recaps** with a 5-second countdown and a **Cancel** button (`Esc`).
- **Auto next episode** during credits (also with a 5-second Cancel window).
- **Confirm *"Are you still watching?"*** automatically so playback doesn't pause.
- Toggle each feature on/off independently and switch **PT / EN** right inside the extension popup.

### Supported sites
- **YouTube**
- **Netflix**
- **Prime Video**
- **Disney+**
- **Max (HBO Max)**
- **Crunchyroll**
- Other sites with compatible HTML5 video players (automatic detection of common skip buttons in Portuguese and English).

### How to install the extension only (Chrome, Brave, or Edge)
1. Download **`NetoRemote-Extensao-v1.0.0.zip`** from the **Releases** tab (on the right side of this page) and extract it to a permanent folder (e.g., *Documents*). **Do not delete or move** that folder after loading it.
2. Open your browser's extensions page:
   - **Chrome:** `chrome://extensions`
   - **Brave:** `brave://extensions`
   - **Edge:** `edge://extensions`
3. Enable **Developer mode** (top right corner).
4. Click **Load unpacked** and select the **`NetoRemote-Extensao`** folder (the folder containing `manifest.json`).
5. Done! Click the **NetoRemote** icon in your browser toolbar to choose your language (**PT / EN**) and auto-skip preferences.

*(Alternative: if you downloaded the full repository via **Code → Download ZIP**, select the `extension` folder.)*

> **Note about YouTube ads:** when skipping a YouTube ad, the browser may briefly show a top bar for ~1 second. This is expected and allows sending a real click accepted by the YouTube player.

---

## Part 2 (Optional) — Remote Mouse & Control on Windows

Want to control your PC from the couch with your phone? Part 2 adds:
- **Touchpad mouse (with side scroll rail), Air Mouse, and live keyboard** on your phone screen.
- **Media & volume controls** for Windows, browser tabs, and **VLC**.
- **Safe shutdown/restart** with a 30-second countdown and Cancel button on the PC, phone, or by voice.
- **Alexa voice commands** (optional, via Sinric Pro).

### 1. Install the Windows app
1. Download the full project (**Code → Download ZIP**) and extract it on your PC.
2. Inside the extracted folder, double-click `installer\instalar.bat`.
3. The installer checks dependencies (.NET 10 and Tailscale), builds the app, and places the **NetoRemote** icon in the Windows system tray.
4. To update later without losing your settings, just run `instalar.bat` again.

### 2. Set up private phone access (Tailscale — one-time setup)
NetoRemote uses **Tailscale** to create a private, encrypted connection between your PC and phone without opening router ports.
1. Sign in to **Tailscale** on both your PC and phone using the **same account**.
2. In the Tailscale dashboard (`login.tailscale.com`):
   - Enable **MagicDNS** and **HTTPS Certificates**.
   - Under **Machines → your PC → menu (...)**, enable **Disable key expiry**.
   - *Privacy tip:* use a neutral machine name (e.g., `livingroom-pc`), since HTTPS certificate logs are public.
3. In the Tailscale phone app, enable **VPN On Demand** (if available).
4. If you weren't signed in to Tailscale yet during installation, run `installer\instalar.bat` one more time to finish HTTPS setup.

> NetoRemote **never** exposes your PC to the public internet (it works strictly inside your private Tailscale network).

### 3. Connect your phone (Home Screen app)
1. Right-click the **NetoRemote** tray icon → **Parear celular** (Pair phone).
2. Scan the **QR Code** with your phone camera and open it in **Safari** (iOS) or **Chrome** (Android).
3. Tap **Share → Add to Home Screen** to use it full-screen like a native app.
4. Open the **NetoRemote** icon on your Home Screen, switch to **EN** if you like, and enter the **6-digit code** shown on your PC.

### 4. Connect the extension to remote control (optional)
1. If you installed the Windows app, you can also load the extension from `%LOCALAPPDATA%\Programs\NetoRemote\extension` (or keep using the folder you already loaded).
2. Open the extension popup, under **Remote Control (Optional)** turn on **"Enable remote mouse & control"**.
3. Generate a **6-digit code** in the NetoRemote local panel, enter it in the extension, and click **"Pair Extension"**.

### 5. Control VLC (optional)
1. In VLC, open **Tools → Preferences** → select **All** (bottom left).
2. Under **Interface → Main interfaces**, check **Web**.
3. Under **Interface → Main interfaces → Lua**, set a password in *Lua HTTP* and save.
4. **Close and reopen VLC.**
5. In the NetoRemote local panel, enter the same password and click **Test VLC Connection**.

### 6. Alexa voice commands (optional, via Sinric Pro)
1. In [Sinric Pro](https://portal.sinric.pro), create **1 TV device**.
2. Copy **App Key**, **App Secret**, and **Device ID** into the Alexa section of the NetoRemote local panel.
3. Create custom routines in the Alexa app (e.g., next episode, skip intro, pause, cancel shutdown).

---

## Privacy & Security

- **Everything runs locally** on your PC and browser.
- **No personal data is sent** to third-party servers.
- Tokens and passwords saved by the Windows app are encrypted with Windows DPAPI and **never** stored in code.
- Each paired phone or extension receives its own revocable token.

---

## Troubleshooting & Known Limitations

- **Phone says "Disconnected":** confirm Tailscale is enabled on your phone, no other VPN is active at the same time, and your PC is awake.
- **Mouse/keyboard doesn't work on a specific window:** that window was launched as Administrator. Windows blocks remote input on elevated windows by default (there is an optional setting in the local panel, off by default). Lock screen and UAC prompts are always protected by Windows.
- **Uninstall Part 2 (Windows):** run `installer\desinstalar.ps1` in PowerShell.

---

## License

Distributed under the **MIT** license. See [LICENSE](LICENSE) for details.
