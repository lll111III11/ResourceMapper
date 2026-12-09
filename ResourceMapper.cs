// ResourceMapper - SCP:SL LabAPI trial plugin (试行版)
// Maps loaded Unity resources / game objects by instance and records Resources.Load / AssetBundle calls.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using CommandSystem;
using HarmonyLib;
using LabApi.Features;
using LabApi.Features.Console;
using LabApi.Features.Wrappers;
using LabApi.Loader.Features.Paths;
using LabApi.Loader.Features.Plugins;
using UnityEngine;
using Object = UnityEngine.Object;
using Logger = LabApi.Features.Console.Logger;

namespace ResourceMapper
{
    public sealed class ResourceMapperPlugin : Plugin
    {
        public static ResourceMapperPlugin Instance { get; private set; }
        private Harmony _harmony;

        public override string Name { get { return "ResourceMapper"; } }
        public override string Description { get { return "试行版"; } }
        public override string Author { get { return "lll111III11"; } }
        public override Version Version { get { return new Version(0, 1, 0, 0); } }
        public override Version RequiredApiVersion { get { return LabApiProperties.CurrentVersion; } }

        public override void Enable()
        {
            Instance = this;
            ResourceMap.Reset();
            try
            {
                _harmony = new Harmony("resourcemapper.patch");
                _harmony.PatchAll(typeof(ResourceMapperPlugin).Assembly);
                Logger.Info("[ResourceMapper] 资源映射已启用，补丁已应用。");
            }
            catch (Exception ex)
            {
                Logger.Warn("[ResourceMapper] 补丁应用失败（仅影响路径记录）: " + ex.Message);
            }
        }

        public override void Disable()
        {
            try
            {
                if (_harmony != null) _harmony.UnpatchAll("resourcemapper.patch");
            }
            catch
            {
            }
            _harmony = null;
            Instance = null;
        }

        public static string DataDirectory()
        {
            try
            {
                DirectoryInfo dir = PathManager.Configs
                    .CreateSubdirectory(Server.Port.ToString(CultureInfo.InvariantCulture))
                    .CreateSubdirectory("ResourceMapper");
                return dir.FullName;
            }
            catch
            {
                string fallback = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "SCP Secret Laboratory", "LabAPI", "configs",
                    Server.Port.ToString(CultureInfo.InvariantCulture), "ResourceMapper");
                Directory.CreateDirectory(fallback);
                return fallback;
            }
        }
    }

    public sealed class ResourceEntry
    {
        public string Path;
        public string Type;
        public string Name;
        public int Id;
        public string Source;
    }

    public static class ResourceMap
    {
        private static readonly Dictionary<string, ResourceEntry> Entries =
            new Dictionary<string, ResourceEntry>(StringComparer.Ordinal);

        private static readonly Dictionary<string, int> Patched =
            new Dictionary<string, int>(StringComparer.Ordinal);

        private static readonly object Gate = new object();

        public static int Count { get { lock (Gate) return Entries.Count; } }
        public static int PatchCount { get { lock (Gate) return Patched.Count; } }

        public static void Reset()
        {
            lock (Gate)
            {
                Entries.Clear();
                Patched.Clear();
            }
        }

        public static int Scan()
        {
            var found = new Dictionary<string, ResourceEntry>(StringComparer.Ordinal);
            Object[] objects = Resources.FindObjectsOfTypeAll<Object>();
            for (int i = 0; i < objects.Length; i++)
            {
                Object obj = objects[i];
                if (obj == null) continue;
                AddTo(found, obj, "loaded");
            }

            try
            {
                AssetBundle[] bundles = AssetBundle.GetAllLoadedAssetBundles().ToArray();
                for (int i = 0; i < bundles.Length; i++)
                {
                    if (bundles[i] != null) AddTo(found, bundles[i], "bundle");
                }
            }
            catch
            {
            }

            lock (Gate)
            {
                Entries.Clear();
                foreach (KeyValuePair<string, ResourceEntry> pair in found) Entries[pair.Key] = pair.Value;
                return Entries.Count;
            }
        }

        private static void AddTo(Dictionary<string, ResourceEntry> target, Object obj, string source)
        {
            string type = obj.GetType().FullName;
            string path = BuildPath(obj);
            string key = type + "|" + path + "|" + obj.GetInstanceID().ToString(CultureInfo.InvariantCulture);
            if (target.ContainsKey(key)) return;
            target[key] = new ResourceEntry
            {
                Path = path,
                Type = type,
                Name = obj.name,
                Id = obj.GetInstanceID(),
                Source = source
            };
        }

        private static string BuildPath(Object obj)
        {
            GameObject go = obj as GameObject;
            if (go == null)
            {
                Component component = obj as Component;
                if (component != null) go = component.gameObject;
            }
            if (go != null)
            {
                var parts = new List<string>();
                Transform t = go.transform;
                while (t != null)
                {
                    parts.Add(t.name);
                    t = t.parent;
                }
                parts.Reverse();
                return string.Join("/", parts.ToArray());
            }

            AssetBundle bundle = obj as AssetBundle;
            if (bundle != null) return "bundle/" + bundle.name;

            return obj.GetType().Name + "/" + obj.name;
        }

        public static void RecordPatch(string api, string path)
        {
            if (string.IsNullOrEmpty(path)) return;
            string key = api + " " + path;
            lock (Gate)
            {
                int count;
                Patched.TryGetValue(key, out count);
                Patched[key] = count + 1;
            }
        }

        public static List<ResourceEntry> Query(string filter, int page, int pageSize)
        {
            if (page < 1) page = 1;
            if (pageSize < 1) pageSize = 30;
            lock (Gate)
            {
                IEnumerable<ResourceEntry> q = Entries.Values;
                if (!string.IsNullOrEmpty(filter))
                {
                    q = q.Where(e =>
                        (e.Path ?? "").IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0 ||
                        (e.Type ?? "").IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0 ||
                        (e.Name ?? "").IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0);
                }
                return q.OrderBy(e => e.Type).ThenBy(e => e.Path)
                        .Skip((page - 1) * pageSize).Take(pageSize).ToList();
            }
        }

        public static int QueryCount(string filter)
        {
            lock (Gate)
            {
                if (string.IsNullOrEmpty(filter)) return Entries.Count;
                return Entries.Values.Count(e =>
                    (e.Path ?? "").IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    (e.Type ?? "").IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    (e.Name ?? "").IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0);
            }
        }

        public static List<KeyValuePair<string, int>> TypeCounts()
        {
            lock (Gate)
            {
                return Entries.Values
                    .GroupBy(e => e.Type ?? "unknown")
                    .Select(g => new KeyValuePair<string, int>(g.Key, g.Count()))
                    .OrderByDescending(kv => kv.Value)
                    .ToList();
            }
        }

        public static List<KeyValuePair<string, int>> PatchCounts()
        {
            lock (Gate)
            {
                return Patched.OrderByDescending(kv => kv.Value)
                    .Select(kv => new KeyValuePair<string, int>(kv.Key, kv.Value)).ToList();
            }
        }

        public static string Export(string directory)
        {
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, "resources.txt");
            var sb = new StringBuilder();
            sb.AppendLine("# ResourceMapper trial export");
            sb.AppendLine("# generated=" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
            sb.AppendLine("# count=" + Count + " patched=" + PatchCount);
            sb.AppendLine("# type\tpath\tinstanceId\tsource");
            List<ResourceEntry> all;
            lock (Gate)
            {
                all = Entries.Values.OrderBy(e => e.Type).ThenBy(e => e.Path).ToList();
            }
            for (int i = 0; i < all.Count; i++)
            {
                ResourceEntry e = all[i];
                sb.Append(e.Type).Append('\t').Append(e.Path).Append('\t')
                  .Append(e.Id.ToString(CultureInfo.InvariantCulture)).Append('\t')
                  .AppendLine(e.Source);
            }
            sb.AppendLine();
            sb.AppendLine("# patched load calls");
            foreach (KeyValuePair<string, int> kv in PatchCounts())
            {
                sb.Append(kv.Value.ToString(CultureInfo.InvariantCulture)).Append('\t').AppendLine(kv.Key);
            }
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
            return path;
        }
    }

    [HarmonyPatch(typeof(Resources), "Load", new Type[] { typeof(string) })]
    internal static class PatchResourcesLoadString
    {
        [HarmonyPrefix]
        private static void Prefix(string path) { ResourceMap.RecordPatch("Resources.Load(string)", path); }
    }

    [HarmonyPatch(typeof(Resources), "Load", new Type[] { typeof(string), typeof(Type) })]
    internal static class PatchResourcesLoadType
    {
        [HarmonyPrefix]
        private static void Prefix(string path) { ResourceMap.RecordPatch("Resources.Load(string,Type)", path); }
    }

    [HarmonyPatch(typeof(Resources), "LoadAll", new Type[] { typeof(string) })]
    internal static class PatchResourcesLoadAll
    {
        [HarmonyPrefix]
        private static void Prefix(string path) { ResourceMap.RecordPatch("Resources.LoadAll(string)", path); }
    }

    [HarmonyPatch(typeof(Resources), "LoadAll", new Type[] { typeof(string), typeof(Type) })]
    internal static class PatchResourcesLoadAllType
    {
        [HarmonyPrefix]
        private static void Prefix(string path) { ResourceMap.RecordPatch("Resources.LoadAll(string,Type)", path); }
    }

    [HarmonyPatch(typeof(AssetBundle), "LoadAsset", new Type[] { typeof(string) })]
    internal static class PatchAssetBundleLoadAsset
    {
        [HarmonyPrefix]
        private static void Prefix(string path) { ResourceMap.RecordPatch("AssetBundle.LoadAsset(string)", path); }
    }

    [HarmonyPatch(typeof(AssetBundle), "LoadAsset", new Type[] { typeof(string), typeof(Type) })]
    internal static class PatchAssetBundleLoadAssetType
    {
        [HarmonyPrefix]
        private static void Prefix(string path) { ResourceMap.RecordPatch("AssetBundle.LoadAsset(string,Type)", path); }
    }

    [CommandHandler(typeof(GameConsoleCommandHandler))]
    public sealed class ResourceMapCommand : ICommand, IUsageProvider
    {
        public string Command { get { return "resourcemap"; } }
        public string[] Aliases { get { return new[] { "resmap", "rmap" }; } }
        public string Description { get { return "试行版：映射游戏内资源/属性并列出路径（仅服务器控制台）"; } }
        public string[] Usage
        {
            get
            {
                return new[]
                {
                    "scan                    扫描已加载的资源/对象并建立映射",
                    "list [过滤词] [页码]    列出路径（默认第 1 页，每页 30 条）",
                    "types                   按类型统计数量",
                    "patches                 查看补丁记录到的 Resources/AssetBundle 路径",
                    "export                  导出 resources.txt 到 configs/<端口>/ResourceMapper",
                    "clear                   清空当前映射",
                    "help                    显示帮助"
                };
            }
        }

        public bool Execute(ArraySegment<string> arguments, ICommandSender sender, out string response)
        {
            if (arguments.Count < 1)
            {
                response = Help();
                return false;
            }

            string sub = arguments.At(0).ToLowerInvariant();
            try
            {
                switch (sub)
                {
                    case "scan":
                    {
                        int count = ResourceMap.Scan();
                        response = "扫描完成：映射 " + count + " 个资源/对象；补丁路径 " + ResourceMap.PatchCount + " 条。";
                        return true;
                    }
                    case "list":
                    {
                        string filter = arguments.Count > 1 ? arguments.At(1) : "";
                        int page = 1;
                        if (arguments.Count > 2) int.TryParse(arguments.At(2), out page);
                        int total = ResourceMap.QueryCount(filter);
                        List<ResourceEntry> items = ResourceMap.Query(filter, page, 30);
                        var sb = new StringBuilder();
                        sb.AppendLine("ResourceMapper 路径 " + page + " 页 · 匹配 " + total + " 条");
                        for (int i = 0; i < items.Count; i++)
                        {
                            ResourceEntry e = items[i];
                            sb.AppendLine("[" + e.Type + "] " + e.Path + "  #" + e.Id + "  (" + e.Source + ")");
                        }
                        if (items.Count == 0) sb.AppendLine("没有匹配项。先执行 resourcemap scan。");
                        if (total > page * 30) sb.AppendLine("还有更多：resourcemap list " + filter + " " + (page + 1));
                        response = sb.ToString();
                        return true;
                    }
                    case "types":
                    {
                        List<KeyValuePair<string, int>> counts = ResourceMap.TypeCounts();
                        var sb = new StringBuilder();
                        sb.AppendLine("ResourceMapper 类型统计（总 " + ResourceMap.Count + "）");
                        int limit = Math.Min(30, counts.Count);
                        for (int i = 0; i < limit; i++)
                        {
                            sb.AppendLine(counts[i].Value + "  " + counts[i].Key);
                        }
                        if (counts.Count == 0) sb.AppendLine("暂无数据。先执行 resourcemap scan。");
                        response = sb.ToString();
                        return true;
                    }
                    case "patches":
                    {
                        List<KeyValuePair<string, int>> patches = ResourceMap.PatchCounts();
                        var sb = new StringBuilder();
                        sb.AppendLine("ResourceMapper 补丁记录（" + patches.Count + " 条）");
                        int limit = Math.Min(50, patches.Count);
                        for (int i = 0; i < limit; i++)
                        {
                            sb.AppendLine(patches[i].Value + "  " + patches[i].Key);
                        }
                        if (patches.Count == 0) sb.AppendLine("暂无记录。补丁只记录 Resources.Load / AssetBundle.LoadAsset 调用。");
                        response = sb.ToString();
                        return true;
                    }
                    case "export":
                    {
                        string path = ResourceMap.Export(ResourceMapperPlugin.DataDirectory());
                        response = "已导出：" + path;
                        return true;
                    }
                    case "clear":
                        ResourceMap.Reset();
                        response = "已清空 ResourceMapper 映射。";
                        return true;
                    default:
                        response = Help();
                        return false;
                }
            }
            catch (Exception ex)
            {
                response = "ResourceMapper 执行失败: " + ex.GetType().Name + ": " + ex.Message;
                return false;
            }
        }

        private static string Help()
        {
            var sb = new StringBuilder();
            sb.AppendLine("ResourceMapper 试行版 · 仅服务器控制台");
            sb.AppendLine("resourcemap scan | list [过滤] [页码] | types | patches | export | clear");
            sb.AppendLine("作用：映射当前已加载的游戏资源/对象，列出层级路径与数量；不修改游戏状态。");
            return sb.ToString();
        }
    }
}
