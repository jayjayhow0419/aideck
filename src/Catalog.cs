using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;

namespace AiDeck
{
    class Found { public string Name, AppId, Exe, Args; }

    /// <summary>Well-known AI services, and the AI programs that are installed on this computer.</summary>
    static class Catalog
    {
        public static readonly string[][] Web = {
            new[] { "Muse", "https://muse.ai/" }, new[] { "Claude Duet", "https://claude.ai/duet" }, new[] { "Claude", "https://claude.ai/" }, new[] { "ChatGPT", "https://chatgpt.com/" },
            new[] { "Gemini", "https://gemini.google.com/app" }, new[] { "Grok", "https://grok.com/" }, new[] { "Perplexity", "https://www.perplexity.ai/" }, new[] { "Copilot", "https://copilot.microsoft.com/" },
            new[] { "Mistral", "https://chat.mistral.ai/" }, null,
            new[] { "DeepSeek", "https://chat.deepseek.com/" }, new[] { "豆包", "https://www.doubao.com/chat/" }, new[] { "千问", "https://www.qianwen.com/" }, new[] { "Kimi", "https://www.kimi.com/" },
            new[] { "元宝", "https://yuanbao.tencent.com/" }, new[] { "智谱清言", "https://chatglm.cn/" }, new[] { "文心", "https://yiyan.baidu.com/" }, new[] { "MiniMax", "https://agent.minimaxi.com/" }, new[] { "讯飞星火", "https://xinghuo.xfyun.cn/" } };

        // 按开始菜单里的名字认；没列出的软件仍然可以直接拖进来
        static readonly Regex Known = new Regex(@"^(claude|chatgpt|codex|gemini|antigravity|muse|grok|perplexity|comet|microsoft copilot|copilot|m365 copilot|mistral|le chat|poe|cursor|windsurf|devin|kiro|zed|warp|trae|qoder|codebuddy|workbuddy|"
            + @"deepseek|harness|豆包|doubao|扣子|coze|kimi|千问|通义|qwen|qianwen|tongyi|元宝|腾讯元宝|yuanbao|ima|智谱|chatglm|autoglm|z\.?ai|zcode|文心|文小言|ernie|minimax|海螺|讯飞星火|星火|秘塔|纳米ai|纳米 ai|阶跃|跃问|stepfun|mimo|夸克|quark|"
            + @"lm studio|ollama|jan|chatbox|cherry studio|anythingllm|open webui|msty|lobehub|lobechat|openclaw|hermes)(?![a-z])", RegexOptions.IgnoreCase);
        static readonly Regex Not = new Regex("uninstall|卸载|官网|website|帮助|help|手册|readme|updater|修复|setup|安装", RegexOptions.IgnoreCase);
        public static bool IsAi(string name) => Known.IsMatch(name.Trim()) && !Not.IsMatch(name);

        /// <summary>One of the chat sites in the list: only there new text means a new message.</summary>
        public static bool IsChat(string url) { var h = Store.Host(url); return h != "" && Web.Any(w => w != null && Store.Host(w[1]) == h); }

        public static List<Found> Apps;   // null while still looking

        public static void Look()
        {
            var t = new Thread(() => { try { Apps = Scan(); } catch (Exception e) { Program.Note("查找软件: " + e.Message); Apps = new List<Found>(); } }) { IsBackground = true, Priority = ThreadPriority.BelowNormal };
            t.SetApartmentState(ApartmentState.STA); t.Start();
        }
        static List<Found> Scan()
        {
            var res = new List<Found>(); dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
            foreach (dynamic i in shell.NameSpace("shell:AppsFolder").Items())
            {
                string name = i.Name; if (string.IsNullOrEmpty(name) || !IsAi(name)) continue;
                string id = i.Path, target = i.ExtendedProperty("System.Link.TargetParsingPath") as string ?? "", args = i.ExtendedProperty("System.Link.Arguments") as string ?? "";
                bool packaged = id.Contains("!");
                bool direct = !packaged && target.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && !target.EndsWith("\\Update.exe", StringComparison.OrdinalIgnoreCase);
                if (!packaged && target != "" && !target.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) continue;     // links to pages and documents
                if (res.Any(r => r.Name == name && r.Exe == (direct ? target : ""))) continue;
                res.Add(new Found { Name = name, AppId = direct ? "" : id, Exe = direct ? target : "", Args = direct ? args : "" });
            }
            return res.OrderBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }
    }
}
