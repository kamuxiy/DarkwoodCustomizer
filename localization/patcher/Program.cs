using System.Text;
using Mono.Cecil;
using Mono.Cecil.Cil;

// ---------------------------------------------------------------------------
// zhpatch — replaces string literals of a compiled BepInEx plugin with Chinese.
//
// The upstream project ships release binaries that do NOT correspond to any
// commit/tag (the published DLL contains code the tag does not have), so the
// localization is applied to the binary instead of recompiling the sources.
// Only string operands are rewritten: IL, method bodies, Harmony patches,
// metadata and behaviour stay exactly as published.
//
// usage:
//   zhpatch dump  <in.dll> <out.tsv>                 list literals (count <TAB> literal <TAB> context)
//   zhpatch apply <in.dll> <out.dll> [--map <tsv>] [--dry]
//
// Map file: one entry per line, "<source>\t<target>", escapes \n \t \r \\ .
// ---------------------------------------------------------------------------

static string Unescape(string s)
{
    var sb = new StringBuilder(s.Length);
    for (int i = 0; i < s.Length; i++)
    {
        char c = s[i];
        if (c == '\\' && i + 1 < s.Length)
        {
            char n = s[++i];
            sb.Append(n switch { 'n' => '\n', 't' => '\t', 'r' => '\r', '\\' => '\\', _ => n });
            continue;
        }
        sb.Append(c);
    }
    return sb.ToString();
}

if (args.Length < 2)
{
    Console.WriteLine("usage: zhpatch dump <in.dll> <out.tsv> | apply <in.dll> <out.dll> [--map <tsv>] [--dry]");
    return 2;
}

string mode = args[0];
string inPath = args[1];
string dataDir = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
string mapPath = Path.Combine(dataDir, "translations.tsv");
string outPath = null;
bool dry = false;
for (int i = 2; i < args.Length; i++)
{
    if (args[i] == "--map" && i + 1 < args.Length) mapPath = args[++i];
    else if (args[i] == "--dry") dry = true;
    else outPath ??= args[i];
}
dataDir = Path.GetDirectoryName(Path.GetFullPath(mapPath))!;

if (mode == "cfg")
{
    if (outPath == null) { Console.WriteLine("cfg needs an output path"); return 2; }
    if (Path.GetFullPath(outPath) == Path.GetFullPath(inPath)) { Console.WriteLine("refusing to overwrite in place"); return 2; }
    return TranslateCfg(inPath, outPath, mapPath, dataDir);
}

var resolver = new DefaultAssemblyResolver();
resolver.AddSearchDirectory(Path.GetDirectoryName(Path.GetFullPath(inPath))!);
foreach (var envName in new[] { "GAME_MANAGED", "BEPINEX_CORE" })
{
    var dir = Environment.GetEnvironmentVariable(envName);
    if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir)) resolver.AddSearchDirectory(dir);
}
// also try the layout the caller's DLL lives in: <BepInEx>/plugins/x.dll -> <BepInEx>/core
var up = Path.GetDirectoryName(Path.GetDirectoryName(Path.GetFullPath(inPath)));
if (up != null && Directory.Exists(Path.Combine(up, "core"))) resolver.AddSearchDirectory(Path.Combine(up, "core"));

var asm = AssemblyDefinition.ReadAssembly(inPath, new ReaderParameters
{
    AssemblyResolver = resolver,
    ReadWrite = false,
    InMemory = true,
    ReadingMode = ReadingMode.Immediate
});
var module = asm.MainModule;

if (mode == "dump")
{
    if (outPath == null) { Console.WriteLine("dump needs an output path"); return 2; }
    var counts = new Dictionary<string, int>();
    var ctx = new Dictionary<string, string>();
    foreach (var type in module.Types.SelectMany(Flatten))
        foreach (var method in AllMethods(type))
        {
            if (!method.HasBody) continue;
            foreach (var ins in method.Body.Instructions)
            {
                if (ins.OpCode != OpCodes.Ldstr || ins.Operand is not string s) continue;
                counts[s] = counts.TryGetValue(s, out var c) ? c + 1 : 1;
                ctx[s] = (ctx.TryGetValue(s, out var old) ? old + "|" : "") + type.Name + "::" + method.Name;
            }
        }
    var sb = new StringBuilder();
    foreach (var kv in counts.OrderByDescending(k => k.Value).ThenBy(k => k.Key, StringComparer.Ordinal))
        sb.Append(kv.Value).Append('\t').Append(kv.Key.Replace("\r", "\\r").Replace("\n", "\\n").Replace("\t", "\\t")).Append('\t').Append(ctx[kv.Key]).Append('\n');
    File.WriteAllText(outPath, sb.ToString(), new UTF8Encoding(true));
    Console.WriteLine($"dumped {counts.Count} literals -> {outPath}");
    return 0;
}

if (mode != "apply" || outPath == null) { Console.WriteLine("unknown mode"); return 2; }

var map = new Dictionary<string, string>(StringComparer.Ordinal);
foreach (var raw in File.ReadAllLines(mapPath, Encoding.UTF8))
{
    if (raw.Length == 0 || raw[0] == '#') continue;
    int tab = raw.IndexOf('\t');
    if (tab <= 0) { Console.WriteLine("BAD LINE: " + raw); continue; }
    var src = Unescape(raw[..tab]);
    if (!map.TryAdd(src, Unescape(raw[(tab + 1)..]))) Console.WriteLine("DUP: " + src);
}

var used = new HashSet<string>(StringComparer.Ordinal);
int instr = 0, constants = 0;
foreach (var type in module.Types.SelectMany(Flatten))
{
    foreach (var method in AllMethods(type))
    {
        if (!method.HasBody) continue;
        foreach (var ins in method.Body.Instructions)
        {
            if (ins.OpCode != OpCodes.Ldstr || ins.Operand is not string s) continue;
            if (!map.TryGetValue(s, out var t)) continue;
            ins.Operand = t; used.Add(s); instr++;
        }
    }
    foreach (var field in type.Fields)
        if (field.HasConstant && field.Constant is string cs && map.TryGetValue(cs, out var cf)) { field.Constant = cf; used.Add(cs); constants++; }
    foreach (var prop in type.Properties)
        if (prop.HasConstant && prop.Constant is string ps && map.TryGetValue(ps, out var pf)) { prop.Constant = pf; used.Add(ps); constants++; }
}

var unused = map.Keys.Where(k => !used.Contains(k)).OrderBy(k => k, StringComparer.Ordinal).ToList();
Console.WriteLine($"entries={map.Count} sites={instr} constants={constants} unused={unused.Count}");
foreach (var u in unused) Console.WriteLine("UNUSED\t" + u.Replace("\n", "\\n"));
if (dry) return unused.Count == 0 ? 0 : 1;

asm.Write(outPath, new WriterParameters { WriteSymbols = false });
Console.WriteLine("wrote " + outPath);
return 0;

static IEnumerable<TypeDefinition> Flatten(TypeDefinition t)
{
    yield return t;
    foreach (var n in t.NestedTypes) foreach (var x in Flatten(n)) yield return x;
}
static IEnumerable<MethodDefinition> AllMethods(TypeDefinition t)
{
    foreach (var m in t.Methods) yield return m;
    foreach (var n in t.NestedTypes) foreach (var m in AllMethods(n)) yield return m;
}

// ---------------------------------------------------------------------------
// cfg mode: translate a BepInEx .cfg (section headers, key names, comment
// descriptions) while keeping every value byte-for-byte identical.
// ---------------------------------------------------------------------------
static int TranslateCfg(string inPath, string outPath, string mapPath, string dataDir)
{
    var sections = new HashSet<string>(File.ReadAllLines(Path.Combine(dataDir, "sections.txt")), StringComparer.Ordinal);
    var keys = new HashSet<string>(File.ReadAllLines(Path.Combine(dataDir, "keys.txt")), StringComparer.Ordinal);
    var full = new Dictionary<string, string>(StringComparer.Ordinal);
    foreach (var raw in File.ReadAllLines(mapPath, Encoding.UTF8))
    {
        if (raw.Length == 0 || raw[0] == '#') continue;
        int tab = raw.IndexOf('\t');
        if (tab > 0) full[Unescape(raw[..tab])] = Unescape(raw[(tab + 1)..]);
    }

    var sectionMap = new Dictionary<string, string>(StringComparer.Ordinal);
    var keyMap = new Dictionary<string, string>(StringComparer.Ordinal);
    var descMap = new Dictionary<string, string>(StringComparer.Ordinal);
    foreach (var kv in full)
    {
        if (keys.Contains(kv.Key)) { keyMap[kv.Key] = kv.Value; continue; }
        if (sections.Contains(kv.Key)) { sectionMap[kv.Key] = kv.Value; continue; }
        int slash = kv.Key.IndexOf('/');
        if (slash > 0 && sections.Contains(kv.Key[..slash]))
        {
            var bare = kv.Value;
            int tslash = bare.IndexOf('/');
            keyMap[kv.Key[(slash + 1)..]] = tslash > 0 ? bare[(tslash + 1)..] : bare;
            continue;
        }
        descMap[kv.Key] = kv.Value;
    }

    var output = new List<string>();
    var pending = new List<string>();
    string section = null;
    int nSec = 0, nKey = 0, nDesc = 0;
    var unmapped = new List<string>();

    void Flush()
    {
        if (pending.Count == 0) return;
        var joined = string.Join("\n", pending);
        var tr = descMap.TryGetValue(joined, out var d) ? d
               : keyMap.TryGetValue(joined, out var k) ? k : null;
        if (tr != null)
        {
            nDesc++;
            foreach (var line in tr.Split('\n')) output.Add("## " + line);
        }
        else
        {
            foreach (var line in pending) output.Add("## " + line);
        }
        pending.Clear();
    }

    foreach (var raw in File.ReadAllLines(inPath, Encoding.UTF8))
    {
        var line = raw;
        if (line.StartsWith("## "))
        {
            pending.Add(line[3..]);
            continue;
        }
        Flush();

        if (line.StartsWith("## Settings file was created by plugin "))
        {
            output.Add("## 配置文件由插件 " + line["## Settings file was created by plugin ".Length..] + " 生成");
            continue;
        }
        if (line.StartsWith("## Plugin GUID: "))
        {
            output.Add("## 插件 GUID: " + line["## Plugin GUID: ".Length..]);
            continue;
        }

        if (line.StartsWith('[') && line.EndsWith(']') && line.Length > 2)
        {
            section = line[1..^1];
            if (sectionMap.TryGetValue(section, out var secTr)) { nSec++; line = "[" + secTr + "]"; }
            output.Add(line);
            continue;
        }

        int sep = line.IndexOf(" = ", StringComparison.Ordinal);
        if (sep > 0 && section != null && !line.StartsWith('#'))
        {
            var key = line[..sep];
            if (keyMap.TryGetValue(key, out var keyTr)) { nKey++; line = keyTr + line[sep..]; }
            else unmapped.Add(section + " / " + key);
        }
        output.Add(line);
    }
    Flush();

    File.WriteAllText(outPath, string.Join("\n", output) + "\n", new UTF8Encoding(false));
    Console.WriteLine($"cfg: sections={nSec} keys={nKey} descriptions={nDesc} unmapped={unmapped.Count}");
    foreach (var u in unmapped) Console.WriteLine("UNMAPPED-KEY\t" + u);
    return unmapped.Count == 0 ? 0 : 1;
}
