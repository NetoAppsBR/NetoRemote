<div align="center">

# NetoRemote

**Automatically skip ads, intros, credits, and "Are you still watching?" prompts — and optionally turn your phone into a full remote mouse & controller for your Windows PC.**

🇺🇸 **English** | 🇧🇷 [Português](README.md)

[![Version](https://img.shields.io/github/v/release/NetoAppsBR/NetoRemote?style=for-the-badge&label=version&color=2563eb)](../../releases/latest)
[![Browsers](https://img.shields.io/badge/Chrome_·_Brave_·_Edge-Extension-38bdf8?style=for-the-badge)](../../releases/latest)
[![Platform](https://img.shields.io/badge/Windows_10%2F11-64--bit-0078D6?style=for-the-badge&logo=windows&logoColor=white)](../../releases/latest)
[![License](https://img.shields.io/badge/license-MIT-16a34a?style=for-the-badge)](LICENSE)

[Download](#-download) • [Two parts](#-how-it-works-in-2-parts) • [Features](#-features) • [Why I made it](#-why-i-made-netoremote) • [How to use](#-part-1--browser-extension-works-standalone) • [FAQ](#-faq) • [Website](https://netoappsbr.github.io/NetoRemote/)

<br>

<img src="docs/preview-extensao.png" alt="NetoRemote Browser Extension" width="340">

&nbsp;&nbsp;&nbsp;

<img src="docs/preview-celular.png" alt="NetoRemote Mobile Remote Control" width="300">

</div>

---

Available in **Portuguese (default)** and **English** (switch languages anytime inside the browser extension, in the phone app's **More (`+`)** tab, or in the local PC panel).

No ads, no tracking, no subscriptions, and 100% free.

## 🧩 How it works in 2 parts

You choose how you want to use it:

| Part | What it does | Needs Windows app? |
| :--- | :--- | :--- |
| **Part 1 — Browser Extension** | Automatically skips ads, intros, recaps, credits (next episode), and confirms *"Are you still watching?"* on its own. | **No** — just load the extension in Chrome, Brave, or Edge. |
| **Part 2 — Remote Mouse & Control (Optional)** | Control mouse, touchpad, Air Mouse, keyboard, volume, media, VLC, safe shutdown, and Alexa voice commands from your phone. | **Yes** — lightweight Windows 10/11 app + private Tailscale HTTPS connection. |

> If you only want auto-skip in your browser, follow **Part 1** only and ignore the rest.

---

## ✨ Features

- **4 independent auto-skip toggles:** turn on only what you want inside the extension popup — skip ads, skip intros/recaps, next episode in credits, and confirm *"Are you still watching?"*.
- **5-second countdown with Cancel (`Esc`):** before skipping intros or advancing during credits, NetoRemote gives you 5 seconds to cancel if you want to watch.
- **Portuguese & English built in:** switch **PT / EN** anytime directly in the extension popup, in the phone app (**More `+`** tab), and in the local PC panel.
- **Works across major streaming sites:** YouTube, Netflix, Prime Video, Disney+, Max (HBO Max), Crunchyroll, plus automatic button detection on compatible HTML5 video players (Portuguese and English).
- **Touchpad, side scroll & Air Mouse (Part 2):** move the cursor with your finger, scroll smoothly using the right-hand scroll rail, or tilt your phone to steer the pointer.
- **Live keyboard & Draft mode (Part 2):** type directly onto your PC or compose longer messages before sending, with arrow keys, `Enter`, `Esc`, `F1–F12`, and quick shortcuts (`Alt+Tab`, `Ctrl+C/V`, `Win+D`, `Alt+F4`).
- **Smart media & VLC routing (Part 2):** automatically targets the player in focus — when VLC is focused, media and ±10s seek commands go straight to VLC instead of background browser tabs.
- **Shortcuts, Macros, Presentations & Clipboard (Part 2):** launch pre-registered sites or apps, trigger multi-step macros in one tap, control presentation slides, and send or fetch clipboard text.
- **Safe PC power control (Part 2):** lock, sleep, restart, or shut down from the couch — always with a 30-second countdown and a **Cancel** button on the PC, on your phone, or by voice.
- **Optional Alexa voice control (Part 2):** off by default; uses **Sinric Pro** for voice commands like volume, mute, pause, skip intro, next episode, or cancel shutdown.
- **100% local & private by design:** no external servers, no telemetry, no router port forwarding, and **never** uses Tailscale Funnel (public internet exposure).

---

## 💬 Why I made NetoRemote

Hi, I'm Neto. I created NetoRemote because I wanted to watch movies, shows, and videos on my PC from the couch without getting up every few minutes to skip ads, skip intros, or adjust the mouse and volume — and without paying subscriptions or installing bloated ad-filled apps. I make the product decisions and test everything on my own PC and phone, building the code with help from AI tools. If something doesn't work or a streaming site changes a button, [let me know](../../issues) and I'll do my best to improve it.

---

## 📥 Download

Download the latest version from **[Releases](../../releases/latest)**:

| Package | File | Best for |
| :--- | :--- | :--- |
| **Part 1 — Extension Only (ZIP)** | `NetoRemote-Extensao-v1.0.0.zip` | Anyone who just wants automatic ad/intro/credits skipping in Chrome, Brave, or Edge |
| **Part 2 — Full Project / Windows (ZIP)** | Source / Release ZIP | Anyone who also wants the phone touchpad, keyboard, VLC, and Alexa remote control on Windows 10/11 |

### Verifying file integrity (SHA-256)
Every Release includes `SHA256SUMS.txt`. To verify your download in PowerShell:

```powershell
Get-FileHash .\NetoRemote-Extensao-v1.0.0.zip -Algorithm SHA256
```

Compare the output hash with `SHA256SUMS.txt` on the **[Releases](../../releases/latest)** page.

> **Windows SmartScreen notice (Part 2):** download NetoRemote only from the official **[Releases](../../releases/latest)** page and verify the **SHA-256** hash before running. Because this is a free independent project without a paid code-signing certificate, Windows may show a warning on first run.

---

## 🚀 Part 1 — Browser Extension (works standalone)

### Supported sites
- **YouTube**
- **Netflix**
- **Prime Video**
- **Disney+**
- **Max (HBO Max)**
- **Crunchyroll**
- Other sites with compatible HTML5 video players (automatic detection of common skip buttons in English and Portuguese).

### How to install the extension only (Chrome, Brave, or Edge)
1. Download **`NetoRemote-Extensao-v1.0.0.zip`** from **[Releases](../../releases/latest)** and extract it to a permanent folder (for example, inside *Documents*). **Do not delete or move** that folder after loading it in your browser.
2. Open your browser's extensions page:
   - **Chrome:** `chrome://extensions`
   - **Brave:** `brave://extensions`
   - **Edge:** `edge://extensions`
3. Turn on **Developer mode** (top-right corner).
4. Click **Load unpacked** and select the **`NetoRemote-Extensao`** folder (the folder containing `manifest.json`).
5. Done! Click the **NetoRemote** icon in your browser toolbar to choose your language (**PT / EN**) and auto-skip preferences.

*(Alternative: if you downloaded the full repository via **Code → Download ZIP**, simply select the `extension` folder.)*

> **Note about YouTube ads:** when skipping a YouTube ad, the browser may briefly show a top bar for ~1 second. This is expected — it allows sending a real click accepted by the YouTube player.

---

## 📱 Part 2 (Optional) — Remote Mouse & Control on Windows

### 1. Install the Windows app
1. Download the full project (**Code → Download ZIP** or from Releases) and extract it on your PC.
2. Inside the extracted folder, double-click `installer\instalar.bat`.
3. The installer checks dependencies (.NET 10 and Tailscale), builds and installs the app, and places the **NetoRemote** icon in the Windows system tray (near the clock).
4. To update later without losing your settings, just run `instalar.bat` again.

### 2. Set up private phone access (Tailscale — one-time setup)
NetoRemote uses **Tailscale** to create a private, encrypted HTTPS tunnel between your PC and phone with zero router port forwarding.
1. Sign in to **Tailscale** on both your PC and phone using the **same account**.
2. In the Tailscale dashboard (`login.tailscale.com`):
   - Enable **MagicDNS** and **HTTPS Certificates**.
   - Under **Machines → your PC → menu (...)**, enable **Disable key expiry** so access doesn't expire automatically.
   - *Privacy tip:* use a neutral machine name (e.g. `livingroom-pc`), since HTTPS certificate logs are public.
3. In the Tailscale phone app, enable **VPN On Demand** (if available).
4. If you weren't signed in to Tailscale yet during installation, run `installer\instalar.bat` one more time to finish HTTPS setup.

> NetoRemote **never** exposes your PC to the public internet (it works strictly inside your private Tailscale network).

### 3. Connect your phone (Home Screen app)
1. Right-click the **NetoRemote** tray icon → **Parear celular** (Pair phone).
2. Scan the **QR Code** with your phone camera and open it in **Safari** (iPhone) or **Chrome** (Android).
3. Tap **Share → Add to Home Screen** to use NetoRemote full-screen like a native app.
4. Open the **NetoRemote** icon on your Home Screen, switch to **EN** if you like, and enter the **6-digit one-time code** shown on your PC. Done!

### 4. Connect the extension to remote control (optional)
1. If you installed the Windows app, you can also load the extension from `%LOCALAPPDATA%\Programs\NetoRemote\extension` (or keep using the folder you already loaded).
2. Open the extension popup and under **Remote Control (Optional)** turn on **"Enable remote mouse & control"**.
3. Generate a **6-digit code** in the NetoRemote local panel on your PC, enter it in the extension, and click **"Pair Extension"**.

### 5. Control VLC Media Player (optional)
1. In VLC, open **Tools → Preferences** → select **All** (bottom-left corner).
2. Under **Interface → Main interfaces**, check **Web**.
3. Under **Interface → Main interfaces → Lua**, set a password in *Lua HTTP* and save.
4. **Close and reopen VLC.**
5. In the NetoRemote local panel, enter the same password and click **Test VLC Connection**.

### 6. Alexa voice commands (optional, via Sinric Pro)
1. In the [Sinric Pro portal](https://portal.sinric.pro), create **1 TV device** (e.g. *Computer* / *Computador*).
2. Copy **App Key**, **App Secret**, and **Device ID** and paste them into the Alexa section of the NetoRemote local panel.
3. In the Alexa app, create custom routines such as *"next episode"*, *"skip intro"*, *"pause show"*, or *"cancel shutdown"*.

---

## 🔒 Privacy, Security & Known Limitations

- **Everything runs locally** on your PC and browser — no personal data is sent to third-party servers.
- Passwords and tokens saved by the Windows app are encrypted with **Windows DPAPI** and never stored in code.
- Each paired phone or extension receives its own revocable token.
- **Standard Windows & mobile limitations:** remote control does not work while the PC is off, asleep, or on the Windows sign-in screen; Windows blocks remote input on the lock screen, UAC prompts, and `Ctrl+Alt+Del`. Elevated (Administrator) windows block input by default (the phone shows a notice, and an opt-in setting exists in the local panel, off by default).

---

## ❓ FAQ

<details>
<summary><b>Do I need to install the Windows app if I only want to skip ads and intros?</b></summary>

No. **Part 1 (the browser extension)** works 100% on its own in Chrome, Brave, and Edge. The optional remote control toggle is turned off by default.

</details>

<details>
<summary><b>Why does a bar briefly appear at the top of the browser when skipping a YouTube ad?</b></summary>

That is the browser's own built-in notice when an extension sends a real click accepted by YouTube. It shows for about 1 second just to click the official skip button and closes right away.

</details>

<details>
<summary><b>Does it work on both iPhone and Android? Do I need the App Store or Play Store?</b></summary>

Yes, it works on both iPhone (Safari) and Android (Chrome) as a full-screen Home Screen web app — no app store download required. Scan the QR code from the PC panel and tap **Add to Home Screen**.

</details>

<details>
<summary><b>Does NetoRemote expose my PC to the public internet?</b></summary>

No. Part 2 uses **Tailscale Serve** (private HTTPS inside your own Tailscale network only) and never uses Tailscale Funnel or router port forwarding. Only devices signed into your private Tailscale network and paired with a one-time 6-digit code can connect.

</details>

<details>
<summary><b>A streaming site stopped skipping intros or next episode. What should I do?</b></summary>

First, reload the extension on your browser's extensions page and refresh (`F5`) the video tab. Streaming websites frequently update their button layouts — if a site changed, please open an issue using **[Report a problem](../../issues/new/choose)** or update the rules in `extension/selectors.json`.

</details>

<details>
<summary><b>How do I uninstall completely?</b></summary>

- **Part 1 (Extension):** remove it from your browser's extensions page and delete the extracted folder.
- **Part 2 (Windows):** run `installer\desinstalar.ps1` in PowerShell. It removes only NetoRemote and its Tailscale Serve rule.

</details>

---

## ❤️ Support the project

**NetoRemote** is free, open-source, and independently developed. If it helped you, leaving a **Star ⭐** at the top of this page helps a lot!

If you're in Brazil and want to support via **Pix**, click the copy icon on the right:
```text
969c9844-a6cc-426d-a8fd-e718f8aabb32
```

Also check out my other free Windows project: **[NetoRGB](https://netoappsbr.github.io/NetoRGB/)** — simple, unified RGB LED control for your PC.

---

## 📄 License & Disclaimer

- **License:** distributed under the **MIT License**. See [`LICENSE`](LICENSE) for details.
- **Security:** to report a security issue privately, see [`SECURITY.md`](SECURITY.md).
- **Disclaimer:** provided **"as is", without warranty of any kind, at your own risk**.
- **Non-affiliation:** NetoRemote is an independent project and is **not affiliated with, sponsored by, or endorsed by** YouTube, Google, Netflix, Amazon/Prime Video/Alexa, Disney+, Max, Crunchyroll, Tailscale, VideoLAN (VLC), or Sinric Pro.
