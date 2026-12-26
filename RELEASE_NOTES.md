**0.5.6**

- 新增“其他”分类，可以放文件夹和不是 AI 的软件
- 文件夹可以直接拖进来，也可以点 ＋ → 文件夹；格子显示文件夹的名字，下次打开还是那个文件夹
- New "Other" group for folders and programs that are not AI. Folders can be dragged in or added with ＋ → Folder, and open again next time
- Antigravity 的 Gemini 和 Claude/GPT 两组额度分开显示
- Antigravity's Gemini and Claude/GPT limits are shown apart
- 修复：Antigravity 的额度读不到（Google 把额度移到了新页面）
- 点击额度后马上显示“正在读额度…”，读不到时可以打开额度页查看
- Fixed: Antigravity's limit could not be read since Google moved it to a new page. Clicking a limit now shows that it is being read
- 修复：Claude 改了额度页后，看不到下次重置时间
- Fixed: Claude's reset times were missing since Claude changed its usage page
- 修复：桌面软件拖出去再放回来，额度不用重新登录了，名字和分类也会保留
- Fixed: a desktop app that is dragged out and put back keeps its quota sign-in, name and group
- 看不见的网页不再休眠：切到别的分类或最小化后，AI 的回复照样收得到（会多占一些内存）
- Hidden pages no longer go to sleep, so replies keep arriving while AiDeck is minimised or showing another group

---

**新功能**

- 额度换成彩色小条，一眼看清还剩多少：绿色充足，橙色剩 40% 以下，红色剩 15% 以下
- 有两种额度的（比如 Claude 的 5 小时和每周）两条都显示
- 有新版本时会提示，点“现在更新”自动下载、核对、安装并重新打开

**从 0.4.2 升级：** 旧版没有更新功能，请下载 `AiDeck-Setup.exe` 直接安装一次，布局和登录都会保留。以后就可以在软件里更新。

**下载：** `AiDeck-Setup.exe` 是安装版（推荐），`AiDeck-Portable.zip` 免安装。需要 64 位 Windows 10（1903 或更新）或 Windows 11。安装包没有代码签名，Windows 可能弹出提示。可以用 `SHA256.txt` 核对文件。

目前只有 Muse 完整测试过，其他情况见 README 里的“还没测试的”。欢迎提 Issue。

---

**New**

- Quotas are now coloured bars: green is plenty, amber is 40% or less, red is 15% or less
- Services with two limits, such as Claude's 5-hour and weekly ones, show both
- AiDeck tells you about new versions and can install them by itself

Versions up to 0.4.2 can't update themselves: install `AiDeck-Setup.exe` once by hand. Your layout and logins stay. Only Muse is fully tested so far; see "Not tested yet" in the README.
