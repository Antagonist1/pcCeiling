using System;
using System.Collections.Generic;

class ImportCount
{
    public int Added, Changed;
}

// Profillerin disa ve ice aktarma dosyasi (Ayarlar > Profiller ve ayar dosyasi). Ayar dosyasindaki
// "Profile=" satirlari; saf kural, birim testiyle sinanir.
static class ProfileFile
{
    const string Key = "Profile=";

    public static List<string> Write(List<Profile> profiles)
    {
        List<string> lines = new List<string>();
        lines.Add("# " + AppInfo.Name + " profilleri");
        foreach (Profile p in profiles) lines.Add(Key + p.ToLine());
        return lines;
    }

    // Ayni adli profil yerinde degisir, yeni ad sona eklenir; hazir adlar ve bozuk satirlar atlanir.
    public static ImportCount Merge(Settings s, IEnumerable<string> lines)
    {
        ImportCount n = new ImportCount();
        foreach (string line in lines)
        {
            if (!line.StartsWith(Key, StringComparison.Ordinal)) continue;
            Profile p = Profile.Parse(line.Substring(Key.Length).Trim());
            if (p == null || Settings.IsReserved(s, p.Name)) continue;
            int at = s.Custom.FindIndex(delegate(Profile q) { return Settings.SameName(q.Name, p.Name); });
            if (at < 0)
            {
                s.Custom.Add(p);
                n.Added++;
                continue;
            }
            Rename(s, s.Custom[at].Name, p.Name);
            s.Custom[at] = p;
            n.Changed++;
        }
        return n;
    }

    // Adin yalniz yazimi (buyuk/kucuk) degistiyse sira ve secimler yeni yazimi izler
    static void Rename(Settings s, string old, string name)
    {
        int at = s.ProfileOrder.IndexOf(old);
        if (at >= 0) s.ProfileOrder[at] = name;
        if (s.LastProfile == old) s.LastProfile = name;
        if (s.HeatProfile == old) s.HeatProfile = name;
    }

    public static string Note(ImportCount n)
    {
        if (n.Added > 0 && n.Changed > 0)
            return string.Format(Lang.T("{0} profil eklendi, {1} değişti", "{2} added, {1} changed"), n.Added, n.Changed, Profiles(n.Added));
        if (n.Added > 0) return string.Format(Lang.T("{0} profil eklendi", "{1} added"), n.Added, Profiles(n.Added));
        if (n.Changed > 0) return string.Format(Lang.T("{0} profil değişti", "{1} changed"), n.Changed, Profiles(n.Changed));
        return Lang.T("Dosyada alınacak profil yok.", "Nothing to import in the file.");
    }

    static string Profiles(int n)
    {
        return n + (n == 1 ? " profile" : " profiles");
    }
}
