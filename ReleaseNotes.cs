using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;

// Sürüm notları: tek kaynak CHANGELOG.md (kökte, exe'ye gömülü; Keep a Changelog biçimi).
// Ayarlar › Hakkında › "Sürüm notları ›" penceresi buradan okur. Yeni maddeler önce CHANGELOG.md'de
// [Unreleased] altına yazılır; tools\yayinla.ps1 onları sürüme taşır ve tarihi basar.

enum NoteKind { New, Changed, Fixed, Other }

// Bir madde: kalın kısa başlık ve altında soluk ayrıntı. Ayrıntı "" ise madde bölünmemiştir.
class NoteItem
{
    public string Title = "", Detail = "";

    // İş Günlüğü'ndeki bölme kuralının aynısı: ilk ':' ya da ';' (arkasında rakam yoksa) veya ardından büyük harf gelen nokta
    static readonly Regex Split = new Regex(@"[:;](?!\d)|\.(?=\s+\p{Lu})");
    static readonly Regex BuildTag = new Regex(@"\s*\[\d+(\.\d+){3}\]\s*$");
    const int MinTitle = 3, MaxTitle = 80;

    public static NoteItem Of(string raw)
    {
        string text = BuildTag.Replace(raw ?? "", "").Trim();
        NoteItem item = new NoteItem();
        Match m = Split.Match(text);
        if (m.Success)
        {
            string head = text.Substring(0, m.Index).Trim(), rest = text.Substring(m.Index + m.Length).Trim();
            if (head.Length >= MinTitle && head.Length <= MaxTitle && rest.Length > 0)
            {
                item.Title = Upper(head);
                item.Detail = Upper(rest);
                return item;
            }
        }
        item.Title = Upper(text);
        return item;
    }

    static string Upper(string s)
    {
        return s.Length == 0 ? s : char.ToUpper(s[0], Lang.Culture) + s.Substring(1);
    }
}

class NoteGroup
{
    public string Name = "";
    public NoteKind Kind = NoteKind.Other;
    public List<NoteItem> Items = new List<NoteItem>();
}

class NoteVersion
{
    public string Version = "", Summary = "";
    public DateTime? Date;
    public List<NoteGroup> Groups = new List<NoteGroup>();
}

static class ReleaseNotes
{
    const string ResourceName = "CHANGELOG.md", ResourceNameEn = "CHANGELOG.en.md";
    static readonly Regex VersionLine = new Regex(@"^##\s+\[?(?<v>[^\]\s]+)\]?(\s+-\s+(?<d>\d{4}-\d{2}-\d{2}))?\s*$");
    static readonly List<NoteVersion>[] loaded = new List<NoteVersion>[2];   // dile gore: Tr, En

    // Markdown'u okur: en yeni üstte, dosyadaki sırayla. [Unreleased] ve maddesiz gruplar atlanır.
    public static List<NoteVersion> Parse(string markdown)
    {
        return Parse(markdown, Lang.Current);
    }

    // lang: grup adlarinin dili (Yeni/Degisen/Duzeltilen ya da New/Changed/Fixed); dosyanin diliyle ayni olmali
    public static List<NoteVersion> Parse(string markdown, UiLang lang)
    {
        List<NoteVersion> all = new List<NoteVersion>();
        NoteVersion cur = null;
        NoteGroup group = null;
        StringBuilder summary = new StringBuilder();
        bool skip = false, inSummary = false;
        foreach (string raw in (markdown ?? "").TrimStart('﻿').Split('\n'))
        {
            string line = raw.TrimEnd('\r');
            Match m = VersionLine.Match(line);
            if (m.Success)
            {
                Finish(cur, summary);
                skip = string.Equals(m.Groups["v"].Value, "Unreleased", StringComparison.OrdinalIgnoreCase);
                cur = null;
                group = null;
                inSummary = true;
                if (skip) continue;
                cur = new NoteVersion();
                cur.Version = m.Groups["v"].Value;
                DateTime d;
                if (m.Groups["d"].Success && DateTime.TryParseExact(m.Groups["d"].Value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out d)) cur.Date = d;
                all.Add(cur);
                continue;
            }
            if (cur == null) continue;
            if (line.StartsWith("###", StringComparison.Ordinal))
            {
                inSummary = false;
                group = new NoteGroup();
                string name = line.TrimStart('#').Trim();
                group.Kind = KindOf(name);
                group.Name = GroupName(name, group.Kind, lang);
                cur.Groups.Add(group);
            }
            else if (line.StartsWith("- ", StringComparison.Ordinal))
            {
                if (group != null) group.Items.Add(NoteItem.Of(line.Substring(2)));
            }
            else if (inSummary && line.Trim().Length > 0)
            {
                if (summary.Length > 0) summary.Append(' ');
                summary.Append(line.Trim());
            }
        }
        Finish(cur, summary);
        foreach (NoteVersion v in all) v.Groups.RemoveAll(delegate(NoteGroup g) { return g.Items.Count == 0; });
        return all;
    }

    static void Finish(NoteVersion v, StringBuilder summary)
    {
        if (v != null) v.Summary = summary.ToString();
        summary.Length = 0;
    }

    static NoteKind KindOf(string name)
    {
        switch (name.ToLowerInvariant())
        {
            case "added": return NoteKind.New;
            case "changed": return NoteKind.Changed;
            case "fixed": return NoteKind.Fixed;
            default: return NoteKind.Other;
        }
    }

    public static string GroupName(string name, NoteKind kind, UiLang lang)
    {
        bool en = lang == UiLang.En;
        switch (kind)
        {
            case NoteKind.New: return en ? "New" : "Yeni";
            case NoteKind.Changed: return en ? "Changed" : "Değişen";
            case NoteKind.Fixed: return en ? "Fixed" : "Düzeltilen";
            default: return name;
        }
    }

    // Gömülü CHANGELOG.md (İngilizcede CHANGELOG.en.md; yoksa Türkçe) okunur; kaynak yoksa boş liste. Her dil bir kez okunur.
    public static List<NoteVersion> Load()
    {
        return Load(Lang.Current);
    }

    public static List<NoteVersion> Load(UiLang lang)
    {
        int i = (int)lang;
        if (loaded[i] != null) return loaded[i];
        Assembly asm = Assembly.GetExecutingAssembly();
        using (Stream s = (lang == UiLang.En ? asm.GetManifestResourceStream(ResourceNameEn) : null) ?? asm.GetManifestResourceStream(ResourceName))
        {
            if (s == null) return loaded[i] = new List<NoteVersion>();
            using (StreamReader r = new StreamReader(s, Encoding.UTF8))
                return loaded[i] = Parse(r.ReadToEnd(), lang);
        }
    }

    // Pencere hangi sürümle açılsın: çalışan sürüm listede varsa o, yoksa ilk sürüm
    public static string Heading(string informationalVersion)
    {
        return Heading(Load(), informationalVersion);
    }

    public static string Heading(List<NoteVersion> versions, string informationalVersion)
    {
        foreach (NoteVersion v in versions) if (v.Version == informationalVersion) return v.Version;
        return versions.Count > 0 ? versions[0].Version : "";
    }

    // "0.12.0" gibi sürümleri sayı sayı karşılaştırır: a > b ise pozitif, eşitse 0
    public static int Compare(string a, string b)
    {
        string[] x = a.Split('.'), y = b.Split('.');
        for (int i = 0; i < Math.Max(x.Length, y.Length); i++)
        {
            int p = i < x.Length ? int.Parse(x[i]) : 0, q = i < y.Length ? int.Parse(y[i]) : 0;
            if (p != q) return p.CompareTo(q);
        }
        return 0;
    }
}

// "Güncellendi" haberi ve Ayarlar'daki "yeni" hapı: kim ne zaman haber alır (saf kural, ekran yok).
static class NotesNews
{
    // settingsExisted: açılışta settings.ini vardı mı. seen: notlar penceresi en son hangi sürümde açıldı.
    // announced: tepsi haberi hangi sürüm için gösterildi. current: çalışan sürüm.
    public static bool ShouldAnnounce(bool settingsExisted, string seen, string announced, string current)
    {
        return ShowNewPill(settingsExisted, seen, current) && announced != current;
    }

    // Yeni kurulumda hap yok; eski kurulumda (görülen sürüm yazılı değil) var; görülen çalışandan eskiyse var
    public static bool ShowNewPill(bool settingsExisted, string seen, string current)
    {
        if (!settingsExisted) return false;
        if (string.IsNullOrEmpty(seen)) return true;
        return ReleaseNotes.Compare(seen, current) < 0;
    }

    // "<ad> 0.12.1'e güncellendi": ek, sürümün son rakamının okunuşuna göre (bir-e, iki-ye, altı-ya, sıfır-a)
    public static string UpdatedTitle(string appName, string version)
    {
        if (Lang.Current == UiLang.En) return appName + " updated to " + version;
        string suffix = "e";
        if (version.Length > 0)
        {
            switch (version[version.Length - 1])
            {
                case '0': case '9': suffix = "a"; break;
                case '2': case '7': suffix = "ye"; break;
                case '6': suffix = "ya"; break;
            }
        }
        return appName + " " + version + "'" + suffix + Lang.T(" güncellendi", " updated");
    }
}
