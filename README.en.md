# AiDeck

[中文](README.md) | **English**

**A second screen for all your AI apps.** Drag web and desktop AI apps into one window, keep several accounts signed in at once, and see the remaining quota and reset time at the top of each one.

Windows 10 / 11 · installer about 0.4 MB · free and open source · no server

![AiDeck interface mockup](docs/overview-en.jpg)

<sub>Mockup. The AI names, chats and numbers are made up.</sub>

## What's new

**0.6.7** (2026-12-26)

- **Click a name to change it**: type right in the title bar; a click anywhere else, or Enter, saves it, and Esc cancels

**0.6.6** (2026-12-26)

- **A colour for each window, larger names**: several windows of the same AI are easy to tell apart, and the one in use has a solid colour. Change it with ⋯ → Colour
- **Allowances are always shown in full**: the figures grow and shrink with the window; a narrow window gives them a row of their own below the name
- **Clearer swapping**: drag a title onto another window and it says which one you will swap with; drop it to swap

**0.6.5** (2026-12-26)

- **Desktop apps too**: files that a docked AI app such as Claude downloads move to the shelf by themselves; an app dragged out of AiDeck saves in its own way
- The message has a "Back to Downloads" button. To turn it all off: ⋯ on the shelf → Put downloads on the shelf

**0.6.4** (2026-12-26)

- **File shelf**: files you download in a page wait at the bottom of the window, ready to be dragged into any chat. It shows the latest and the previous file; open the folder, delete one or clear all (to the Recycle Bin), or choose another drive
- **Drag pictures across**: from one web chat straight into another
- **New message dots**: a red dot on the window, a red count on its group and a flashing taskbar button
- **Catches up by itself** after sleep or a lost connection, once you are not using the page
- **Tidier interface**: the window in use is outlined, and the menu is grouped
- **What's new** is shown once after an update: everything from the recent versions and how to use it, with new things marked; also in ☰ → What's new
- Window size and position are saved right after a change
- Trial: ☰ → Messages → Wake pages every minute (off by default)

Older versions: [changelog](CHANGELOG.en.md). Already installed? ☰ → Check for updates; how to use it all: ☰ → What's new.

## Why I made this

I use several AI apps every day, and I was spending my time looking for windows.

<sub>Mockups with made-up content: before on the left, with AiDeck on the right.</sub>

1. **The bar at the bottom of the screen fills up.** Every AI app adds another button to the Windows taskbar, until you have to click through them to find the right one.

   ![Before and after: The bar at the bottom of the screen fills up.](docs/1-taskbar-en.jpg)

2. **Several accounts on the same AI.** A normal browser window holds one login at a time, so switching means signing out and in again.

   ![Before and after: Several accounts on the same AI.](docs/2-accounts-en.jpg)

3. **No idea how much quota is left.** You hit a limit halfway through, then dig through each site's settings to find what's left and when it resets.

   ![Before and after: No idea how much quota is left.](docs/3-quota-en.jpg)

4. **Everything is scattered.** Some are web pages, some are desktop apps, all mixed in with other windows and tabs.

   ![Before and after: Everything is scattered.](docs/4-scattered-en.jpg)

5. **Starting over every day.** Open each one, put it in place, sometimes sign in again.

   ![Before and after: Starting over every day.](docs/5-restart-en.jpg)

6. **Not enough room.** Every page brings its own sidebar and extra buttons, so a few side by side fill the screen.

   ![Before and after: Not enough room.](docs/6-space-en.jpg)

I wanted something simple: an extra screen just for AI. Drag something in and it stays, and it's still there next time.

## Alternatives

There are good ones. If one of these already does what you need, use it.

| | Good at | How AiDeck differs |
|---|---|---|
| [Ferdium](https://ferdium.org/) | Chat, office and other web services in one window, multiple accounts, cross-platform | Built for web services, not AI quotas or installed desktop apps |
| [AI Gate](https://github.com/inulute/ai-gate) | Up to three AI sites side by side, cross-platform | Its page doesn't mention several accounts per service, desktop apps or quotas |
| [ChatALL](https://github.com/ai-shifu/ChatALL) | Sending one prompt to many AIs and comparing answers | A different job: AiDeck doesn't broadcast prompts. Archived in October 2026 |
| [Groupy 2](https://www.stardock.com/products/groupy/) | Grouping Windows apps into tabs | Paid and general purpose, not aimed at web accounts or AI quotas |
| [TaskbarQuota](https://github.com/zioder/TaskbarQuota) | Showing AI coding tool usage beside the taskbar | Usage only, doesn't hold the windows |

<sub>Based on public descriptions available in December 2026, not hands-on tests of each. Corrections are welcome.</sub>

**What's different about AiDeck is the combination:** web and desktop apps in one window, several accounts on the same site, and the quota shown on each one.

It also has gaps: Windows only, no prompt broadcasting, and it's a young project.

## Features

- **Drag in** a desktop app by its title bar, a page by its address, or a whole browser window (AiDeck reads the current address)
- **Comes back by itself** with the same windows and layout
- **Clean taskbar**: docked desktop apps no longer take up taskbar space
- **Release** by dragging a title bar out, or right-click → Release. It won't reopen by itself
- **Move files between AIs**: drag a file from a folder into a chat, or a picture from one web chat into another. Downloads wait on a shelf at the bottom, ready to be dragged into any window. The shelf holds downloads and copies only; deleting and clearing use the Recycle Bin. Change its drive in ☰ → File shelf
- **New message dots**: a red dot on the window and its group, and a flashing taskbar button, when a chat page you are not looking at gets a message. Turn it off in ☰ → Messages
- **Catches up by itself** after sleep or a lost connection, once you are not using the page. If a site is still slow, try ☰ → Messages → Wake pages every minute (trial); the site may then count messages as read
- **Folders too**: drag in a folder window or the folder itself, or use ＋ → Folder. The same folder opens next time. Folders go to the "Other" group
- **Separate login per web window**, kept until the site expires it
- **Quota as coloured bars** on each window: the longer the bar, the more is left. Green is plenty, amber is 40% or less, red is 15% or less. Refreshed every 5 minutes by default (change it in ☰)
- **Two limits, two bars**, for example 5 hours and weekly. Narrow windows shorten them; hover to see everything and the reset times
- **Teach it a new site**: open its quota page once and AiDeck remembers
- Categories, one-click layout, enlarge and restore, hide page clutter
- Light, dark or system theme; Simplified and Traditional Chinese, English, Japanese and Korean

For desktop apps, the quota needs one sign-in on the official site, in the window AiDeck opens.

## Supported AI and models

AiDeck has no models of its own and needs no API keys. It opens each provider's own site or app, so **the models you get depend on your account and plan there**.

### Web

All of them can have several accounts. Any AI site that isn't listed can be added by its address.

| AI | Quota | Status |
|---|---|---|
| Muse | Automatic | ✅ Fully tested: several accounts, staying signed in, quota |
| DeepSeek | Set up once | 🟡 Sign-in page opens; not tested after signing in |
| Doubao | Set up once | 🟡 Opens; asked for sign-in in the test region, not tested further |
| Gemini | Automatic | 🟡 Usage page format checked, not tested inside AiDeck |
| Claude, ChatGPT, Grok, Perplexity, Kimi | Automatic | ⚪ Not tested |
| Claude Duet | Automatic, same as Claude | ⚪ Not tested |
| Copilot, Mistral, Qianwen, Yuanbao, ChatGLM, ERNIE Bot, MiniMax, iFlytek Spark | Set up once | ⚪ Not tested |

- **Automatic**: the usage page is built in and read once you're signed in
- **Set up once**: open the service's quota page once and AiDeck remembers it. If the service has no such page, there's nothing to read

### Desktop apps

Most ordinary running apps can be docked by dragging the title bar. These are also listed automatically once installed:

- **International**: Claude, ChatGPT, Codex, Gemini, Antigravity, Muse, Grok, Perplexity, Comet, Copilot, Mistral, Poe, Cursor, Windsurf, Devin, Kiro, Zed, Warp
- **Chinese**: DeepSeek, Doubao, Coze, Kimi, Qianwen, Yuanbao, ima, Zhipu, ERNIE, MiniMax, Hailuo, iFlytek Spark, Metaso, Nano AI, StepFun, Quark, Trae, Qoder, CodeBuddy
- **Local models**: LM Studio, Ollama, Jan, Chatbox, Cherry Studio, AnythingLLM, Open WebUI, Msty, LobeHub

**Status**: 🟡 Claude and Antigravity were tested for docking, restoring and switching, but not for quota. ⚪ The rest are untested; being listed only means AiDeck knows the name.

How many accounts a desktop app can hold is up to that app. For several accounts, add its web version.

## Browsers

AiDeck shows web pages itself, whichever browser you normally use. This table covers dragging pages in, and the fallback window for sites that refuse to sign in.

| | Recognises its windows | Fallback window |
|---|---|---|
| Chrome, Edge | ✓ | ✓ tested |
| Firefox, Brave, Vivaldi | ✓ | ✓ not tested yet |
| Opera, Arc, Zen, LibreWolf, Waterfox, Maxthon | ✓ | |
| 360, QQ Browser, Sogou, 2345, Liebao, UC | ✓ | |

The fallback uses its own folder and leaves your normal browser data alone. AiDeck reads the address bar once, only when you drop a browser window on it, and never looks at the page. If it can't read the address, it asks you to type it.

## Install

Get it from [Releases](../../releases): [`AiDeck-Setup-0.6.7.exe`](../../releases/download/v0.6.7/AiDeck-Setup-0.6.7.exe) (recommended) or [`AiDeck-Portable-0.6.7.zip`](../../releases/download/v0.6.7/AiDeck-Portable-0.6.7.zip) (unzip and run `AiDeck.exe`).

**Requires** 64-bit Windows 10 (1903+) or Windows 11, .NET Framework 4.8 and [WebView2](https://developer.microsoft.com/microsoft-edge/webview2/). Most PCs already have the last two.

The app isn't code-signed, so Windows may show a warning on first run. Once you've checked that the file came from this project, choose More info → Run anyway. `SHA256.txt` has the checksums.

### Let an AI agent install it

Send this repository's link to an agent that can use your PC, and say:

> Follow AGENTS.md in this repository and install AiDeck for me.

[AGENTS.md](AGENTS.md) covers download, checksum and silent install. Sign in to your accounts yourself, and don't give an agent your passwords.

## Updates

AiDeck tells you when a new version is out. **Update now** downloads it, checks its checksum, installs it and reopens AiDeck with your layout and logins intact. You can also use **Check for updates** in ☰, or turn off automatic checks there. The portable version opens the download page instead.

Versions up to 0.4.2 don't have this, so install the new version by hand once.

## Data and privacy

No server, no analytics, no data collection. Layout and logins stay on your PC, separate from the program:

- Installed on C:, or portable: `%LOCALAPPDATA%\AiDeck`
- Installed on another drive: `AiDeck-UserData` at the root of that drive

That folder contains your logins. **Don't share it.** Uninstalling keeps it; delete it by hand if you want it gone.

Checking for updates opens the release page on GitHub and sends no account or usage data. For desktop apps, only the names and sizes of new files in Downloads are looked at. New messages are noticed by comparing text inside the page; nothing is stored or sent. Quotas are read from what each site's usage page displays. Your login data isn't extracted or sent anywhere.

## Limitations

**Quota**
- A redesigned usage page can stop working or need setting up again
- Desktop apps need one extra sign-in on the official site before their quota shows
- Free accounts and some plans may not show a quota at all
- It refreshes every 5 minutes by default, not live. The provider's own page is the authority

**Signing in**
- Logins can't be carried over from your browser. Each window needs its own first sign-in
- Some sites may refuse to sign in inside AiDeck. Use a browser window instead
- AiDeck can't get around regional, simultaneous sign-in or account limits

**Desktop apps**
- They can be moved, resized and lose their system title bar, but their insides can't be changed
- Apps running as administrator can't be docked
- Some have a minimum width and won't go very narrow

**Other**
- 64-bit Windows only. No Mac, Linux or phones
- It can't send one prompt to several AIs, or pass content between windows
- Every web window uses memory, so more windows use more
- Check each platform's terms on automated reading of pages

## Not tested yet

- Windows 11, or any PC other than the developer's
- The AIs marked ⚪ above, and quotas other than Muse
- The full update from inside the app (new in 0.5.0)
- Dropping a whole browser window to read its address
- The fallback sign-in window with Firefox, Brave or Vivaldi
- Building from source on Windows (the current installer was built on Linux)
- The messages shown when .NET Framework 4.8 or WebView2 is missing

If you try any of these, whether it works or not, please open an issue and I'll update the table.

## Build

With .NET SDK 8 or later: `dotnet build -c Release` (output in `build/`). Installer: [NSIS](https://nsis.sourceforge.io/), `makensis installer.nsi`.

## License

[MIT](LICENSE). Third-party components: [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).

Not affiliated with Meta, Anthropic, Google, OpenAI or any other company named here. Trademarks belong to their owners.
