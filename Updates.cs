using System;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text.RegularExpressions;

// (Adi "Update" degil: Control.Update ile karisir.) Guncelleme denetimi (Ayarlar > Hakkinda): GitHub'daki son yayina bakar, program kendini guncellemez.
// Cevabin okunmasi ve surum karsilastirmasi saf kural; birim testiyle sinanir, ag testi yok.
enum UpdateState { NotChecked, Current, Newer, NoRelease, Failed }

class UpdateResult
{
    public UpdateState State;
    public string Version = "", Url = "";   // yalniz Newer'da dolu
}

static class Updates
{
    const string Repo = AppInfo.Name;
    const string Api = "https://api.github.com/repos/Antagonist1/" + Repo + "/releases/latest";
    const string Site = "https://github.com/";

    // Deneme araci aga cikmasin diye degistirir
    public static Func<UpdateResult> Fetcher = Fetch;

    public static UpdateResult Evaluate(string json, string current)
    {
        string tag = Field(json, "tag_name"), url = Field(json, "html_url");   // ilk html_url yayininki
        if (tag == null || url == null || !url.StartsWith(Site, StringComparison.Ordinal)) return Of(UpdateState.Failed);
        if (!IsNewer(tag, current)) return Of(UpdateState.Current);
        return new UpdateResult { State = UpdateState.Newer, Version = tag.TrimStart('v', 'V'), Url = url };
    }

    static UpdateResult Of(UpdateState state) { return new UpdateResult { State = state }; }

    static string Field(string json, string name)
    {
        Match m = Regex.Match(json ?? "", "\"" + name + "\"\\s*:\\s*\"([^\"]*)\"");
        return m.Success ? m.Groups[1].Value : null;
    }

    // Ilk uc parca sayisal karsilastirilir; "v" oneki atilir. Okunamayan surum yeni sayilmaz.
    public static bool IsNewer(string tag, string current)
    {
        int[] a = Parts(tag), b = Parts(current);
        if (a == null || b == null) return false;
        for (int i = 0; i < 3; i++)
            if (a[i] != b[i]) return a[i] > b[i];
        return false;
    }

    static int[] Parts(string version)
    {
        string[] s = (version ?? "").TrimStart('v', 'V').Split('.');
        int[] n = new int[3];
        for (int i = 0; i < 3 && i < s.Length; i++)
            if (!int.TryParse(s[i], NumberStyles.None, CultureInfo.InvariantCulture, out n[i])) return null;
        return n;
    }

    // Yalniz basarili bakis gunu harcar; basarisiz olani saatlik zamanlayici yeniden dener
    public static bool Spends(UpdateState state)
    {
        return state == UpdateState.Current || state == UpdateState.Newer || state == UpdateState.NoRelease;
    }

    // Ayar dosyasindaki son sonuc (UpdateState/UpdateVersion/UpdateUrl) acilista geri gelir. Kayitli yeni surum, kurulu surum ona esit
    // ya da yeniyse (arada kurulduysa) guncel sayilir. Bos, bilinmeyen, basarisiz ya da GitHub disi adresli kayit bakilmamis sayilir.
    public static UpdateResult Restore(string state, string version, string url, string current)
    {
        if (state == "Current") return Of(UpdateState.Current);
        if (state == "NoRelease") return Of(UpdateState.NoRelease);
        if (state != "Newer" || string.IsNullOrEmpty(version) || url == null || !url.StartsWith(Site, StringComparison.Ordinal))
            return Of(UpdateState.NotChecked);
        if (!IsNewer(version, current)) return Of(UpdateState.Current);
        return new UpdateResult { State = UpdateState.Newer, Version = version.TrimStart('v', 'V'), Url = url };
    }

    public const string AtFormat = "yyyy-MM-dd HH:mm";

    // Basarili sonucu ayara yazar (gunu harcar, program kapanip acilinca da gorunur); basarisiz sonuc hicbir seye dokunmaz. Doner: yazildi mi.
    public static bool Remember(Settings s, UpdateResult r, DateTime at)
    {
        if (!Spends(r.State)) return false;
        s.UpdateLast = Day(at);
        s.UpdateState = r.State.ToString();
        s.UpdateVersion = r.Version;
        s.UpdateUrl = r.Url;
        s.UpdateAt = at.ToString(AtFormat, CultureInfo.InvariantCulture);
        return true;
    }

    // Ayardaki son sonuc ve saati; saat okunamiyorsa (eski dosya) bakilmamis sayilir
    public static UpdateResult Recall(Settings s, string current, out DateTime at)
    {
        if (!DateTime.TryParseExact(s.UpdateAt, AtFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out at)) return Of(UpdateState.NotChecked);
        return Restore(s.UpdateState, s.UpdateVersion, s.UpdateUrl, current);
    }

    // Tepsi haberi her surum icin bir kez (notified: en son haber verilen surum)
    public static bool ShouldNotify(UpdateResult r, string notified)
    {
        return r.State == UpdateState.Newer && r.Version != notified;
    }

    public static string Day(DateTime day) { return day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); }

    // Gunde en cok bir kez
    public static bool Due(string last, DateTime today) { return last != Day(today); }

    // Arka plan is parcaciginda cagrilir
    static UpdateResult Fetch()
    {
        try
        {
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;   // TLS 1.2 (.NET 4.5)
            HttpWebRequest request = (HttpWebRequest)WebRequest.Create(Api);
            request.UserAgent = AppInfo.Name;   // GitHub bos User-Agent kabul etmez; kullanici bilgisi yok
            request.Accept = "application/vnd.github+json";
            request.Timeout = request.ReadWriteTimeout = 10000;
            using (WebResponse response = request.GetResponse())
            using (StreamReader reader = new StreamReader(response.GetResponseStream()))
                return Evaluate(reader.ReadToEnd(), System.Windows.Forms.Application.ProductVersion);
        }
        catch (WebException ex)
        {
            HttpWebResponse r = ex.Response as HttpWebResponse;
            return Of(r != null && r.StatusCode == HttpStatusCode.NotFound ? UpdateState.NoRelease : UpdateState.Failed);
        }
        catch (Exception)
        {
            return Of(UpdateState.Failed);
        }
    }
}
