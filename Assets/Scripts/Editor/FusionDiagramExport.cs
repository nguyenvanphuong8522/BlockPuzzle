using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Survivor;
using UnityEditor;
using UnityEngine;

// Menu "Survivor/Companions/Export Fusion Diagram": reads every CompanionData asset (Resources/Upgrades/Companions)
// and writes Logs/FusionDiagram.html, one self-contained page (pictures embedded) that opens in the browser:
//   - the fusion tree: base companions on the left, each fusion one column right of its deepest ingredient,
//     arrows from the ingredients (hover a card to highlight its links);
//   - the recipe table (fusion = ingredients at max level, ingredients consumed or kept);
//   - problems found (missing ingredient, disabled ingredient, ingredient that can never reach max level, loops).
// Nothing is cached: run it again after changing the assets. Also from batch mode:
//   -executeMethod FusionDiagramExport.Run
public static class FusionDiagramExport
{
    public const string OutputPath = "Logs/FusionDiagram.html";
    const int IconSize = 96;

    [MenuItem("Survivor/Companions/Export Fusion Diagram")]
    public static void RunAndOpen()
    {
        var path = Run();
        Application.OpenURL("file:///" + Path.GetFullPath(path).Replace('\\', '/'));
    }

    public static string Run()
    {
        var all = AssetDatabase.FindAssets("t:CompanionData")
            .Select(g => AssetDatabase.LoadAssetAtPath<CompanionData>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(d => d != null)
            .OrderBy(d => d.SortOrder).ThenBy(d => d.name)
            .ToList();
        var sprites = SpriteCatalog.LoadOrEmpty();

        // Column of each companion: 0 = base, a fusion = 1 + its deepest ingredient. Loops are reported, not followed.
        var problems = new List<string>();
        var tier = new Dictionary<CompanionData, int>();
        var visiting = new HashSet<CompanionData>();
        int TierOf(CompanionData d)
        {
            if (tier.TryGetValue(d, out var t)) return t;
            if (!d.IsFusion) return tier[d] = 0;
            if (!visiting.Add(d))
            {
                problems.Add($"Vòng lặp fusion qua <b>{Esc(Name(d))}</b>.");
                return 0;
            }
            var deepest = 0;
            foreach (var part in d.FusionOf)
                if (part != null && part != d) deepest = Math.Max(deepest, TierOf(part));
            visiting.Remove(d);
            return tier[d] = deepest + 1;
        }
        foreach (var d in all) TierOf(d);

        // Uses of each companion as an ingredient.
        var usedIn = all.ToDictionary(d => d, _ => new List<CompanionData>());
        foreach (var f in all.Where(d => d.IsFusion))
            foreach (var part in f.FusionOf.Where(p => p != null).Distinct())
                if (usedIn.TryGetValue(part, out var list)) list.Add(f);

        foreach (var f in all.Where(d => d.IsFusion))
        {
            if (f.FusionOf.Any(p => p == null)) problems.Add($"<b>{Esc(Name(f))}</b>: một ô Fusion Of đang trống.");
            if (f.FusionOf.Any(p => p == f)) problems.Add($"<b>{Esc(Name(f))}</b>: tự nằm trong Fusion Of của chính nó.");
            foreach (var p in f.FusionOf.Where(p => p != null && p != f).Distinct())
            {
                if (!p.Enabled && !p.IsFusion)
                    problems.Add($"<b>{Esc(Name(f))}</b>: nguyên liệu <b>{Esc(Name(p))}</b> đang tắt (Enabled off), không bao giờ có trên thẻ.");
                if (Mathf.Clamp(p.MaxLevel, 1, Companion.MaxLevel) <= 1 && !p.IsFusion)
                    problems.Add($"<b>{Esc(Name(f))}</b>: nguyên liệu <b>{Esc(Name(p))}</b> có Max Level 1.");
            }
            if (f.FusionOf.Where(p => p != null).Distinct().Count() < 2)
                problems.Add($"<b>{Esc(Name(f))}</b>: fusion chỉ có {f.FusionOf.Count(p => p != null)} nguyên liệu.");
        }

        var icons = new Dictionary<CompanionData, string>();
        foreach (var d in all) icons[d] = IconDataUri(sprites.CompanionIcon(d));

        var html = Build(all, tier, usedIn, icons, problems);
        Directory.CreateDirectory(Path.GetDirectoryName(OutputPath));
        File.WriteAllText(OutputPath, html, new UTF8Encoding(false));
        Debug.Log($"Fusion diagram: {Path.GetFullPath(OutputPath)} ({all.Count} companions, " +
                  $"{all.Count(d => d.IsFusion)} fusions, {problems.Count} problems)");
        return OutputPath;
    }

    static string Name(CompanionData d)
    {
        string n = null;
        try { n = d.LocalizedName; } catch { /* localization not loaded in this context */ }
        return string.IsNullOrEmpty(n) ? d.DisplayName : n;
    }

    static string Esc(string s) => string.IsNullOrEmpty(s) ? "" :
        s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");

    static string Hex(Color c) => "#" + ColorUtility.ToHtmlStringRGB(c);

    // The sprite's pixels as a PNG data URI, read from its source file (works for atlas-packed and read-only textures).
    static string IconDataUri(Sprite sprite)
    {
        if (sprite == null || sprite.texture == null) return null;
        var path = AssetDatabase.GetAssetPath(sprite.texture);
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
        var src = new Texture2D(2, 2);
        var crop = (Texture2D)null;
        var small = (Texture2D)null;
        try
        {
            if (!src.LoadImage(File.ReadAllBytes(path))) return null;
            // The sprite rect is in the imported texture's pixels; the file may be bigger (Max Size on import).
            var k = (float)src.width / sprite.texture.width;
            var r = sprite.rect;
            int x = Mathf.RoundToInt(r.x * k), y = Mathf.RoundToInt(r.y * k);
            int w = Mathf.Clamp(Mathf.RoundToInt(r.width * k), 1, src.width - x);
            int h = Mathf.Clamp(Mathf.RoundToInt(r.height * k), 1, src.height - y);
            crop = new Texture2D(w, h, TextureFormat.RGBA32, false);
            crop.SetPixels(src.GetPixels(x, y, w, h));
            crop.Apply();

            // Shrink big pictures so the page stays light.
            var scale = Mathf.Min(1f, IconSize * 2f / Mathf.Max(w, h));
            var outTex = crop;
            if (scale < 1f)
            {
                int sw = Mathf.Max(1, Mathf.RoundToInt(w * scale)), sh = Mathf.Max(1, Mathf.RoundToInt(h * scale));
                var rt = RenderTexture.GetTemporary(sw, sh, 0, RenderTextureFormat.ARGB32);
                var prev = RenderTexture.active;
                Graphics.Blit(crop, rt);
                RenderTexture.active = rt;
                small = new Texture2D(sw, sh, TextureFormat.RGBA32, false);
                small.ReadPixels(new Rect(0, 0, sw, sh), 0, 0);
                small.Apply();
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(rt);
                outTex = small;
            }
            return "data:image/png;base64," + Convert.ToBase64String(outTex.EncodeToPNG());
        }
        catch (Exception e)
        {
            Debug.LogWarning($"Fusion diagram: no picture for {sprite.name} ({e.Message})");
            return null;
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(src);
            if (crop != null) UnityEngine.Object.DestroyImmediate(crop);
            if (small != null) UnityEngine.Object.DestroyImmediate(small);
        }
    }

    static string Build(List<CompanionData> all, Dictionary<CompanionData, int> tier,
        Dictionary<CompanionData, List<CompanionData>> usedIn, Dictionary<CompanionData, string> icons, List<string> problems)
    {
        var id = new Dictionary<CompanionData, string>();
        for (var i = 0; i < all.Count; i++) id[all[i]] = "c" + i;
        var maxTier = all.Count == 0 ? 0 : all.Max(d => tier[d]);
        var fusions = all.Where(d => d.IsFusion).OrderBy(d => tier[d]).ThenBy(d => d.SortOrder).ThenBy(d => d.name).ToList();

        // Base companions not used by any fusion go to their own block so the tree stays readable.
        var unused = all.Where(d => !d.IsFusion && usedIn[d].Count == 0).ToList();

        var sb = new StringBuilder();
        sb.Append(@"<!DOCTYPE html>
<html lang=""vi""><head><meta charset=""utf-8""><title>Pal Rush - Sơ đồ fusion companion</title>
<style>
:root{--bg:#14171c;--panel:#1d2129;--line:#3a4150;--text:#e7e9ee;--dim:#8d94a3;--warn:#ffb347}
*{box-sizing:border-box}body{margin:0;background:var(--bg);color:var(--text);font:14px/1.45 system-ui,Segoe UI,sans-serif}
header{padding:18px 28px;border-bottom:1px solid var(--line)}h1{margin:0 0 4px;font-size:20px}h2{font-size:16px;margin:28px 0 10px}
.dim{color:var(--dim)}main{padding:0 28px 40px}
#tree{position:relative;display:flex;gap:110px;padding:24px 8px;overflow-x:auto}
#tree svg{position:absolute;left:0;top:0;pointer-events:none;overflow:visible}
.col{display:flex;flex-direction:column;gap:14px;justify-content:center;min-width:170px;z-index:1}
.col h3{margin:0 0 4px;font-size:12px;font-weight:600;color:var(--dim);text-transform:uppercase;letter-spacing:.06em}
.card{display:flex;align-items:center;gap:10px;background:var(--panel);border:1px solid var(--line);border-left:4px solid var(--tint);
 border-radius:10px;padding:8px 12px 8px 8px;transition:opacity .15s,border-color .15s;cursor:default}
.card img,.card .noimg{width:52px;height:52px;object-fit:contain;flex:none;image-rendering:auto}
.card .noimg{display:grid;place-items:center;border-radius:8px;background:#0003;color:var(--dim);font-size:11px}
.card b{display:block}.card small{color:var(--dim);display:block;font-size:11px}
.card.fusion{box-shadow:0 0 0 1px var(--tint) inset}
.tag{display:inline-block;font-size:10px;padding:1px 6px;border-radius:6px;background:#ffffff14;color:var(--dim);margin-top:2px}
.tag.off{background:#ff5a5a26;color:#ff8a8a}
.dimmed .card:not(.hl){opacity:.25}.dimmed path:not(.hl){opacity:.08}
path{fill:none;stroke-width:2.4;transition:opacity .15s}
table{border-collapse:collapse;width:100%;max-width:1100px}td,th{border-bottom:1px solid var(--line);padding:8px 10px;text-align:left;vertical-align:middle}
th{color:var(--dim);font-weight:600;font-size:12px}
.chip{display:inline-flex;align-items:center;gap:6px;margin:2px 10px 2px 0}.chip img{width:28px;height:28px;object-fit:contain}
.plus{color:var(--dim);margin-right:10px}
.problems li{color:var(--warn);margin:4px 0}.ok{color:#7ad97a}
.loose{display:flex;flex-wrap:wrap;gap:12px}
</style></head><body>
<header><h1>Sơ đồ fusion companion</h1>
<div class=""dim"">");
        sb.Append($"Tạo lúc {DateTime.Now:yyyy-MM-dd HH:mm} từ {all.Count} asset CompanionData ({fusions.Count} fusion). " +
                  "Chạy lại menu <b>Survivor/Companions/Export Fusion Diagram</b> sau khi đổi asset. " +
                  "Một fusion được mời khi mọi nguyên liệu đạt cấp tối đa. Rê chuột lên thẻ để làm nổi các mũi tên.");
        sb.Append("</div></header><main>");

        // ---- Tree ----
        sb.Append("<h2>Cây hợp thể</h2><div id=\"tree\"><svg id=\"links\"></svg>");
        for (var t = 0; t <= maxTier; t++)
        {
            var col = all.Where(d => tier[d] == t && !unused.Contains(d)).ToList();
            if (col.Count == 0) continue;
            // Base column: group the ingredients of each fusion together, in fusion order.
            if (t == 0)
                col = col.OrderBy(d => usedIn[d].Count == 0 ? int.MaxValue : usedIn[d].Min(f => fusions.IndexOf(f)))
                    .ThenBy(d => d.SortOrder).ToList();
            else
                col = col.OrderBy(d => fusions.IndexOf(d)).ToList();
            sb.Append($"<div class=\"col\"><h3>{(t == 0 ? "Companion gốc" : "Fusion cấp " + t)}</h3>");
            foreach (var d in col) AppendCard(sb, d, id, icons, usedIn);
            sb.Append("</div>");
        }
        sb.Append("</div>");

        // ---- Links (from ingredient to fusion) as data for the script ----
        sb.Append("<script>const LINKS=[");
        foreach (var f in fusions)
            foreach (var p in f.FusionOf.Where(p => p != null && p != f && id.ContainsKey(p)).Distinct())
                sb.Append($"[\"{id[p]}\",\"{id[f]}\",\"{Hex(f.Tint)}\"],");
        sb.Append("];</script>");

        // ---- Recipes ----
        sb.Append("<h2>Công thức</h2>");
        if (fusions.Count == 0) sb.Append("<p class=\"dim\">Chưa có fusion nào (Fusion Of trống ở mọi asset).</p>");
        else
        {
            sb.Append("<table><tr><th>Fusion</th><th>Nguyên liệu (cấp tối đa)</th><th>Nguyên liệu</th><th>Max level</th><th>Thẻ</th></tr>");
            foreach (var f in fusions)
            {
                sb.Append("<tr><td>").Append(Chip(f, icons)).Append("</td><td>");
                var parts = f.FusionOf.Where(p => p != null).Distinct().ToList();
                for (var i = 0; i < parts.Count; i++)
                {
                    if (i > 0) sb.Append("<span class=\"plus\">+</span>");
                    sb.Append(Chip(parts[i], icons, $" Lv{Mathf.Clamp(parts[i].MaxLevel, 1, Companion.MaxLevel)}"));
                }
                sb.Append("</td><td>").Append(f.ConsumeIngredients ? "Mất (fusion thế chỗ)" : "Giữ lại (cần ô trống)")
                  .Append("</td><td>").Append(Mathf.Clamp(f.MaxLevel, 1, Companion.MaxLevel))
                  .Append("</td><td>").Append(f.Enabled ? "Bật" : "<span class=\"tag off\">Tắt</span>").Append("</td></tr>");
            }
            sb.Append("</table>");
        }

        // ---- Companions in no fusion ----
        if (unused.Count > 0)
        {
            sb.Append("<h2>Companion không nằm trong fusion nào</h2><div class=\"loose\">");
            foreach (var d in unused) AppendCard(sb, d, id, icons, usedIn);
            sb.Append("</div>");
        }

        // ---- Problems ----
        sb.Append("<h2>Kiểm tra</h2>");
        if (problems.Count == 0) sb.Append("<p class=\"ok\">Không thấy lỗi nào.</p>");
        else
        {
            sb.Append("<ul class=\"problems\">");
            foreach (var p in problems.Distinct()) sb.Append("<li>").Append(p).Append("</li>");
            sb.Append("</ul>");
        }
        sb.Append("</main>");

        sb.Append(@"<script>
const tree=document.getElementById('tree'),svg=document.getElementById('links');
function draw(){
  svg.innerHTML='';const tb=tree.getBoundingClientRect();
  svg.setAttribute('width',tree.scrollWidth);svg.setAttribute('height',tree.scrollHeight);
  for(const [a,b,c] of LINKS){
    const ea=document.getElementById(a),eb=document.getElementById(b);if(!ea||!eb)continue;
    const ra=ea.getBoundingClientRect(),rb=eb.getBoundingClientRect();
    const x1=ra.right-tb.left+tree.scrollLeft,y1=ra.top+ra.height/2-tb.top,x2=rb.left-tb.left+tree.scrollLeft-6,y2=rb.top+rb.height/2-tb.top;
    const dx=Math.max(40,(x2-x1)/2);
    const p=document.createElementNS('http://www.w3.org/2000/svg','path');
    p.setAttribute('d',`M${x1},${y1} C${x1+dx},${y1} ${x2-dx},${y2} ${x2},${y2}`);
    p.setAttribute('stroke',c);p.dataset.a=a;p.dataset.b=b;svg.appendChild(p);
    const h=document.createElementNS('http://www.w3.org/2000/svg','path');
    h.setAttribute('d',`M${x2-8},${y2-5} L${x2},${y2} L${x2-8},${y2+5}`);h.setAttribute('stroke',c);h.dataset.a=a;h.dataset.b=b;svg.appendChild(h);
  }
}
// The card, its ingredients and the fusions it goes into.
function linked(id){const s=new Set([id]);for(const [a,b] of LINKS){if(b===id)s.add(a);if(a===id)s.add(b)}return s}
document.querySelectorAll('#tree .card').forEach(card=>{
  card.addEventListener('mouseenter',()=>{const s=linked(card.id);tree.classList.add('dimmed');
    document.querySelectorAll('#tree .card').forEach(c=>c.classList.toggle('hl',s.has(c.id)));
    svg.querySelectorAll('path').forEach(p=>p.classList.toggle('hl',p.dataset.a===card.id||p.dataset.b===card.id));});
  card.addEventListener('mouseleave',()=>{tree.classList.remove('dimmed');document.querySelectorAll('.hl').forEach(e=>e.classList.remove('hl'))});
});
window.addEventListener('load',draw);window.addEventListener('resize',draw);tree.addEventListener('scroll',draw);
</script></body></html>");
        return sb.ToString();
    }

    static void AppendCard(StringBuilder sb, CompanionData d, Dictionary<CompanionData, string> id,
        Dictionary<CompanionData, string> icons, Dictionary<CompanionData, List<CompanionData>> usedIn)
    {
        sb.Append($"<div class=\"card{(d.IsFusion ? " fusion" : "")}\" id=\"{id[d]}\" style=\"--tint:{Hex(d.Tint)}\" " +
                  $"title=\"{Esc(AssetDatabase.GetAssetPath(d))}\">");
        sb.Append(icons[d] != null ? $"<img src=\"{icons[d]}\" alt=\"\">" : "<div class=\"noimg\">no art</div>");
        sb.Append($"<div><b>{Esc(Name(d))}</b><small>{Esc(d.name)} · Max Lv{Mathf.Clamp(d.MaxLevel, 1, Companion.MaxLevel)}</small>");
        if (!d.Enabled) sb.Append("<span class=\"tag off\">Tắt</span> ");
        if (usedIn[d].Count > 1) sb.Append($"<span class=\"tag\">dùng cho {usedIn[d].Count} fusion</span>");
        sb.Append("</div></div>");
    }

    static string Chip(CompanionData d, Dictionary<CompanionData, string> icons, string suffix = "") =>
        "<span class=\"chip\">" + (icons.TryGetValue(d, out var uri) && uri != null ? $"<img src=\"{uri}\" alt=\"\">" : "") +
        $"<span>{Esc(Name(d))}{Esc(suffix)}</span></span>";
}
