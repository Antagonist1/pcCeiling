using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

// Basit test calistirici (test kutuphanesi yok; csc ile derlenir, bkz. run-tests.bat).
// Basarisiz test varsa cikis kodu 1.
static class Tests
{
    static int failed, passed;

    static int Main()
    {
        GpuPowerSpikeIsIgnored();
        GpuPowerNormalReadingKept();
        GpuPowerWithinBoostHeadroomKept();
        GpuPowerFirstReadingInvalidIsUnknown();
        GpuPowerUnknownLimitStillRejectsAbsurd();
        NvmlStaysOpenWhileOneUserRemains();
        CapDropsWhenOverTarget();
        CapDropsAtLeastOneStep();
        CapUnchangedInDeadBand();
        CapRisesWhenUnderTarget();
        CapRemovedAtMaxClock();
        CapUnchangedWhenPowerUnknown();
        CapStaysOnStepAndAboveFloor();
        ClockModeWritesFixedCap();
        PowerModeWritesOnlyWhenCapChanges();
        PowerTargetRaiseReleasesCap();
        FailedWriteKeepsOldCap();
        OldProfileLinesSkipped();
        CpuBatteryOnlyFreesAc();
        CpuAcOnlyFreesDc();
        CpuAlwaysWritesOnce();
        CpuSplitOffEqualizes();
        CpuWriteSkipsAndStops();
        CpuShowsSide();
        CpuProfileTargets();
        CpuFitsActual();
        CpuSliderMaxIsUnlimited();
        CpuSavedValues();
        CpuNotesText();
        CpuSettingsRoundTrip();
        SummaryTwoSides();
        ProfileSummary();
        ProfileSubText();
        ProfileListWidth();
        UserTamDropped();
        BaseDeletedRoundTrip();
        SummaryUnknownGpu();
        TrayMenuPaints();
        SignatureLinkUrl();
        ThemedNumberClamps();
        ThemedNumberChangeEvent();
        ThemedNumberDecimals();
        SliderRepaintsWhole();
        IdleReleaseErrorIsRetried();
        ClockModeErrorIsRetried();
        RetriesAreBounded();
        PowerRetryKeepsCurrentCap();
        FailedWriteKeepsPolling();
        GpuErrorTexts();
        TrayTipProfile();
        TrayTipFree();
        TrayTipNoProfile();
        TrayTipEdited();
        TrayTipLongName();
        ProfileStateOf();
        ProfileSubEdited();
        StartupChoose();
        ProfileNameChecks();
        SettingsProfileEditedRoundTrip();
        SettingsProfileEditedMissingIsFalse();
        NewProfileLineReadsGpu();
        BadProfileLinesHandled();
        TempColorThreshold();
        BadgeFitsText();
        NowRowsNoGpu();
        NowRowsCapSame();
        NowRowsCapDiffers();
        NowRowsTarget();
        NowRowsGame();
        GridSizes();
        GridSlotsInsideAndApart();
        GridColumnsAlign();
        GridSettingsRamSlot();
        GridPagesFillHeight();
        ModeForScreens();
        GridArrangeHidesEmpty();
        MonitorSlotsMatchDesign();
        SettingsSlotsMatchDesign();
        RefreshRateTable();
        RefreshCounters();
        ResumeRewritesGpuCap();
        HeatNeedsTenSeconds();
        HeatCoolsAfterTwoMinutes();
        HeatUserChangeEndsSilently();
        HeatIgnoresUnknownReadings();
        HeatTargets();
        RamGuardDue();
        RamGuardOrder();
        RamTrimCases();
        RamTextCases();
        RamGbCases();
        ProfileFileRoundTrip();
        ProfileFileMerge();
        ProfileFileNote();
        ProfileImportOldHeader();
        AppNameSingleSource();
        AppCategoryLine();
        LeakScannerFindsTurkishLiterals();
        NoLeakedTurkishText();
        UndoLimitsAll();
        ResetKeepsMachineSettings();
        UpdateParsesRelease();
        UpdateComparesVersions();
        UpdateOncePerDay();
        UpdateSpendsAndRestores();
        GridEmptySlotHidesCard();
        MonitorCpuTexts();
        MonitorCoreGroups();
        MonitorGpuTexts();
        MonitorFpsTexts();
        MonitorFanTexts();
        MonitorFanStates();
        MissingHpInterfaceIsAbsent();
        MiniTileTextFits();
        FlowCardTextsFit();
        SettingsSurviveSaveAndLoad();
        LastPagesSurviveSaveAndLoad();
        ThemeModeChoice();
        LangResolveChoice();
        LangTextAndCulture();
        LangSettingRoundTrip();
        LangKeptOnReset();
        EnglishTexts();
        QuietDisplayName();
        LangNoteKinds();
        CommandLineFlags();
        OldSettingsFileLastPageDefaults();
        ProfileGpuMatching();
        SegmentedSelectsWithArrowsAndClick();
        SegmentedTextFits();
        GraphLegendFits();
        ComboHoverKeepsChosenRow();
        GraphScale();
        GraphGridThinsWhenShort();
        GraphFixedScaleKeepsValuesAbove100();
        GraphTargetLine();
        LiveTextsFitTheirCards();
        SummaryFpsNoGame();
        SummaryFps();
        SummaryCpu();
        SummaryGpu();
        SummaryTempWarn();
        SummarySideSpacing();
        SummaryMemComma();
        NotesParse();
        NotesItemSplit();
        NotesHeading();
        NotesEmbedded();
        NotesEnglishEmbedded();
        NotesNewsCases();
        NotesUpdatedTitle();
        NotesSettingsRoundTrip();
        NewSettingsDefaults();
        NewSettingsClamp();
        NewSettingsRoundTrip();
        UpdateResultRoundTrip();
        RamSettingsDefaults();
        RamSettingsClamp();
        RamSettingsTargetAboveStart();
        RamSettingsList();
        RamSettingsRoundTrip();
        RamSettingsResetToDefaults();

        Console.WriteLine();
        Console.WriteLine(failed == 0 ? "TUMU GECTI: " + passed + " test" : "BASARISIZ: " + failed + " / " + (passed + failed));
        return failed == 0 ? 0 : 1;
    }

    static void Check(string name, bool ok, string detail)
    {
        if (ok) passed++;
        else failed++;
        Console.WriteLine((ok ? "  ok    " : "  HATA  ") + name + (ok ? "" : "  -> " + detail));
    }

    // ---- NVML paylasimi (izleyici sayfasi + guc hedefi ayni baglantiyi kullanir) ----
    // Gercek karttan yalnizca okur; hicbir ayar degistirmez. NVIDIA yoksa atlanir.

    static void NvmlStaysOpenWhileOneUserRemains()
    {
        if (NvGpu.Open() != null)
        {
            Console.WriteLine("  atla  NVML paylasimi: NVIDIA karti yok");
            return;
        }
        NvGpu.Open();    // ikinci kullanici
        NvGpu.Close();   // biri birakti, digeri hala kullaniyor
        int open = NvGpu.Read().ClockMhz;
        NvGpu.Close();
        int closed = NvGpu.Read().ClockMhz;
        Check("bir kullanici birakinca NVML digeri icin acik kalir", open >= 0, "saat okunamadi: " + open);
        Check("son kullanici birakinca NVML kapanir", closed == -1, "kapali olmasi gerekirken saat " + closed);
    }

    // ---- GPU guc hedefi: yeni frekans tavani (0 = kilit yok) ----

    static void Same(string name, int expected, int actual)
    {
        Check(name, expected == actual, "beklenen " + expected + ", gelen " + actual);
    }

    static void CapDropsWhenOverTarget()
    {
        Same("tavan yokken asim: anlik saatten orantili iner", 1800, GpuLimiter.NextCap(80, 60, 0, 2400, 3105));
        Same("tavan varken asim: tavandan orantili iner", 1590, GpuLimiter.NextCap(75, 60, 2000, 1900, 3105));
        Same("saat okunamazsa en yuksek saatten iner", 2325, GpuLimiter.NextCap(80, 60, 0, -1, 3105));
    }

    static void CapDropsAtLeastOneStep()
    {
        // 464 * 60 / 61.81 = 450,4: yuvarlamayla yalniz 14 MHz inerdi
        Same("asimda en az 15 MHz iner", 435, GpuLimiter.NextCap(61.81, 60, 464, 464, 3105));
    }

    static void CapUnchangedInDeadBand()
    {
        Same("hedefin hemen altinda tavan degismez", 1650, GpuLimiter.NextCap(54.5, 60, 1650, 1650, 3105));
        Same("hedefin hemen ustunde tavan degismez", 1650, GpuLimiter.NextCap(61.5, 60, 1650, 1650, 3105));
        Same("olu bantta tavan yoksa kilit konmaz", 0, GpuLimiter.NextCap(58, 60, 0, 2000, 3105));
    }

    static void CapRisesWhenUnderTarget()
    {
        Same("hedefin altinda tavan 45 MHz yukselir", 1695, GpuLimiter.NextCap(40, 60, 1650, 1650, 3105));
        Same("hedefin altinda tavan yoksa yok kalir", 0, GpuLimiter.NextCap(10, 60, 0, 210, 3105));
    }

    static void CapRemovedAtMaxClock()
    {
        Same("en yuksek saate varinca kilit kaldirilir", 0, GpuLimiter.NextCap(30, 60, 3060, 3000, 3105));
        Same("en yuksegi asacaksa da kilit kaldirilir", 0, GpuLimiter.NextCap(30, 60, 3090, 3000, 3105));
    }

    static void CapUnchangedWhenPowerUnknown()
    {
        Same("guc bilinmiyorsa tavana dokunulmaz", 1650, GpuLimiter.NextCap(-1, 60, 1650, 1650, 3105));
    }

    static void CapStaysOnStepAndAboveFloor()
    {
        Same("tavan 300 MHz altina inmez", 300, GpuLimiter.NextCap(100, 20, 600, 600, 3105));
        string bad = "";
        for (int clock = 210; clock <= 3105; clock += 7)
            for (int power = 5; power <= 140; power += 3)
                foreach (int cap in new int[] { 0, clock })
                {
                    int next = GpuLimiter.NextCap(power, 50, cap, clock, 3105);
                    if (next != cap && next != 0 && (next % 15 != 0 || next < 300))
                        bad = "guc " + power + " saat " + clock + " tavan " + cap + " -> " + next;
                }
        Check("yeni tavan hep 15'in kati ve en az 300", bad.Length == 0, bad);
    }

    // ---- GPU sinir denetleyicisi (karta yazma yerine kayit tutulur) ----

    static List<int> writes;
    static int writeResult;

    static GpuLimiter FakeLimiter()
    {
        writes = new List<int>();
        writeResult = 0;
        return new GpuLimiter(delegate(int cap) { writes.Add(cap); return writeResult; });
    }

    static string Log()
    {
        List<string> s = new List<string>();
        foreach (int w in writes) s.Add(w.ToString());
        return string.Join(",", s.ToArray());
    }

    static void Sequence(string name, string expected)
    {
        Check(name, Log() == expected, "beklenen yazmalar [" + expected + "], gelen [" + Log() + "]");
    }

    static void ClockModeWritesFixedCap()
    {
        GpuLimiter g = FakeLimiter();
        g.Apply(GpuLimiter.ModeClock, 1500, 3105);
        g.Step(90, 1500, 3105);                        // frekans modunda olcume gore ayar yok
        g.Apply(GpuLimiter.ModeClock, 3105, 3105);     // en yuksek = sinirsiz
        g.Apply(GpuLimiter.ModeClock, 900, 3105);
        g.Apply(GpuLimiter.ModeNone, 0, 3105);
        Sequence("frekans modu sabit tavan yazar, en yuksek ve sinirsiz kilidi kaldirir", "1500,0,900,0");
    }

    // Anlik surucu hatasi (999): kart bostayken yeni yazma olmaz, hata ekranda takili kalirdi
    static void IdleReleaseErrorIsRetried()
    {
        GpuLimiter g = FakeLimiter();
        writeResult = 999;
        g.Apply(GpuLimiter.ModePower, 50, 3105);
        writeResult = 0;
        g.Step(10, 210, 3105);
        g.Step(10, 210, 3105);
        Sequence("basarisiz kilit kaldirma bosta yeniden denenir, basarinca durur", "0,0");
        Same("yeniden deneme basarinca hata silinir", 0, g.Error);
    }

    static void ClockModeErrorIsRetried()
    {
        GpuLimiter g = FakeLimiter();
        writeResult = 999;
        g.Apply(GpuLimiter.ModeClock, 1500, 3105);
        writeResult = 0;
        g.Step(10, 210, 3105);
        g.Step(10, 210, 3105);
        Sequence("frekans modunda basarisiz tavan yeniden yazilir", "1500,1500");
        Same("yeniden yazilan tavan izlenir", 1500, g.CapMhz);
    }

    static void RetriesAreBounded()
    {
        GpuLimiter g = FakeLimiter();
        writeResult = 999;
        g.Apply(GpuLimiter.ModeNone, 0, 3105);
        for (int i = 0; i < 30; i++) g.Step(10, 210, 3105);
        Same("kalici hatada deneme sinirli", 1 + GpuLimiter.MaxRetries, writes.Count);
        Same("kalici hata gorunur kalir", 999, g.Error);
        g.Apply(GpuLimiter.ModeNone, 0, 3105);
        Check("yeni secim denemeleri yeniden baslatir", g.NeedsRetry, "NeedsRetry kapali");
    }

    // Uykudan donunce surucu kilidi unutmus olabilir: eldeki tavan yeniden yazilir
    static void ResumeRewritesGpuCap()
    {
        GpuLimiter g = FakeLimiter();
        g.Apply(GpuLimiter.ModeClock, 1500, 3105);
        g.Reapply();
        Sequence("uyanista frekans tavani yeniden yazilir", "1500,1500");

        g = FakeLimiter();
        g.Apply(GpuLimiter.ModePower, 60, 3105);
        g.Step(80, 2400, 3105);   // 1800 yazildi
        g.Reapply();
        Sequence("uyanista guc modunda eldeki tavan yazilir", "0,1800,1800");

        g = FakeLimiter();
        g.Reapply();
        Sequence("sinir yokken uyanista karta yazilmaz", "");

        g = FakeLimiter();
        writeResult = 999;
        g.Apply(GpuLimiter.ModeClock, 1500, 3105);
        writeResult = 0;
        g.Reapply();
        Sequence("uyanista yazilamamis tavan yeniden yazilir", "1500,1500");

        g = FakeLimiter();
        writeResult = 999;
        g.Apply(GpuLimiter.ModeClock, 1500, 3105);
        for (int i = 0; i < 30; i++) g.Step(10, 210, 3105);
        g.Reapply();
        Check("uyanis yeni deneme hakki verir", g.NeedsRetry, "NeedsRetry kapali");
        writeResult = 0;
    }

    static string Release(string tag, string url)
    {
        return "{\"url\":\"https://api.github.com/x\",\"html_url\": \"" + url + "\",\"author\":{\"html_url\":\"https://github.com/kisi\"}," +
               "\"tag_name\":\"" + tag + "\",\"draft\":false}";
    }

    static string Found(UpdateResult r) { return r.State + " " + r.Version + " " + r.Url; }

    static void UpdateParsesRelease()
    {
        string page = "https://github.com/Antagonist1/pcCeiling/releases/tag/v0.13.0";
        Is("guncelleme: yeni surum etiketi ve yayin sayfasi okunur", "Newer 0.13.0 " + page, Found(Updates.Evaluate(Release("v0.13.0", page), "0.12.0.208")));
        Is("guncelleme: ayni surum guncel", "Current  ", Found(Updates.Evaluate(Release("v0.12.0", page), "0.12.0.208")));
        Is("guncelleme: alan yoksa bakilamadi", "Failed  ", Found(Updates.Evaluate("{\"message\":\"hata\"}", "0.12.0")));
        Is("guncelleme: GitHub disi adres acilmaz", "Failed  ", Found(Updates.Evaluate(Release("v9.0.0", "file:///c:/x.exe"), "0.12.0")));
    }

    static void UpdateComparesVersions()
    {
        Is("guncelleme: buyuk surum yeni", "True,True", Updates.IsNewer("0.13.0", "0.12.1") + "," + Updates.IsNewer("1.0.0", "0.12.0"));
        Is("guncelleme: sayisal karsilastirir (0.9 < 0.10)", "True,False", Updates.IsNewer("v0.10.0", "0.9.0") + "," + Updates.IsNewer("0.9.5", "0.10.0"));
        Is("guncelleme: dorduncu parca sayilmaz", "False", "" + Updates.IsNewer("0.12.0", "0.12.0.5"));
        Is("guncelleme: eski ve esit yeni degil", "False,False", Updates.IsNewer("V0.11.9", "0.12.0") + "," + Updates.IsNewer("0.12.0", "0.12.0"));
        Is("guncelleme: bozuk etiket yeni sayilmaz", "False,False", Updates.IsNewer("son", "0.12.0") + "," + Updates.IsNewer("1.x", "0.12.0"));
    }

    static void UpdateOncePerDay()
    {
        DateTime day = new DateTime(2026, 12, 4);
        Is("guncelleme: hic bakilmadiysa bakilir", "True", "" + Updates.Due("", day));
        Is("guncelleme: bugun bakildiysa bakilmaz", "False", "" + Updates.Due("2026-12-04", day));
        Is("guncelleme: ertesi gun bakilir", "True", "" + Updates.Due("2026-12-03", day));
        Is("guncelleme: gun bicimi", "2026-12-04", Updates.Day(day));
    }

    static string Restored(string state, string version, string url, string current)
    {
        return Found(Updates.Restore(state, version, url, current));
    }

    // Yalniz basarili bakis gunu harcar; kayitli sonuc acilista geri gelir; tepsi haberi her surum icin bir kez
    static void UpdateSpendsAndRestores()
    {
        string page = "https://github.com/Antagonist1/pcCeiling/releases/tag/v1.0.0";
        Is("guncelleme: basarili bakis gunu harcar", "True,True,True", Updates.Spends(UpdateState.Current) + "," + Updates.Spends(UpdateState.Newer) + "," + Updates.Spends(UpdateState.NoRelease));
        Is("guncelleme: basarisiz bakis gunu harcamaz", "False,False", Updates.Spends(UpdateState.Failed) + "," + Updates.Spends(UpdateState.NotChecked));
        Is("guncelleme: kayitli yeni surum, kurulu eskiyse yine yeni (adres korunur)", "Newer 1.0.0 " + page, Restored("Newer", "1.0.0", page, "0.12.0.5"));
        Is("guncelleme: kayitli yeni surum kuruluya esit ya da eskiyse guncel", "Current  ,Current  ", Restored("Newer", "1.0.0", page, "1.0.0.100") + "," + Restored("Newer", "1.0.0", page, "1.2.0"));
        Is("guncelleme: kayitli guncel ve yayin-yok geri gelir", "Current  ,NoRelease  ", Restored("Current", "", "", "1.0.0") + "," + Restored("NoRelease", "", "", "1.0.0"));
        Is("guncelleme: bos, bilinmeyen ve basarisiz kayit bakilmamis sayilir", "NotChecked  ,NotChecked  ,NotChecked  ", Restored("", "", "", "1.0.0") + "," + Restored("Failed", "", "", "1.0.0") + "," + Restored("xyz", "", "", "1.0.0"));
        Is("guncelleme: kayitli adres GitHub disiysa yeni surum dusar", "NotChecked  ", Restored("Newer", "9.0.0", "file:///c:/x.exe", "1.0.0"));
        Is("guncelleme: kayitli yeni surumun surumu bossa dusar", "NotChecked  ", Restored("Newer", "", page, "1.0.0"));
        // sonucu ayara yazma ve geri okuma (program kapanip acilinca)
        Settings s = new Settings();
        DateTime at = new DateTime(2026, 12, 15, 18, 30, 0), back;
        Is("guncelleme: basarisiz sonuc ayara yazilmaz, gun harcanmaz", "False//", Updates.Remember(s, new UpdateResult { State = UpdateState.Failed }, at) + "/" + s.UpdateLast + "/" + s.UpdateState);
        Is("guncelleme: guncel sonuc gunu harcar ve yazilir", "True/2026-12-15/Current/2026-12-15 18:30", Updates.Remember(s, new UpdateResult { State = UpdateState.Current }, at) + "/" + s.UpdateLast + "/" + s.UpdateState + "/" + s.UpdateAt);
        Is("guncelleme: basarisiz bakis eski kaydi bozmaz", "False/Current", Updates.Remember(s, new UpdateResult { State = UpdateState.Failed }, at.AddHours(2)) + "/" + s.UpdateState);
        UpdateResult got = Updates.Recall(Settings.Parse(s.ToLines()), "1.0.0.5", out back);
        Is("guncelleme: guncel sonuc ve saati dosyadan geri gelir", "Current  /2026-12-15 18:30", Found(got) + "/" + back.ToString("yyyy-MM-dd HH:mm"));
        Updates.Remember(s, new UpdateResult { State = UpdateState.Newer, Version = "1.0.1", Url = page }, at);
        Is("guncelleme: yeni surum sonucu dosyadan geri gelir", "Newer 1.0.1 " + page, Found(Updates.Recall(Settings.Parse(s.ToLines()), "1.0.0.5", out back)));
        Is("guncelleme: saati olmayan kayit bakilmamis sayilir", "NotChecked  ", Found(Updates.Recall(new Settings { UpdateState = "Current" }, "1.0.0", out back)));
        UpdateResult newer = new UpdateResult { State = UpdateState.Newer, Version = "1.0.1", Url = page };
        Is("guncelleme: yeni surum bildirilmediyse haber verilir", "True", "" + Updates.ShouldNotify(newer, ""));
        Is("guncelleme: ayni surum ikinci kez haber vermez", "False", "" + Updates.ShouldNotify(newer, "1.0.1"));
        Is("guncelleme: baska surum yine haber verir", "True", "" + Updates.ShouldNotify(newer, "1.0.0"));
        Is("guncelleme: yeni olmayan sonuc haber vermez", "False,False", Updates.ShouldNotify(new UpdateResult { State = UpdateState.Current }, "") + "," + Updates.ShouldNotify(new UpdateResult { State = UpdateState.Failed }, ""));
    }

    static string Names(Settings s)
    {
        List<string> names = new List<string>();
        foreach (Profile p in s.Custom) names.Add(p.Name);
        return string.Join(",", names.ToArray());
    }

    static void ProfileFileRoundTrip()
    {
        List<Profile> list = new List<Profile> {
            new Profile { Name = "Eski", Cpu = new CpuSide(3600, 0, 100), GpuMode = -1 },
            new Profile { Name = "Oyun", Ac = new CpuSide(0, 2, 100), Dc = new CpuSide(2800, 0, 90), GpuMode = 1, GpuValue = 60 } };
        List<string> lines = ProfileFile.Write(list);
        Is("disa aktarim: baslik ve profil basina bir satir", "# pcCeiling profilleri / 3", lines[0] + " / " + lines.Count);
        Settings s = new Settings();
        ImportCount n = ProfileFile.Merge(s, lines);
        Is("disa aktar -> ice aktar ayni profiller", "2/0 Eski/3600,0,100/3600,0,100/-1/0;Oyun/0,2,100/2800,0,90/1/60",
            n.Added + "/" + n.Changed + " " + Fields(s.Custom[0]) + ";" + Fields(s.Custom[1]));
    }

    static void ProfileFileMerge()
    {
        Settings s = new Settings();
        s.Custom.Add(new Profile { Name = "Oyun", Cpu = new CpuSide(3000), GpuMode = -1 });
        s.Custom.Add(new Profile { Name = "Film", Cpu = new CpuSide(2000), GpuMode = -1 });
        s.ProfileOrder.AddRange(new string[] { "Oyun", "Film" });
        s.LastProfile = "Oyun";
        s.HeatProfile = "Oyun";
        ImportCount n = ProfileFile.Merge(s, new string[] {
            "# pcCeiling profilleri", "Profile=OYUN|2400|0|90|2400|0|90|-1|0", "Profile=Yeni|0|2|100|0|2|100|-1|0",
            "Profile=full speed|1|0|100|1|0|100|-1|0", "Profile=Sessiz|1|0|100|1|0|100|-1|0", "Profile=bozuk|1|2", "bozuk satir", "GpuMode=2" });
        Is("ice aktarim: 1 eklenen 1 degisen", "1/1", n.Added + "/" + n.Changed);
        Is("ice aktarim: ayni ad yerinde degisir, yeni ad sona, hazir adlar ve bozuk satirlar atlanir", "OYUN,Film,Yeni", Names(s));
        Same("ice aktarim: degisen profil dosyadaki degeri alir", 2400, s.Custom[0].Ac.CapMhz);
        Is("ice aktarim: adin yazimi degisince sira ve secimler yeni adi izler", "OYUN,Film OYUN OYUN",
            string.Join(",", s.ProfileOrder.ToArray()) + " " + s.LastProfile + " " + s.HeatProfile);
        Same("ice aktarim: baska ayara dokunmaz", 0, s.GpuMode);
        Settings gone = new Settings { BaseDeleted = true };
        ProfileFile.Merge(gone, new string[] { "Profile=Sessiz|1000|0|100|1000|0|100|-1|0" });
        Is("ice aktarim: silinmis Sessiz'in adi alinabilir", "Sessiz", Names(gone));
    }

    static void ProfileFileNote()
    {
        Is("ice aktarim notu: ikisi", "3 profil eklendi, 1 değişti", ProfileFile.Note(new ImportCount { Added = 3, Changed = 1 }));
        Is("ice aktarim notu: yalniz eklenen", "2 profil eklendi", ProfileFile.Note(new ImportCount { Added = 2 }));
        Is("ice aktarim notu: yalniz degisen", "2 profil değişti", ProfileFile.Note(new ImportCount { Changed = 2 }));
        Is("ice aktarim notu: hic", "Dosyada alınacak profil yok.", ProfileFile.Note(new ImportCount()));
    }

    // Ad degisikliginden once disa aktarilmis dosyalar okunmaya devam eder
    static void ProfileImportOldHeader()
    {
        Settings s = new Settings();
        ImportCount n = ProfileFile.Merge(s, new string[] { "# CPU Throttle profilleri", "Profile=Eski|3600|0|100|3600|0|100|-1|0" });
        Is("ice aktarim: eski adla disa aktarilan dosya okunur", "1 Eski", n.Added + " " + Names(s));
    }

    // Adin tek kaynagi AppInfo.cs. Kaynaklar calisma klasorunden okunur: run-tests.bat'ta proje koku, mutate.py'de bozulmus kopya.
    static void AppNameSingleSource()
    {
        List<string> old = new List<string>(), copied = new List<string>();
        bool source = false;
        foreach (string path in Directory.GetFiles(".", "*.cs"))
        {
            string file = Path.GetFileName(path);
            if (file == "Tests.cs") continue;
            string text = File.ReadAllText(path);
            if (Regex.IsMatch(text, "cpu ?throttle", RegexOptions.IgnoreCase)) old.Add(file);
            if (file == "AppInfo.cs") source = true;
            else if (text.Contains("pcCeiling")) copied.Add(file);   // surum notu adi yazabilir
        }
        old.Sort(StringComparer.Ordinal);
        copied.Sort(StringComparer.Ordinal);
        Is("uygulama adi: kaynaklar okundu, AppInfo.cs var", "True", source.ToString());
        Is("uygulama adi: eski ad kaynakta yok", "", string.Join(",", old.ToArray()));
        Is("uygulama adi: yeni ad yalniz AppInfo.cs'te", "", string.Join(",", copied.ToArray()));
    }

    // ---- Kacak yazi taramasi: Turkce harfli dize sabiti Lang.T(...) disinda kalmamali (Ingilizce arayuz) ----

    // Henuz cevrilmemis dosyalar; her dosya cevrilince listeden SILINIR (elle: ASCII yazilmis Turkce de var, tarama onu gormez).
    // Liste bosalinca tarama tam kapidir.
    static readonly string[] PendingTranslation = { };

    // Bilerek Turkce kalan dize sabitleri (tam metin; her birinin nedeni yaninda yazilir).
    static readonly string[] AllowedTurkishLiterals = { "Türkçe", "Değişen", "Düzeltilen" };   // Türkçe: dilin kendi adi, iki dilde de ayni; ikisi: Turkce dosyanin grup adlari (ReleaseNotes.GroupName, dosyanin diline gore)

    static bool HasTurkishLetter(string s)
    {
        return s.IndexOfAny("çğıöşüÇĞİÖŞÜ".ToCharArray()) >= 0;
    }

    // Kaynakta Turkce harfli dize sabitlerini bulur ("satir: metin"); yorumlar, karakter sabitleri ve
    // Lang.T( cagrisinin ilk parametresi sayilmaz.
    static List<string> FindTurkishLiterals(string t)
    {
        List<string> found = new List<string>();
        int line = 1, i = 0;
        while (i < t.Length)
        {
            char c = t[i];
            if (c == '\n') { line++; i++; }
            else if (c == '/' && i + 1 < t.Length && t[i + 1] == '/') { while (i < t.Length && t[i] != '\n') i++; }
            else if (c == '/' && i + 1 < t.Length && t[i + 1] == '*')
            {
                i += 2;
                while (i + 1 < t.Length && !(t[i] == '*' && t[i + 1] == '/')) { if (t[i] == '\n') line++; i++; }
                i += 2;
            }
            else if (c == '\'')
            {
                i++;
                if (i < t.Length && t[i] == '\\') i++;
                i++;
                while (i < t.Length && t[i] != '\'') i++;
                i++;
            }
            else if (c == '"')
            {
                bool verbatim = i > 0 && t[i - 1] == '@';
                int start = i, startLine = line;
                System.Text.StringBuilder sb = new System.Text.StringBuilder();
                i++;
                while (i < t.Length)
                {
                    if (verbatim)
                    {
                        if (t[i] == '"') { if (i + 1 < t.Length && t[i + 1] == '"') { sb.Append('"'); i += 2; continue; } break; }
                    }
                    else
                    {
                        if (t[i] == '\\') { sb.Append(t[i]); i++; if (i < t.Length) sb.Append(t[i]); i++; continue; }
                        if (t[i] == '"') break;
                    }
                    if (t[i] == '\n') line++;
                    sb.Append(t[i]); i++;
                }
                i++;
                string lit = sb.ToString();
                int b = start - (verbatim ? 1 : 0) - 1;
                while (b >= 0 && char.IsWhiteSpace(t[b])) b--;
                bool langFirst = b >= 6 && t.Substring(b - 6, 7) == "Lang.T(";
                if (HasTurkishLetter(lit) && !langFirst && Array.IndexOf(AllowedTurkishLiterals, lit) < 0)
                    found.Add(startLine + ": " + lit);
            }
            else i++;
        }
        return found;
    }

    static string Leaks(string source) { return string.Join("|", FindTurkishLiterals(source).ToArray()); }

    static void LeakScannerFindsTurkishLiterals()
    {
        Is("kacak taramasi: Turkce harfli dize bulunur", "1: ağ", Leaks("var a = \"ağ\";"));
        Is("kacak taramasi: Lang.T ilk parametresi sayilmaz", "", Leaks("x = Lang.T(\"ağ\", \"net\");"));
        Is("kacak taramasi: Lang.T satir sonrasi ilk parametre sayilmaz", "", Leaks("x = Lang.T(\n    \"ağ\", \"net\");"));
        Is("kacak taramasi: Lang.T ikinci parametresi sayilir", "1: şu", Leaks("x = Lang.T(\"a\", \"şu\");"));
        Is("kacak taramasi: yorum ve karakter sayilmaz", "", Leaks("// ağ \"ğ\"\n/* \"ş\" */ char c = 'ğ'; char q = '\"'; char e = '\';"));
        Is("kacak taramasi: kacisli tirnaktan sonra devam eder", "1: a\\\"ş", Leaks("s = \"a\\\"ş\";"));
        Is("kacak taramasi: @ dizesi ve satir sayimi", "3: ğ\"x", Leaks("a\n\n@\"ğ\"\"x\""));
        Is("kacak taramasi: Turkce harfsiz dize sayilmaz", "", Leaks("s = \"Kaydet\";"));
    }

    // Kokteki *.cs dosyalarinda cevrilmemis Turkce dize sabiti kalmamali (calisma klasoru: run-tests.bat'ta proje koku, mutate.py'de bozulmus kopya).
    static void NoLeakedTurkishText()
    {
        string[] files = Directory.GetFiles(".", "*.cs");
        int total = 0, scanned = 0;
        foreach (string path in files)
        {
            string file = Path.GetFileName(path);
            if (file == "Tests.cs") continue;
            total++;
            List<string> leaks = FindTurkishLiterals(File.ReadAllText(path));
            if (Array.IndexOf(PendingTranslation, file) >= 0) continue;
            scanned++;
            Is("kacak yazi: " + file, "", string.Join(" | ", leaks.ToArray()));
        }
        Check("kacak yazi: kaynak dosyalar bulundu", total > 0, "kaynak yok (calisma klasoru?)");
        Is("kacak yazi: taranan dosya sayisi", (total - PendingTranslation.Length).ToString(), scanned.ToString());
    }

    // Kategori satiri (GitHub aciklamasi, exe "Comments" alani, Hakkinda) tek sabit: AppInfo.Category / Tagline
    static void AppCategoryLine()
    {
        object[] a = System.Reflection.Assembly.GetExecutingAssembly()
            .GetCustomAttributes(typeof(System.Reflection.AssemblyDescriptionAttribute), false);
        string desc = a.Length > 0 ? ((System.Reflection.AssemblyDescriptionAttribute)a[0]).Description : "(yok)";
        Check("kategori: AppInfo.Category bos degil", AppInfo.Category.Length > 0, "bos");
        Check("kategori: AppInfo.Tagline bos degil", AppInfo.Tagline.Length > 0, "bos");
        Is("kategori: exe aciklamasi (Comments) AppInfo.Category", AppInfo.Category, desc);
    }

    // --reset: islemci tavani ve yuzde sinirsiz, kapali turbo acik; ekran karti, Run ve gorev geri alinir; biri patlasa digerleri yapilir
    static void UndoLimitsAll()
    {
        CpuReadFn oldRead = PowerLimit.Reader;
        CpuWriteFn oldWrite = PowerLimit.Writer;
        uint[] cap = { 3600, 2400 }, boost = { 0, 2 }, pct = { 70, 80 };   // [sarj, pil]
        try
        {
            PowerLimit.Reader = delegate(string setting, out uint ac, out uint dc)
            {
                uint[] v = setting == PowerLimit.FreqMax ? cap : setting == PowerLimit.BoostMode ? boost : pct;
                ac = v[0];
                dc = v[1];
                return true;
            };
            PowerLimit.Writer = delegate(int c, int b, int p, bool ac, bool dc)
            {
                if (c >= 0) { if (ac) cap[0] = (uint)c; if (dc) cap[1] = (uint)c; }
                if (b >= 0) { if (ac) boost[0] = (uint)b; if (dc) boost[1] = (uint)b; }
                if (p >= 0) { if (ac) pct[0] = (uint)p; if (dc) pct[1] = (uint)p; }
                return null;
            };
            int gpu = 0, run = 0, task = 0;
            List<string> failed = UndoLimits.Run(delegate { gpu++; return 0; }, delegate { run++; }, delegate { task++; });
            Is("--reset: islemci tavani iki kaynakta da sinirsiz", "0/0", cap[0] + "/" + cap[1]);
            Is("--reset: en yuksek islemci durumu %100", "100/100", pct[0] + "/" + pct[1]);
            Is("--reset: kapali turbo acilir, acik olana dokunulmaz", "1/2", boost[0] + "/" + boost[1]);
            Is("--reset: ekran karti, Run ve gorev birer kez geri alinir", "1/1/1", gpu + "/" + run + "/" + task);
            Is("--reset: hata yok", "", string.Join(",", failed.ToArray()));

            gpu = run = task = 0;
            failed = UndoLimits.Run(delegate { gpu++; return 4; }, delegate { run++; throw new InvalidOperationException("x"); }, delegate { task++; });
            Is("--reset: ekran karti ve Run patlasa da gorev yine silinir", "1/1/1", gpu + "/" + run + "/" + task);
            Is("--reset: hatalar adlariyla bildirilir", "ekran karti: NVML 4|Windows ile baslat: x", string.Join("|", failed.ToArray()));
        }
        finally
        {
            PowerLimit.Reader = oldRead;
            PowerLimit.Writer = oldWrite;
        }
    }

    static void ResetKeepsMachineSettings()
    {
        Settings old = new Settings { FanEnabled = true, TaskExePath = @"C:\x\a.exe", HandoffTray = true, PeakMhz = 5100,
                                      ThemeMode = 2, HeatGuard = true, Refresh = 2, CpuSplit = true, GpuMode = 1, BaseDeleted = true,
                                      LastProfile = "Oyun", UpdateCheck = false, NotesSeen = "0.12.1", NotesAnnounced = "0.12.1" };
        old.Custom.Add(new Profile { Name = "Oyun" });
        Settings r = Settings.ResetKeeping(old);
        Is("sifirlamada korunanlar: yonetici modu, gorev yolu, devir, tepe hiz", "True/a.exe/True/5100",
            r.FanEnabled + "/" + System.IO.Path.GetFileName(r.TaskExePath) + "/" + r.HandoffTray + "/" + r.PeakMhz);
        Is("sifirlamada korunanlar: gorulen surum notlari (yeniden haber verilmez)", "0.12.1/0.12.1", r.NotesSeen + "/" + r.NotesAnnounced);
        Is("sifirlamada geri kalan ilk haline doner", "0/False/0/False/0/False//True/0",
            r.ThemeMode + "/" + r.HeatGuard + "/" + r.Refresh + "/" + r.CpuSplit + "/" + r.GpuMode + "/" + r.BaseDeleted + "/" +
            r.LastProfile + "/" + r.UpdateCheck + "/" + r.Custom.Count);
    }

    // Sicaklik korumasi: sn saniyesinde okunan degerler; doner: "sn:olay" listesi (olaysizlar yazilmaz).
    // temps(sn) -> { islemci, ekran karti }; userAt: o saniyede kullanicinin profil degistirdigi gorulur.
    static string HeatRun(HeatGuard g, int from, int to, Func<int, double[]> temps, int userAt = int.MaxValue)
    {
        DateTime start = new DateTime(2026, 1, 1, 12, 0, 0);
        List<string> got = new List<string>();
        for (int sn = from; sn <= to; sn++)
        {
            double[] t = temps(sn);
            HeatEvent e = g.Step(start.AddSeconds(sn), t[0], (int)t[1], sn == userAt);
            if (e != HeatEvent.None) got.Add(sn + ":" + e);
        }
        return string.Join(",", got.ToArray());
    }

    static double[] C(double cpu, double gpu = 40) { return new double[] { cpu, gpu }; }

    static void HeatNeedsTenSeconds()
    {
        Is("isi: 10 sn araliksiz asinca bir kez", "10:Hot", HeatRun(new HeatGuard(), 0, 60, sn => C(96)));
        Is("isi: sinirin kendisi asim degil", "", HeatRun(new HeatGuard(), 0, 60, sn => C(90, 85)));
        Is("isi: arada inince sayac bastan", "19:Hot", HeatRun(new HeatGuard(), 0, 30, sn => C(sn == 8 ? 89 : 96)));
        Is("isi: ekran karti da sayilir", "10:Hot", HeatRun(new HeatGuard(), 0, 30, sn => C(50, 86)));
        Is("isi: sinirlar ayardan gelir", "10:Hot", HeatRun(new HeatGuard { CpuLimit = 70 }, 0, 30, sn => C(71)));
        HeatGuard gap = new HeatGuard();
        HeatRun(gap, 0, 5, sn => C(96));
        Is("isi: uzun aradan (uyku) sonra sayac bastan", "610:Hot", HeatRun(gap, 600, 620, sn => C(96)));
    }

    static void HeatCoolsAfterTwoMinutes()
    {
        Is("isi: sinirin 10 derece altinda 2 dk kalinca sogudu", "10:Hot,140:Cooled",
            HeatRun(new HeatGuard(), 0, 300, sn => C(sn < 20 ? 96 : 79)));
        Is("isi: 10 derece altina inmeden sogumus sayilmaz", "10:Hot", HeatRun(new HeatGuard(), 0, 300, sn => C(sn < 20 ? 96 : 80)));
        Is("isi: soguma arasinda isinirsa sure bastan", "10:Hot,201:Cooled",
            HeatRun(new HeatGuard(), 0, 300, sn => C(sn < 20 ? 96 : sn == 80 ? 85 : 70)));
        Is("isi: iki sicaklik da sogumali", "10:Hot", HeatRun(new HeatGuard(), 0, 300, sn => C(sn < 20 ? 96 : 60, 75)));
        Is("isi: soguduktan sonra yeni sicak donem bildirilir", "10:Hot,140:Cooled,210:Hot",
            HeatRun(new HeatGuard(), 0, 250, sn => C(sn < 20 || sn >= 200 ? 96 : 60)));
    }

    static void HeatUserChangeEndsSilently()
    {
        Is("isi: kullanici profil degistirirse sogudu gelmez, ayni donemde yeni bildirim de yok", "10:Hot",
            HeatRun(new HeatGuard(), 0, 160, sn => C(sn < 60 ? 96 : sn < 100 ? 70 : sn < 130 ? 96 : 70), 30));
        Is("isi: birakilan donem soguyunca kapanir, sonraki sicaklik yine bildirilir", "10:Hot,310:Hot",
            HeatRun(new HeatGuard(), 0, 320, sn => C(sn < 20 || sn >= 300 ? 96 : 60), 30));
        Is("isi: birakilandan sonraki donem yine sogudu der", "10:Hot,310:Hot,440:Cooled",
            HeatRun(new HeatGuard(), 0, 500, sn => C(sn < 20 || (sn >= 300 && sn < 320) ? 96 : 60), 30));
    }

    static void HeatIgnoresUnknownReadings()
    {
        Is("isi: okunamayan degerler sayaci bozmaz", "10:Hot",
            HeatRun(new HeatGuard(), 0, 30, sn => sn == 5 ? C(double.NaN, -1) : C(96)));
        Is("isi: islemci okunamazken ekran karti sayilir", "10:Hot", HeatRun(new HeatGuard(), 0, 30, sn => C(double.NaN, 90)));
        Is("isi: hic okuma yokken sogudu denmez", "10:Hot",
            HeatRun(new HeatGuard(), 0, 300, sn => sn < 20 ? C(96) : C(double.NaN, -1)));
    }

    static void HeatTargets()
    {
        List<Profile> all = new List<Profile> { new Profile { Name = "Sessiz" }, new Profile { Name = Profile.FullName, Locked = true },
                                                new Profile { Name = "Oyun" } };
        Is("isi: gecilecek profiller arasinda Full Speed yok", "Sessiz,Oyun", string.Join(",", HeatGuard.Targets(all).ToArray()));
        Is("isi: secili profil duruyorsa kalir", "Oyun", HeatGuard.Target("Oyun", all));
        Is("isi: silinen profil secimden duser", "", HeatGuard.Target("Eski", all));
        Is("isi: Full Speed secim olamaz", "", HeatGuard.Target(Profile.FullName, all));
    }

    // RAM bekcisi: Due(now, bos MB). Bakis araligi cagirandadir; kural yalniz esik ve bekleme suresine bakar.
    static void RamGuardDue()
    {
        DateTime t0 = new DateTime(2026, 1, 1, 12, 0, 0);
        RamGuard g = new RamGuard();   // baslangic 2560 MB (2,5 GB)
        Is("ram: esigin altinda ilk bakista bosaltilir", "True", g.Due(t0, 2300).ToString());
        Is("ram: esigin kendisinde bosaltilmaz", "False", g.Due(t0, 2560).ToString());
        Is("ram: esigin ustunde bosaltilmaz", "False", g.Due(t0, 6000).ToString());
        g.Trimmed(t0);
        Is("ram: bosaltmadan 59 sn sonra bekler", "False", g.Due(t0.AddSeconds(59), 2000).ToString());
        Is("ram: bosaltmadan 60 sn sonra yeniden", "True", g.Due(t0.AddSeconds(60), 2000).ToString());
        RamGuard hand = new RamGuard();
        hand.Trimmed(t0);   // elle bosaltma da bekleme suresini baslatir
        Is("ram: elle bosaltma bekleme suresini baslatir", "False/True", hand.Due(t0.AddSeconds(30), 100) + "/" + hand.Due(t0.AddSeconds(61), 100));
        RamGuard custom = new RamGuard { StartMb = 4096 };
        Is("ram: esik ayardan gelir", "True/False", custom.Due(t0, 3000) + "/" + custom.Due(t0, 4096));
    }

    static ProcInfo Pi(int pid, string name, long mb) { return new ProcInfo { Pid = pid, Name = name, WorkingSet = mb * 1024 * 1024 }; }

    static string RamOrder(List<ProcInfo> procs, string[] exclude, int fg)
    {
        List<string> names = new List<string>();
        foreach (ProcInfo p in RamGuard.Order(procs, exclude, fg)) names.Add(p.Name);
        return string.Join(",", names.ToArray());
    }

    static void RamGuardOrder()
    {
        List<ProcInfo> all = new List<ProcInfo> { Pi(1, "kucuk.exe", 200), Pi(2, "buyuk.exe", 900), Pi(3, "orta.exe", 500) };
        Is("ram: buyukten kucuge siralar", "buyuk.exe,orta.exe,kucuk.exe", RamOrder(all, new string[0], -1));
        Is("ram: on pencere atlanir", "buyuk.exe,kucuk.exe", RamOrder(all, new string[0], 3));
        Is("ram: listedeki ad buyuk/kucuk harf ve .exe farkina bakmadan atlanir", "buyuk.exe",
            RamOrder(all, new string[] { "ORTA", "Kucuk.EXE" }, -1));
        Is("ram: dwm ve audiodg her durumda dokunulmaz", "oyun.exe",
            RamOrder(new List<ProcInfo> { Pi(4, "dwm.exe", 800), Pi(5, "audiodg.exe", 700), Pi(6, "oyun.exe", 600) }, new string[0], -1));
        Is("ram: sistem sureclerinin adi .exe'siz da tanir", "oyun.exe",
            RamOrder(new List<ProcInfo> { Pi(4, "System", 800), Pi(5, "Memory Compression", 700), Pi(6, "oyun.exe", 600) }, new string[0], -1));
        Is("ram: 50 MB alti atlanir", "a.exe", RamOrder(new List<ProcInfo> { Pi(7, "a.exe", 50), Pi(8, "b.exe", 49) }, new string[0], -1));
        Is("ram: bos liste bos doner", "", RamOrder(new List<ProcInfo>(), new string[0], -1));
    }

    // RAM bosaltici: sahte bellek. Her basarili Trim, bos RAM'i o surecin calisma kumesi kadar artirir (drop: tersine dusurur).
    // Lag: gercek Windows gibi bos RAM Trim'den hemen sonra degil, Settle() beklemesinden sonra yukselir.
    class FakeMem : IMemory
    {
        public double Avail, Pending;
        public bool Lag;
        public int Settles;
        public List<ProcInfo> Procs = new List<ProcInfo>();
        public List<int> Trimmed = new List<int>();
        public HashSet<int> Fails = new HashSet<int>();
        public int Foreground = -1;
        public double Drop;
        public double AvailMb() { return Avail; }
        public List<ProcInfo> Processes() { return Procs; }
        public int ForegroundPid() { return Foreground; }
        public void Settle() { Settles++; Avail += Pending; Pending = 0; }
        public bool Trim(int pid)
        {
            Trimmed.Add(pid);
            if (Fails.Contains(pid)) return false;
            foreach (ProcInfo p in Procs)
                if (p.Pid == pid)
                {
                    if (Lag) Pending += p.WorkingSet / (1024.0 * 1024) - Drop;
                    else Avail += p.WorkingSet / (1024.0 * 1024) - Drop;
                }
            return true;
        }
    }

    static FakeMem RamFake(double avail)
    {
        FakeMem m = new FakeMem { Avail = avail };
        m.Procs.Add(Pi(1, "a.exe", 800));
        m.Procs.Add(Pi(2, "b.exe", 600));
        m.Procs.Add(Pi(3, "c.exe", 400));
        return m;
    }

    static string RamRun(FakeMem m, int targetMb, bool toTarget, params string[] exclude)
    {
        RamResult r = RamTrim.Run(m, exclude, targetMb, toTarget);
        return string.Join(",", m.Trimmed.ConvertAll<string>(delegate(int i) { return i.ToString(); }).ToArray()) +
               "|" + r.Count + "|" + Math.Round(r.FreedMb) + "|" + Math.Round(r.AvailAfterMb) + "|" + r.Reached;
    }

    static void RamTrimCases()
    {
        Is("ram bosaltici: hedefe varinca durur, kalan surecler dokunulmaz", "1|1|800|3000|True", RamRun(RamFake(2200), 3000, true));
        Is("ram bosaltici: hedefe varana kadar buyukten kucuge", "1,2|2|1400|3600|True", RamRun(RamFake(2200), 3500, true));
        Is("ram bosaltici: elle bosaltma hedefe bakmadan hepsini bosaltir", "1,2,3|3|1800|4000|True", RamRun(RamFake(2200), 3000, false));
        Is("ram bosaltici: acilamayan surec sayilmaz ama siradaki denenir", "1,2|1|600|2800|False", RamRun(Fail(RamFake(2200), 1), 9000, false, "c.exe"));
        Is("ram bosaltici: liste bitti hedef gecilmediyse hedefe ulasilmadi", "1,2,3|3|1800|4000|False", RamRun(RamFake(2200), 9000, true));
        Is("ram bosaltici: dokunulmayan listedeki surece Trim gitmez", "1,3|2|1200|3400|True", RamRun(RamFake(2200), 3000, false, "B"));
        FakeMem fg = RamFake(2200);
        fg.Foreground = 1;
        Is("ram bosaltici: on pencereye Trim gitmez", "2,3|2|1000|3200|True", RamRun(fg, 3000, false));
        FakeMem drop = RamFake(2200);
        drop.Drop = 900;   // bos RAM baska bir sey yuzunden dustu
        Is("ram bosaltici: acilan bellek eksi cikmaz", "1,2,3|3|0|1300|False", RamRun(drop, 3000, false));
        Is("ram bosaltici: bos RAM zaten hedefteyse hic Trim yok", "|0|0|3500|True", RamRun(RamFake(3500), 3000, true));
        FakeMem lag = RamFake(2200);
        lag.Lag = true;
        Is("ram bosaltici: bos RAM gec yukselse de hedefe varinca durur (tahmin calisma kumesinden)", "1|1|800|3000|True", RamRun(lag, 3000, true));
        Is("ram bosaltici: son olcum bekleyisten sonra (gecikmeli bellekte acilan dogru okunur)", "1", "" + lag.Settles);
        FakeMem none = RamFake(3500);
        RamRun(none, 3000, true);
        Is("ram bosaltici: hic surec bosaltilmadiysa beklenmez", "0", "" + none.Settles);
    }

    static FakeMem Fail(FakeMem m, int pid) { m.Fails.Add(pid); return m; }

    static void RamGbCases()
    {
        Is("ram: MB -> GB (bir ondalik)", "2.5/3.0/0.5/7.5", RamText.ToGb(2560).ToString("F1", System.Globalization.CultureInfo.InvariantCulture) + "/" +
            RamText.ToGb(3072).ToString("F1", System.Globalization.CultureInfo.InvariantCulture) + "/" + RamText.ToGb(512).ToString("F1", System.Globalization.CultureInfo.InvariantCulture) + "/" +
            RamText.ToGb(7680).ToString("F1", System.Globalization.CultureInfo.InvariantCulture));
        Is("ram: GB -> MB (1 GB = 1024 MB)", "2560/3072/102/512", RamText.ToMb(2.5m) + "/" + RamText.ToMb(3.0m) + "/" + RamText.ToMb(0.1m) + "/" + RamText.ToMb(0.5m));
        Is("ram: kayitli esik GB'a cevrilip donunce ayni", "2560/3072/512/7680", RamText.ToMb(RamText.ToGb(2560)) + "/" + RamText.ToMb(RamText.ToGb(3072)) + "/" +
            RamText.ToMb(RamText.ToGb(512)) + "/" + RamText.ToMb(RamText.ToGb(7680)));
        Is("ram: hedef baslangictan en az 0,5 GB yuksek olmali", "True/False/True/False/True",
            RamText.Valid(2.5m, 3.0m) + "/" + RamText.Valid(2.5m, 2.9m) + "/" + RamText.Valid(2.6m, 3.1m) + "/" + RamText.Valid(3.0m, 3.0m) + "/" + RamText.Valid(0.5m, 8.0m));
        Is("ram: dogru ciftte MB farki 512'den az olmaz", "True", "" + (RamText.ToMb(3.1m) - RamText.ToMb(2.6m) >= RamGuard.GapMb && RamText.ToMb(1.7m) - RamText.ToMb(1.2m) >= RamGuard.GapMb));
    }

    static string RamRow(RamCardText t) { return t.Title + " | " + t.Note + " | " + (t.Badge ?? "-"); }

    static void RamTextCases()
    {
        UiLang old = Lang.Current;
        try
        {
            RamResult done = new RamResult { At = new DateTime(2026, 1, 1, 14, 2, 0), FreedMb = 1434, AvailAfterMb = 3900, Count = 12, Reached = true };
            RamResult miss = new RamResult { At = new DateTime(2026, 1, 1, 14, 2, 0), FreedMb = 300, AvailAfterMb = 2700, Count = 4, Reached = false };
            Lang.Current = UiLang.Tr;
            Is("ram yazi: ozet satiri", "2,5 GB altında, 3,0 GB'a kadar · ", RamText.Summary(2560, 3072));
            Is("ram yazi: henuz bosaltmadi", "Henüz boşaltmadı | Boş RAM 2,5 GB'ın altına inmedi. | -", RamRow(RamText.Row(false, true, 0, 2560, 3072, null, 0)));
            Is("ram yazi: son bosaltma", "Son boşaltma 14:02 | 1,4 GB açıldı · 12 program · bugün 3 kez | -", RamRow(RamText.Row(false, true, 0, 2560, 3072, done, 3)));
            Is("ram yazi: hedefe ulasilmadi", "Son boşaltma 14:02 | 0,3 GB açıldı · 2,6 GB boş | hedefe ulaşmadı", RamRow(RamText.Row(false, true, 0, 2560, 3072, miss, 1)));
            Is("ram yazi: bosaltiyor (hedefli)", "Boşaltıyor… | Boş RAM 2,3 GB → hedef 3,0 GB | -", RamRow(RamText.Row(true, true, 2355, 2560, 3072, done, 3)));
            Is("ram yazi: bosaltiyor (elle, hepsi)", "Boşaltıyor… | Hepsi boşaltılıyor | -", RamRow(RamText.Row(true, false, 2355, 2560, 3072, done, 3)));
            Lang.Current = UiLang.En;
            Is("ram yazi: ozet satiri (en)", "Below 2.5 GB, up to 3.0 GB · ", RamText.Summary(2560, 3072));
            Is("ram yazi: henuz bosaltmadi (en)", "Nothing trimmed yet | Free RAM hasn't dropped below 2.5 GB. | -", RamRow(RamText.Row(false, true, 0, 2560, 3072, null, 0)));
            Is("ram yazi: son bosaltma (en)", "Last trim 14:02 | 1.4 GB freed · 12 apps · 3 times today | -", RamRow(RamText.Row(false, true, 0, 2560, 3072, done, 3)));
            Is("ram yazi: bugun bir kez (en)", "Last trim 14:02 | 1.4 GB freed · 12 apps · once today | -", RamRow(RamText.Row(false, true, 0, 2560, 3072, done, 1)));
            Is("ram yazi: hedefe ulasilmadi (en)", "Last trim 14:02 | 0.3 GB freed · 2.6 GB free | target not reached", RamRow(RamText.Row(false, true, 0, 2560, 3072, miss, 1)));
            Is("ram yazi: bosaltiyor (en)", "Trimming… | Free RAM 2.3 GB → target 3.0 GB | -", RamRow(RamText.Row(true, true, 2355, 2560, 3072, done, 3)));
        }
        finally { Lang.Current = old; }
    }

    static void RefreshRateTable()
    {
        Func<int, bool, bool, bool, int> ms = RefreshRate.TickMs;
        Is("yenileme secimi 1, 2, 5 sn", "1000,2000,5000", ms(0, true, true, false) + "," + ms(1, true, true, false) + "," + ms(2, true, true, false));
        Is("pilde ve pencere kapaliyken en az 5 sn", "5000,5000", ms(0, false, false, false) + "," + ms(1, false, false, false));
        Is("pencere gorunurse pilde secilen hiz", "1000", "" + ms(0, true, false, false));
        Is("prizde pencere kapaliyken secilen hiz", "2000", "" + ms(1, false, true, false));
        Is("ekran karti guc dongusu calisirken secilen hiz", "1000", "" + ms(0, false, false, true));
        Is("aralik disi secim kirpilir", "1000,5000", ms(-1, true, true, false) + "," + ms(7, true, true, false));
    }

    // Tik sayaci saniyeyle ilerler: hiz degisince fan 2 sn'de, durum 10 sn'de bir kalir
    static void RefreshCounters()
    {
        Is("1 sn'de fan iki tikte bir", "False,True,False,True", Marks(1, 2, 4));
        Is("5 sn'de fan her tikte", "True,True,True,True", Marks(5, 2, 4));
        Is("5 sn'de durum iki tikte bir", "False,True,False,True", Marks(5, 10, 4));
    }

    static string Marks(int step, int period, int ticks)
    {
        List<string> got = new List<string>();
        for (int i = 0, t = 0; i < ticks; i++, t += step) got.Add("" + RefreshRate.Crossed(t, t + step, period));
        return string.Join(",", got.ToArray());
    }

    static void PowerRetryKeepsCurrentCap()
    {
        GpuLimiter g = FakeLimiter();
        g.Apply(GpuLimiter.ModePower, 60, 3105);
        g.Step(80, 2400, 3105);       // 1800 yazildi
        writeResult = 999;
        g.Step(80, 1800, 3105);       // daha asagisi yazilamadi
        writeResult = 0;
        g.Step(58, 1800, 3105);       // olu bant: eldeki tavan yeniden yazilir, eski istek degil
        Sequence("guc modunda yeniden deneme eldeki tavani yazar", "0,1800,1350,1800");
    }

    static void FailedWriteKeepsPolling()
    {
        GpuLimiter g = FakeLimiter();
        g.Apply(GpuLimiter.ModeNone, 0, 3105);
        Check("sinirsiz ve hatasizken kart izlenmez", !g.NeedsPolling, "NeedsPolling acik");
        writeResult = 999;
        g.Apply(GpuLimiter.ModeNone, 0, 3105);
        Check("basarisiz yazmadan sonra kart izlenir", g.NeedsPolling, "NeedsPolling kapali");
        writeResult = 0;
        g.Apply(GpuLimiter.ModePower, 50, 3105);
        Check("guc modunda kart izlenir", g.NeedsPolling, "NeedsPolling kapali");
    }

    static void GpuErrorTexts()
    {
        Is("hata yazisi: deneniyor", "sürücü yanıt vermedi, yeniden deneniyor", GpuLimiter.ErrorText(999, true));
        Is("hata yazisi: vazgecildi", "bilgisayarı yeniden başlatın · hata 999", GpuLimiter.ErrorText(999, false));
        Is("hata yazisi: yetki", "yönetici yetkisi yok", GpuLimiter.ErrorText(4, true));
        Is("hata yazisi: desteklenmiyor", "sürücü bu kartta desteklemiyor", GpuLimiter.ErrorText(3, false));
    }

    static void PowerModeWritesOnlyWhenCapChanges()
    {
        GpuLimiter g = FakeLimiter();
        g.Apply(GpuLimiter.ModePower, 60, 3105);   // once eski kilit kaldirilir
        g.Step(80, 2400, 3105);                    // asim -> 1800
        g.Step(58, 1800, 3105);                    // olu bant -> yazma yok
        g.Step(-1, 1800, 3105);                    // guc bilinmiyor -> yazma yok
        g.Step(40, 1800, 3105);                    // altinda -> 1845
        Sequence("guc modu yalnizca tavan degisince yazar", "0,1800,1845");
        Same("uygulanan tavan izlenir", 1845, g.CapMhz);
    }

    static void PowerTargetRaiseReleasesCap()
    {
        GpuLimiter g = FakeLimiter();
        g.Apply(GpuLimiter.ModePower, 60, 3105);
        g.Step(80, 2400, 3105);                    // 1800
        g.Apply(GpuLimiter.ModePower, 50, 3105);   // hedef dusunce tavan korunur
        g.Apply(GpuLimiter.ModePower, 80, 3105);   // hedef yukselince tavan birakilir (45'er cikmak yavas)
        Sequence("hedef yukselince kilit birakilir, dusunce korunur", "0,1800,0");
    }

    static void FailedWriteKeepsOldCap()
    {
        GpuLimiter g = FakeLimiter();
        g.Apply(GpuLimiter.ModePower, 60, 3105);
        writeResult = 4;                           // yetki yok
        g.Step(80, 2400, 3105);
        Same("yazma basarisizsa tavan eski kalir", 0, g.CapMhz);
        Same("hata kodu saklanir", 4, g.Error);
        writeResult = 0;
        g.Step(80, 2400, 3105);
        Same("sonraki saniyede yeniden denenir", 1800, g.CapMhz);
        Same("basarili yazma hatayi siler", 0, g.Error);
    }

    // ---- profil ve ayar bicimi (gercek settings.ini'ye dokunulmaz) ----

    static string Side(CpuSide c) { return c.CapMhz + "," + c.Boost + "," + c.Percent; }

    static string Fields(Profile p)
    {
        return p == null ? "null"
            : p.Name + "/" + Side(p.Ac) + "/" + Side(p.Dc) + "/" + p.GpuMode + "/" + p.GpuValue;
    }

    static void Is(string name, string expected, string actual)
    {
        Check(name, expected == actual, "beklenen " + expected + ", gelen " + actual);
    }

    static void OldProfileLinesSkipped()
    {
        Is("eski bicim satir atlanir (3, 4, 6 parca)", "null null null",
            Fields(Profile.Parse("A|3600|0")) + " " + Fields(Profile.Parse("A|0|2|80")) + " " + Fields(Profile.Parse("A|0|2|100|1|60")));
    }

    // Yazmalari "tavan/boost/yuzde/ac|dc" diye kaydeden sahte yazici
    static string Written(CpuSide ac, CpuSide dc, string failOn = null)
    {
        List<string> log = new List<string>();
        string error = CpuRules.Write(ac, dc, delegate(int cap, int boost, int pct, bool toAc, bool toDc)
        {
            string line = cap + "/" + boost + "/" + pct + "/" + (toAc ? "ac" : "") + (toDc ? "dc" : "");
            log.Add(line);
            return line == failOn ? "olmadi" : null;
        });
        return string.Join(" ; ", log.ToArray()) + (error == null ? "" : " ! " + error);
    }

    static string Spread(CpuSide v, CpuWhen when)
    {
        CpuSide ac, dc;
        CpuRules.Spread(v, when, out ac, out dc);
        return Written(ac, dc);
    }

    static void CpuBatteryOnlyFreesAc()
    {
        Is("yalniz pilde: sarj tarafi sinirsiza yazilir", "0/1/100/ac ; 2800/0/90/dc",
            Spread(new CpuSide(2800, 0, 90), CpuWhen.BatteryOnly));
        Is("yalniz pilde: bilinmeyen turbo'ya dokunulmaz", "0/-1/100/ac ; 2800/-1/100/dc",
            Spread(new CpuSide(2800), CpuWhen.BatteryOnly));
    }

    static void CpuAcOnlyFreesDc()
    {
        Is("yalniz prizde: pil tarafi sinirsiza yazilir, Agresif korunur", "2800/2/100/ac ; 0/2/100/dc",
            Spread(new CpuSide(2800, 2, 100), CpuWhen.AcOnly));
    }

    static void CpuAlwaysWritesOnce()
    {
        Is("her zaman: iki tarafa tek yazma", "2800/0/100/acdc", Spread(new CpuSide(2800, 0, 100), CpuWhen.Always));
    }

    static void CpuSplitOffEqualizes()
    {
        CpuSide ac = new CpuSide(3600, 1, 100), dc = new CpuSide(2800, 0, 100);
        Is("ayri mod kapaninca pildeyken pil degeri iki tarafa", "2800/0/100/acdc",
            Spread(CpuRules.Merge(ac, dc, false), CpuWhen.Always));
        Is("ayri mod kapaninca sarjdayken sarj degeri iki tarafa", "3600/1/100/acdc",
            Spread(CpuRules.Merge(ac, dc, true), CpuWhen.Always));
    }

    static void CpuWriteSkipsAndStops()
    {
        Is("bos taraf yazilmaz", "2800/0/100/dc", Written(null, new CpuSide(2800, 0, 100)));
        Is("ilk yazma hata verirse ikinci denenmez", "1/0/100/ac ! olmadi",
            Written(new CpuSide(1, 0, 100), new CpuSide(2, 0, 100), "1/0/100/ac"));
    }

    static void CpuShowsSide()
    {
        Is("ayri modda sekme, degilse Ne zaman, her zaman ise o anki kaynak", "True False False True True False",
            CpuRules.ShowsAc(true, true, CpuWhen.BatteryOnly, false) + " " + CpuRules.ShowsAc(true, false, CpuWhen.AcOnly, true) + " " +
            CpuRules.ShowsAc(false, true, CpuWhen.BatteryOnly, true) + " " + CpuRules.ShowsAc(false, false, CpuWhen.AcOnly, false) + " " +
            CpuRules.ShowsAc(false, false, CpuWhen.Always, true) + " " + CpuRules.ShowsAc(false, true, CpuWhen.Always, false));
    }

    static void CpuProfileTargets()
    {
        Profile p = new Profile { Name = "P", Ac = new CpuSide(3600, 1, 100), Dc = new CpuSide(2800, 0, 100) };
        CpuSide ac, dc;
        CpuRules.ProfileTargets(p, true, CpuWhen.BatteryOnly, out ac, out dc);
        Is("ayri modda profilin iki tarafi yazilir", "3600,1,100 2800,0,100", Side(ac) + " " + Side(dc));
        CpuRules.ProfileTargets(new Profile { Cpu = new CpuSide(2800, 0, 100) }, false, CpuWhen.BatteryOnly, out ac, out dc);
        Is("ayri mod kapaliyken profil Ne zaman'a gore dagilir", "0,1,100 2800,0,100", Side(ac) + " " + Side(dc));
        Check("iki tarafi farkli profil taninir", p.TwoSided && !new Profile { Cpu = new CpuSide(2800) }.TwoSided &&
            new Profile { Ac = new CpuSide(0, 1, 100), Dc = new CpuSide(0, 0, 100) }.TwoSided, "yanlis");
    }

    static void CpuFitsActual()
    {
        CpuSide want = new CpuSide(2800, 0, 90);
        Check("plan ayni ise uyar", CpuRules.Fits(want, new CpuSide(2800, 0, 90)), "uymadi");
        Check("tavan, turbo, yuzde farkliysa uymaz", !CpuRules.Fits(want, new CpuSide(2900, 0, 90)) &&
            !CpuRules.Fits(want, new CpuSide(2800, 1, 90)) && !CpuRules.Fits(want, new CpuSide(2800, 0, 100)), "uydu");
        Check("turbo bilinmiyorsa ya da profil dokunmuyorsa uyar", CpuRules.Fits(want, new CpuSide(2800, -1, 90)) &&
            CpuRules.Fits(new CpuSide(2800, -1, 90), new CpuSide(2800, 2, 90)), "uymadi");
    }

    static void CpuSliderMaxIsUnlimited()
    {
        Is("kaydirici en sagda sinirsiz", "0 3600 5900",
            CpuRules.CapFor(60, 60, 100) + " " + CpuRules.CapFor(36, 60, 100) + " " + CpuRules.CapFor(59, 60, 100));
    }

    static void CpuSavedValues()
    {
        Is("okunamayan deger profile uydurma yazilmaz", "0,-1,100", Side(new CpuSide(-1, -1, -1).Saved()));
    }

    static void CpuNotesText()
    {
        Is("diger taraf notu", "Şu an şarjda. Diğer taraf: pilde 2,80 GHz, Turbo kapalı.",
            CpuRules.SideNote(true, true, new CpuSide(2800, 0, 100)));
        Is("diger taraf notu: sinirsiz ve yuzde", "Şu an pilde. Diğer taraf: şarjda sınırsız, %80, Turbo açık.",
            CpuRules.SideNote(false, false, new CpuSide(0, 2, 80)));
        Is("turbo notu taban hizi yazar", "Kapalı: taban hız 3,8 GHz aşılmaz. Daha serin ve sessiz.", CpuRules.BoostNote(0, 3800));
        Is("turbo notu: Agresif", "Agresif: ilk fırsatta en yükseğe çıkar. Daha hızlı, daha sıcak.", CpuRules.BoostNote(2, 3800));
    }

    static void CpuSettingsRoundTrip()
    {
        Settings s = new Settings();
        s.When = CpuWhen.AcOnly;
        s.CpuSplit = true;
        Settings r = Settings.Parse(s.ToLines());
        Is("Ne zaman ve ayri mod kaydet-oku sonrasi ayni", "AcOnly True", r.When + " " + r.CpuSplit);
        r = Settings.Parse(new string[] { "LastProfile=Oyun" });
        Is("yeni ayarlar yoksa Her zaman ve ayri mod kapali", "Always False", r.When + " " + r.CpuSplit);
        Is("bozuk Ne zaman degeri kirpilir", "AcOnly", "" + Settings.Parse(new string[] { "CpuWhen=9" }).When);
    }

    static void SummaryTwoSides()
    {
        Is("ozet: iki taraf ayni", "CPU 2,4 GHz", new Profile { Cpu = new CpuSide(2400), GpuMode = 0 }.Summary());
        Is("ozet: yalniz pilde sinir", "CPU pilde 2,8 GHz",
            new Profile { Ac = new CpuSide(0, 1, 100), Dc = new CpuSide(2800, 0, 100) }.Summary());
        Is("ozet: yalniz sarjda sinir", "CPU şarjda 3,6 GHz · GPU 50 W",
            new Profile { Ac = new CpuSide(3600), Dc = new CpuSide(), GpuMode = 1, GpuValue = 50 }.Summary());
        Is("ozet: iki taraf farkli", "CPU şarjda 3,6 GHz, pilde 2,8 GHz",
            new Profile { Ac = new CpuSide(3600), Dc = new CpuSide(2800) }.Summary());
    }

    static void ProfileSummary()
    {
        Is("ozet: yalniz CPU", "CPU 2,4 GHz", new Profile { Cpu = new CpuSide(2400), GpuMode = 0 }.Summary());
        Is("ozet: CPU ve yuzde", "CPU 2,4 GHz · %80", new Profile { Cpu = new CpuSide(2400, -1, 80), GpuMode = 0 }.Summary());
        Is("ozet: GPU guc", "GPU 50 W", new Profile { GpuMode = 1, GpuValue = 50 }.Summary());
        Is("ozet: GPU frekans", "GPU 1,8 GHz", new Profile { GpuMode = 2, GpuValue = 1800 }.Summary());
        Is("ozet: CPU ve GPU birlesir", "CPU 2,4 GHz · GPU 50 W", new Profile { Cpu = new CpuSide(2400), GpuMode = 1, GpuValue = 50 }.Summary());
        Is("ozet: hic sinir yok bos", "", new Profile { Cpu = new CpuSide(0, 0, 100), GpuMode = 0 }.Summary());
        Is("ozet: okunamayan yuzde yazilmaz", "", new Profile { Cpu = new CpuSide(-1, -1, -1), GpuMode = 0 }.Summary());
    }

    static void ProfileSubText()
    {
        Profile capped = new Profile { Cpu = new CpuSide(2400), GpuMode = 1, GpuValue = 50 };
        Is("alt satir: sinirli profilde ozet", capped.Summary(), ProfileText.Sub(capped));
        Is("alt satir: sinirsiz profilde sinir yok", "sınır yok", ProfileText.Sub(new Profile { Cpu = new CpuSide(0, 2, 100), GpuMode = 0 }));
    }

    static void ProfileListWidth()
    {
        Is("liste eni: kisa adda kutu eni", "213", "" + ProfileText.ListWidth(150, 213, 2000));
        Is("liste eni: uzun adda satir + 26", "326", "" + ProfileText.ListWidth(300, 213, 2000));
        Is("liste eni: en cok 380", "380", "" + ProfileText.ListWidth(500, 213, 2000));
        Is("liste eni: ekranin sag kenarini asmaz", "300", "" + ProfileText.ListWidth(500, 213, 300));
        Is("liste eni: yer darsa kutudan daralmaz", "213", "" + ProfileText.ListWidth(500, 213, 100));
    }

    static void UserTamDropped()
    {
        Settings s = new Settings();
        s.Custom.Add(new Profile { Name = Profile.FullName.ToLower() });
        s.Custom.Add(new Profile { Name = "Oyun" });
        s.Custom.Add(new Profile { Name = "SESSİZ" });
        Settings.DropReserved(s);
        Is("kullanici Full ve Sessiz profili atilir", "Oyun", s.Custom.Count == 1 ? s.Custom[0].Name : "adet " + s.Custom.Count);
        Settings d = new Settings();
        d.BaseDeleted = true;
        d.Custom.Add(new Profile { Name = "Sessiz" });
        Settings.DropReserved(d);
        Is("Sessiz silinmisse ayni adli kullanici profili kalir", "1", d.Custom.Count.ToString());
    }

    static void BaseDeletedRoundTrip()
    {
        Settings s = new Settings();
        s.BaseDeleted = true;
        Is("silinen Sessiz kaydet-oku sonrasi ayni", "True", Settings.Parse(s.ToLines()).BaseDeleted.ToString());
        Is("silinmemis Sessiz kaydet-oku sonrasi ayni", "False", Settings.Parse(new Settings().ToLines()).BaseDeleted.ToString());
    }

    // Sag tik menusu cizilirken coker miydi: ShortcutKeyDisplayString null olan (Ac, Cikis) ve dolu olan ogeler
    static void TrayMenuPaints()
    {
        bool ok = true; string err = "";
        try
        {
            ContextMenuStrip m = new ContextMenuStrip();
            m.Renderer = new ThemeRenderer();
            m.Items.Add("Aç");
            ToolStripMenuItem p = new ToolStripMenuItem("Oyun");
            p.ShortcutKeyDisplayString = "GPU 50 W";
            m.Items.Add(p);
            ToolStripMenuItem q = new ToolStripMenuItem("Tam");
            q.ShortcutKeyDisplayString = "";
            m.Items.Add(q);
            m.Items.Add("Çıkış");
            // gercekten cizdirmek icin ekran disinda ac; cizim hatasi Application.ThreadException'a duser
            ThreadExceptionEventHandler h = delegate(object o, ThreadExceptionEventArgs ea) { ok = false; err = ea.Exception.GetType().Name; };
            Application.ThreadException += h;
            m.Show(new Point(-4000, -4000));
            m.Refresh();
            Application.DoEvents();
            m.Close();
            Application.ThreadException -= h;
        }
        catch (Exception ex) { ok = false; err = ex.GetType().Name + " " + ex.Message; }
        Check("tepsi menusu cizilir (ozet yazisi bos ya da null olan ogelerle)", ok, err);
    }

    static void ThemedNumberClamps()
    {
        ThemedNumber n = new ThemedNumber();
        n.Minimum = 10;
        n.Maximum = 100;
        n.Value = 500;
        Is("sayi kutusu: ustten kirpilir", "100", n.Value.ToString());
        n.Value = 3;
        Is("sayi kutusu: alttan kirpilir", "10", n.Value.ToString());
    }

    static void ThemedNumberDecimals()
    {
        UiLang old = Lang.Current;
        try
        {
            Lang.Current = UiLang.Tr;
            ThemedNumber n = new ThemedNumber();
            n.Decimals = 1;
            n.Increment = 0.1m;
            n.Minimum = 0.5m;
            n.Maximum = 7.5m;
            n.Value = 2.5m;
            Is("ondalikli sayi kutusu: yazi virgullu", "2,5", n.EditText);
            n.Step(1);
            Is("ondalikli sayi kutusu: ok 0,1 adim", "2,6", n.EditText);
            n.Step(-1); n.Step(-1);
            Is("ondalikli sayi kutusu: asagi ok", "2,4", n.EditText);
            n.Value = 9;
            Is("ondalikli sayi kutusu: ustten kirpilir", "7,5", n.EditText);
            n.Value = 0.1m;
            Is("ondalikli sayi kutusu: alttan kirpilir", "0,5", n.EditText);
            n.Value = 2.46m;
            Is("ondalikli sayi kutusu: bir ondaliga yuvarlanir", "2,5/2.5", n.EditText + "/" + n.Value.ToString(System.Globalization.CultureInfo.InvariantCulture));
            Lang.Current = UiLang.En;
            n.Value = 3.1m;
            Is("ondalikli sayi kutusu: English'te nokta", "3.1", n.EditText);
            ThemedNumber whole = new ThemedNumber();
            whole.Value = 50;
            whole.Step(1);
            Is("tamsayi sayi kutusu eskisi gibi", "51", whole.EditText);
        }
        finally { Lang.Current = old; }
    }

    static void ThemedNumberChangeEvent()
    {
        ThemedNumber n = new ThemedNumber();
        n.Minimum = 10;
        n.Maximum = 100;
        n.Value = 50;
        int fired = 0;
        n.ValueChanged += delegate { fired++; };
        n.Value = 60;
        n.Value = 60;
        n.Value = 5;
        Is("sayi kutusu: yalniz gercek degisimde olay", "2", fired.ToString());
    }

    [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "SendMessage")]
    static extern IntPtr Send(IntPtr h, int msg, IntPtr w, IntPtr l);

    // Windows yalniz kendi kucuk topuz alanini yeniler; bizim topuz daha buyuk, kismi boyama iz birakir.
    // Pencere saydam acilir: boyama gercek, ekranda gorunmez.
    static void SliderRepaintsWhole()
    {
        using (Form f = new Form { Opacity = 0, ShowInTaskbar = false, ClientSize = new Size(400, 100) })
        {
            ThemedSlider s = new ThemedSlider { Width = 350, Height = 32, Maximum = 100, Value = 20 };
            f.Controls.Add(s);
            f.Show();
            s.Refresh();
            s.Painted = Rectangle.Empty;
            Send(s.Handle, 0x0405, (IntPtr)1, (IntPtr)80);   // TBM_SETPOS: olay tetiklemeden topuz tasinir
            s.Update();
            Is("kaydirici: kismi yenilemede de tamami cizilir", s.ClientRectangle.ToString(), s.Painted.ToString());
            s.Painted = Rectangle.Empty;
            s.Value = 40;
            s.Update();
            Is("kaydirici: deger atanınca tamami cizilir", s.ClientRectangle.ToString(), s.Painted.ToString());
        }
    }

    static void SignatureLinkUrl()
    {
        Is("imza baglantisi GitHub sayfasi", "https://github.com/Antagonist1", Signature.Url);
    }

    static void TrayTipProfile()
    {
        Is("simge yazisi: profil ve sicakliklar", "Oyun · GPU 50 W\nCPU 58 °C · GPU 71 °C", TrayTip.Build("Oyun", false, "GPU 50 W", 58.4, 71));
    }

    static void TrayTipFree()
    {
        Is("simge yazisi: sinir yok, sicaklik yok", "Tam · sınır yok", TrayTip.Build("Tam", false, "", double.NaN, -1));
        Is("simge yazisi: yalniz CPU sicakligi", "Tam · sınır yok\nCPU 58 °C", TrayTip.Build("Tam", false, "", 58.0, -1));
    }

    static void TrayTipNoProfile()
    {
        string tip = TrayTip.Build(null, false, "CPU 3,2 GHz · GPU 60 W", 63, 72);
        Is("simge yazisi: profil yoksa 'Profil yok'", "Profil yok · CPU 3,2 GHz · GPU 60 W\nCPU 63 °C · GPU 72 °C", tip);
        Check("simge yazisi 63 harfi asmaz", tip.Length <= 63, "uzunluk " + tip.Length);
        Is("simge yazisi: profil yokken 'degisti' yazilmaz", "Profil yok · sınır yok", TrayTip.Build(null, true, "", double.NaN, -1));
    }

    static void TrayTipEdited()
    {
        Is("simge yazisi: degismis profil adin yaninda 'degisti' der", "Oyun · değişti · GPU 60 W\nCPU 58 °C · GPU 71 °C",
            TrayTip.Build("Oyun", true, "GPU 60 W", 58.4, 71));
        string name24 = new string('A', 24);
        string tip = TrayTip.Build(name24, true, "CPU 3,2 GHz · GPU 60 W", 63, 72);
        Is("simge yazisi: degisti ile 63'u asinca ikinci satir atilir", name24 + " · değişti · CPU 3,2 GHz · GPU 60 W", tip);
        string longTip = TrayTip.Build(new string('A', 70), true, "GPU 50 W", 58, 71);
        Check("simge yazisi: degismis cok uzun ad 63'e kesilir", longTip.Length == 63 && longTip.EndsWith("…") && !longTip.Contains("\n"),
            "uzunluk " + longTip.Length + " " + longTip);
    }

    static void TrayTipLongName()
    {
        string tip = TrayTip.Build(new string('A', 70), false, "GPU 50 W", 58, 71);
        Check("simge yazisi: cok uzun ad 63'e kesilir", tip.Length == 63 && tip.EndsWith("…") && !tip.Contains("\n"), "uzunluk " + tip.Length + " " + tip);
    }

    static void ProfileStateOf()
    {
        Profile p = new Profile { Name = "Oyun" };
        Is("profil durumu: uyuyorsa etkin", "Active", ProfileState.Of(p, true).ToString());
        Is("profil durumu: uymuyorsa degisti", "Edited", ProfileState.Of(p, false).ToString());
        Is("profil durumu: profil yoksa yok (uysa da)", "None", ProfileState.Of(null, true).ToString());
        Is("profil durumu: profil yoksa yok (uymasa da)", "None", ProfileState.Of(null, false).ToString());
        Is("rozet sozu: degisti", "değişti", BadgeText.Edited);
    }

    static void ProfileSubEdited()
    {
        Profile saved = new Profile { Cpu = new CpuSide(2400, 0, 100), GpuMode = -1 };
        Profile live = new Profile { Cpu = new CpuSide(3200, 0, 100), GpuMode = -1 };
        Is("alt satir: degismemisse kayitli ozet", "CPU 2,4 GHz", ProfileText.Sub(saved, live, false));
        Is("alt satir: degismisse canli ozet", "CPU 3,2 GHz", ProfileText.Sub(saved, live, true));
        Is("alt satir: canli sinirsizsa 'sinir yok'", "sınır yok",
            ProfileText.Sub(saved, new Profile { Cpu = new CpuSide(0, 2, 100), GpuMode = 0 }, true));
        Is("alt satir: canli yoksa kayitli ozet", "CPU 2,4 GHz", ProfileText.Sub(saved, null, true));
    }

    static void StartupChoose()
    {
        Is("acilis: son profil var, degismemis -> uygula", "ApplyLast", Startup.Choose(true, false, true).ToString());
        Is("acilis: son profil var, Sessiz yok -> yine son profil", "ApplyLast", Startup.Choose(true, false, false).ToString());
        Is("acilis: degismis ayar korunur", "Keep", Startup.Choose(true, true, true).ToString());
        Is("acilis: profilsiz degismis ayar korunur", "Keep", Startup.Choose(false, true, true).ToString());
        Is("acilis: profil yok, Sessiz de yok, degismis -> korunur", "Keep", Startup.Choose(false, true, false).ToString());
        Is("acilis: eski dosya (son profil bos) -> Sessiz", "ApplyBase", Startup.Choose(false, false, true).ToString());
        Is("acilis: hicbiri yok -> bir sey uygulanmaz", "Nothing", Startup.Choose(false, false, false).ToString());
    }

    static void ProfileNameChecks()
    {
        List<Profile> custom = new List<Profile> { new Profile { Name = "Oyun" }, new Profile { Name = "ISIK" } };
        Is("profil adi: bos ad", "Empty", ProfileNames.Check("  ", false, custom).ToString());
        Is("profil adi: | ve = silinir, bos kalirsa bos", "Empty", ProfileNames.Check("|=", false, custom).ToString());
        Is("profil adi: yeni ad serbest", "Free", ProfileNames.Check("Film", false, custom).ToString());
        Is("profil adi: var olan ad (buyuk-kucuk fark etmez)", "Exists", ProfileNames.Check("oyun", false, custom).ToString());
        Is("profil adi: Turkce I ve i ayni sayilir", "Exists", ProfileNames.Check("ısık", false, custom).ToString());
        Is("profil adi: Full Speed hazir profile ait", "Reserved", ProfileNames.Check("full speed", false, custom).ToString());
        Is("profil adi: Sessiz varken var olan ad", "Exists", ProfileNames.Check("Sessiz", false, custom).ToString());
        Is("profil adi: Sessiz silinmisse serbest", "Free", ProfileNames.Check("Sessiz", true, custom).ToString());
        Is("profil adi: temiz ad", "Oyun 2", ProfileNames.Clean(" Oyun|2= "));
    }

    static void SettingsProfileEditedRoundTrip()
    {
        Settings s = new Settings();
        s.ProfileEdited = true;
        List<string> lines = s.ToLines();
        Check("ayar dosyasi: degismis ayar satiri yazilir", lines.Contains("ProfileEdited=1"), string.Join(";", lines.ToArray()));
        Check("ayar dosyasi: degismis ayar geri okunur", Settings.Parse(lines).ProfileEdited, "okunmadi");
        s.ProfileEdited = false;
        Check("ayar dosyasi: degismemis ayar 0 yazilir ve 0 okunur",
            s.ToLines().Contains("ProfileEdited=0") && !Settings.Parse(s.ToLines()).ProfileEdited, string.Join(";", s.ToLines().ToArray()));
    }

    static void SettingsProfileEditedMissingIsFalse()
    {
        Check("eski ayar dosyasinda degismis ayar yok sayilir", !Settings.Parse(new string[] { "LastProfile=Oyun", "GpuMode=1" }).ProfileEdited, "True");
        Check("bozuk deger degismis sayilmaz", !Settings.Parse(new string[] { "ProfileEdited=evet" }).ProfileEdited, "True");
    }

    static void SummaryUnknownGpu()
    {
        Is("ozet: ekran karti bilinmiyorsa GPU gecmez", "CPU 3,8 GHz", new Profile { Cpu = new CpuSide(3800), GpuMode = -1 }.Summary());
    }

    static void NewProfileLineReadsGpu()
    {
        Is("profil satiri iki tarafi ve guc hedefini okur", "Oyun/3600,1,100/2800,0,90/1/60",
            Fields(Profile.Parse("Oyun|3600|1|100|2800|0|90|1|60")));
        Is("profil satiri frekans tavanini okur", "Film/2000,0,99/2000,0,99/2/1500",
            Fields(Profile.Parse("Film|2000|0|99|2000|0|99|2|1500")));
    }

    static void BadProfileLinesHandled()
    {
        Is("adsiz satir atlanir", "null", Fields(Profile.Parse("|0|2|100|0|2|100|-1|0")));
        Is("8 parcali satir atlanir", "null", Fields(Profile.Parse("P|0|2|100|0|2|100|-1")));
        Is("bilinmeyen gpu modu: bilinmeyen kalir", "P/0,2,100/0,2,100/-1/0", Fields(Profile.Parse("P|0|2|100|0|2|100|9|60")));
        Is("sinir disi degerler kirpilir", "P/0,-1,10/0,-1,100/-1/0", Fields(Profile.Parse("P|-5|7|3|x|-4|200|-1|0")));
    }

    static void LastPagesSurviveSaveAndLoad()
    {
        Settings s = new Settings();
        s.LastPageWide = 2;
        s.LastPageTall = 0;
        Settings r = Settings.Parse(s.ToLines());
        Is("son sayfalar kaydet-oku sonrasi ayni", "2/0", r.LastPageWide + "/" + r.LastPageTall);
    }

    static void ThemeModeChoice()
    {
        Is("tema otomatik: Windows koyuysa koyu", "True", Theme.Resolve(0, true).ToString());
        Is("tema otomatik: Windows aciksa acik", "False", Theme.Resolve(0, false).ToString());
        Is("tema acik: Windows koyu olsa da acik", "False", Theme.Resolve(1, true).ToString());
        Is("tema koyu: Windows acik olsa da koyu", "True", Theme.Resolve(2, false).ToString());
        Settings s = new Settings();
        s.ThemeMode = 2;
        Is("tema secimi kaydet-oku sonrasi ayni", "2", Settings.Parse(s.ToLines()).ThemeMode.ToString());
        Is("tema secimi eski dosyada otomatik", "0", Settings.Parse(new string[] { "LastProfile=Oyun" }).ThemeMode.ToString());
        Is("tema secimi bozuk deger otomatik/kirpilir", "2", Settings.Parse(new string[] { "ThemeMode=9" }).ThemeMode.ToString());
    }

    static void LangResolveChoice()
    {
        Is("dil otomatik: Windows Turkce ise Turkce", "Tr", Lang.Resolve(0, true).ToString());
        Is("dil otomatik: Windows baska dilde ise English", "En", Lang.Resolve(0, false).ToString());
        Is("dil Turkce: Windows English olsa da Turkce", "Tr", Lang.Resolve(1, false).ToString());
        Is("dil English: Windows Turkce olsa da English", "En", Lang.Resolve(2, true).ToString());
        Is("dil bozuk secim: Otomatik gibi", "Tr/En", Lang.Resolve(9, true) + "/" + Lang.Resolve(-1, false));
    }

    static void LangTextAndCulture()
    {
        UiLang old = Lang.Current;
        try
        {
            Lang.Current = UiLang.Tr;
            Is("yazi Turkce dilinde Turkce", "Kaydet", Lang.T("Kaydet", "Save"));
            Is("sayi Turkce dilinde virgullu", "3,6", (3.6).ToString("0.0", Lang.Culture));
            Lang.Current = UiLang.En;
            Is("yazi English dilinde English", "Save", Lang.T("Kaydet", "Save"));
            Is("sayi English dilinde noktali", "3.6", (3.6).ToString("0.0", Lang.Culture));
        }
        finally { Lang.Current = old; }
    }

    // Ingilizce arayuz: ayni islevler English yazar; sayi bicimi noktali; simge yazisi yine 63'u gecmez.
    static void EnglishTexts()
    {
        UiLang old = Lang.Current;
        try
        {
            Lang.Current = UiLang.Tr;
            Is("GHz bicimi Turkce: virgullu", "3,6 GHz", Profile.Ghz1(3600));
            Lang.Current = UiLang.En;
            Is("GHz bicimi English: noktali", "3.6 GHz", Profile.Ghz1(3600));
            Is("GHz iki hane English: noktali", "2.50 GHz", SummaryText.Cpu(50, 2500, 10)[2].Replace(" · ", ""));
            Is("yuzde English: sonda", "80%", Lang.Pct(80));
            Is("rozet English: no limit / edited", "no limit/edited", BadgeText.NoLimit + "/" + BadgeText.Edited);
            Is("Gpu hata metni English", "no admin permission", GpuLimiter.ErrorText(4, false));
            string tip = TrayTip.Build(new string('A', 40), true, "CPU plugged in 2.4 GHz, on battery 1.8 GHz · GPU 50 W", 58, 71);
            Check("simge yazisi English: 63'u gecmez", tip.Length <= 63, "uzunluk " + tip.Length + " " + tip);
            Is("simge yazisi English: profil yok", "No profile · no limit", TrayTip.Build(null, false, "", double.NaN, -1));
            Is("profil ozeti English: sarj ve pil", "CPU plugged in 2.4 GHz, on battery 1.8 GHz",
                new Profile { Name = "X", Ac = new CpuSide(2400, 1, 100), Dc = new CpuSide(1800, 1, 100) }.Summary());
        }
        finally { Lang.Current = old; }
    }

    // Hazir Sessiz ekranda dile gore (Quiet); dosyadaki ad hep Sessiz; kullanici profili adini korur.
    static void QuietDisplayName()
    {
        UiLang old = Lang.Current;
        try
        {
            Profile quiet = new Profile { Name = Profile.QuietName, BuiltIn = true };
            Profile saved = new Profile { Name = Profile.QuietName };   // uzerine kaydedilmis: artik kullanici profili
            Profile full = new Profile { Name = Profile.FullName, BuiltIn = true, Locked = true };
            Lang.Current = UiLang.Tr;
            Is("gorunen ad Turkce: hazir Sessiz", "Sessiz", quiet.DisplayName);
            Lang.Current = UiLang.En;
            Is("gorunen ad English: hazir Sessiz", "Quiet", quiet.DisplayName);
            Is("gorunen ad English: listede de (ToString)", "Quiet", quiet.ToString());
            Is("gorunen ad English: dosya adi degismez", "Sessiz", quiet.Name);
            Is("gorunen ad English: kaydedilmis Sessiz oldugu gibi", "Sessiz", saved.DisplayName);
            Is("gorunen ad English: Full Speed ayni", "Full Speed", full.DisplayName);
            Is("profil adi English: Quiet hazir Sessiz'e ait", "Exists", ProfileNames.Check("quiet", false, new List<Profile>()).ToString());
            Is("profil adi English: Quiet Sessiz silinmisse serbest", "Free", ProfileNames.Check("Quiet", true, new List<Profile>()).ToString());
            Lang.Current = UiLang.Tr;
            Is("profil adi Turkce: Quiet de hazir Sessiz'e ait", "Exists", ProfileNames.Check("QUIET", false, new List<Profile>()).ToString());
        }
        finally { Lang.Current = old; }
    }

    // Dil satirinin aciklamasi: secim calisan dilden farkliysa yeniden ac; ayniysa Otomatik ya da elle
    static void LangNoteKinds()
    {
        Is("dil satiri: Turkce calisirken English secilince yeniden ac", "Restart", Lang.LangNote(2, true, UiLang.Tr).ToString());
        Is("dil satiri: English calisirken Turkce secilince yeniden ac", "Restart", Lang.LangNote(1, false, UiLang.En).ToString());
        Is("dil satiri: Otomatik Windows dilini izler, ayniysa Auto", "Auto", Lang.LangNote(0, true, UiLang.Tr).ToString());
        Is("dil satiri: Otomatik ama Windows dili degisince yeniden ac", "Restart", Lang.LangNote(0, false, UiLang.Tr).ToString());
        Is("dil satiri: elle secim calisanla ayniysa Manual", "Manual", Lang.LangNote(2, true, UiLang.En).ToString());
        UiLang old = Lang.Current;
        try
        {
            Lang.Current = UiLang.Tr;
            Is("dil satiri metni Turkce: Otomatik", "Otomatik: Windows dili (Türkçe).", Lang.LangNoteText(Lang.NoteKind.Auto, true));
            Is("dil satiri metni Turkce: elle", "Windows dilinden bağımsız.", Lang.LangNoteText(Lang.NoteKind.Manual, true));
            Lang.Current = UiLang.En;
            Is("dil satiri metni English: Otomatik", "Auto: Windows language (English).", Lang.LangNoteText(Lang.NoteKind.Auto, false));
            Is("dil satiri metni English: elle", "Ignores the Windows language.", Lang.LangNoteText(Lang.NoteKind.Manual, false));
        }
        finally { Lang.Current = old; }
    }

    // --restart: kilit beklenir ve gorev uzerinden yeniden yukseltilmez; ote bayraklar eskisi gibi
    static void CommandLineFlags()
    {
        CommandLine r = CommandLine.Parse(new string[] { "--restart" });
        Is("komut satiri --restart: kilit beklenir, gorev kullanilmaz", "True/False/False", r.Handoff + "/" + r.MayRunTask + "/" + r.Tray);
        CommandLine none = CommandLine.Parse(new string[0]);
        Is("komut satiri bos: kilit beklenmez, gorev kullanilabilir", "False/True", none.Handoff + "/" + none.MayRunTask);
        CommandLine task = CommandLine.Parse(new string[] { "--tray", "--elevated" });
        Is("komut satiri --elevated: kilit beklenir, gorev yok, tepside", "True/False/True", task.Handoff + "/" + task.MayRunTask + "/" + task.Tray);
        CommandLine fan = CommandLine.Parse(new string[] { "--enable-fan" });
        Is("komut satiri --enable-fan: kilit beklenir", "True/True", fan.Handoff + "/" + fan.EnableFan);
        Is("komut satiri --reset", "True/False", CommandLine.Parse(new string[] { "--reset" }).Reset + "/" + CommandLine.Parse(new string[] { "--tray" }).Reset);
    }

    static void LangSettingRoundTrip()
    {
        Settings s = new Settings();
        Is("dil ayari varsayilan Otomatik", "0", s.Language.ToString());
        s.Language = 2;
        Is("dil ayari kaydet-oku sonrasi ayni", "2", Settings.Parse(s.ToLines()).Language.ToString());
        Is("dil ayari eski dosyada Otomatik", "0", Settings.Parse(new string[] { "LastProfile=Oyun" }).Language.ToString());
        Is("dil ayari bozuk deger kirpilir", "2/0", Settings.Parse(new string[] { "Language=9" }).Language + "/" + Settings.Parse(new string[] { "Language=-3" }).Language);
    }

    static void LangKeptOnReset()
    {
        Settings r = Settings.ResetKeeping(new Settings { Language = 2 });
        Is("sifirlamada dil korunur", "2", r.Language.ToString());
    }

    static void OldSettingsFileLastPageDefaults()
    {
        Settings r = Settings.Parse(new string[] { "LastProfile=Oyun", "GpuMode=1" });
        Is("eski ayar dosyasinda son sayfalar 0 ve 1", "0/1", r.LastPageWide + "/" + r.LastPageTall);
    }

    static void SettingsSurviveSaveAndLoad()
    {
        Settings s = new Settings();
        s.LastProfile = "Oyun";
        s.PeakMhz = 5000;
        s.When = CpuWhen.BatteryOnly;
        s.FanEnabled = true;
        s.ProfileOrder.Add("Oyun");
        s.ProfileOrder.Add("Eski");
        s.TaskExePath = "C:\\x\\pcCeiling.exe";
        s.GpuMode = 1;
        s.GpuWatt = 60;
        s.GpuMhz = 1500;
        s.Custom.Add(new Profile { Name = "Eski", Cpu = new CpuSide(3600, 0, 100), GpuMode = -1 });
        s.Custom.Add(new Profile { Name = "Oyun", Ac = new CpuSide(0, 2, 100), Dc = new CpuSide(2800, 0, 90), GpuMode = 1, GpuValue = 60 });
        s.Custom.Add(new Profile { Name = "Serbest", Cpu = new CpuSide(0, 2, 100), GpuMode = 0 });

        List<string> lines = s.ToLines();
        Settings r = Settings.Parse(lines);

        Is("genel ayarlar kaydet-oku sonrasi ayni", "Oyun/5000/BatteryOnly/True/Oyun,Eski/C:\\x\\pcCeiling.exe",
            r.LastProfile + "/" + r.PeakMhz + "/" + r.When + "/" + r.FanEnabled + "/" +
            string.Join(",", r.ProfileOrder.ToArray()) + "/" + r.TaskExePath);
        Is("ekran karti secimi kaydet-oku sonrasi ayni", "1/60/1500", r.GpuMode + "/" + r.GpuWatt + "/" + r.GpuMhz);
        List<string> p = new List<string>();
        foreach (Profile q in r.Custom) p.Add(Fields(q));
        Is("profiller kaydet-oku sonrasi ayni",
            "Eski/3600,0,100/3600,0,100/-1/0;Oyun/0,2,100/2800,0,90/1/60;Serbest/0,2,100/0,2,100/0/0", string.Join(";", p.ToArray()));
    }

    static string NewKeys(Settings s)
    {
        return s.HeatGuard + "/" + s.HeatCpu + "/" + s.HeatGpu + "/" + s.HeatProfile + "/" + s.Refresh + "/" +
               s.UpdateCheck + "/" + s.UpdateLast;
    }

    static void NewSettingsDefaults()
    {
        Is("yeni anahtarlar eski dosyada varsayilan", "False/90/85//0/True/",
            NewKeys(Settings.Parse(new string[] { "LastProfile=Oyun", "GpuMode=1" })));
    }

    static void NewSettingsClamp()
    {
        Is("sicaklik siniri ve yenileme ust degeri kirpilir", "False/105/105//2/True/",
            NewKeys(Settings.Parse(new string[] { "HeatCpu=500", "HeatGpu=106", "Refresh=9" })));
        Is("sicaklik siniri ve yenileme alt degeri kirpilir", "False/60/60//0/True/",
            NewKeys(Settings.Parse(new string[] { "HeatCpu=0", "HeatGpu=59", "Refresh=-3" })));
        Is("bozuk deger varsayilana doner", "False/90/85//0/True/",
            NewKeys(Settings.Parse(new string[] { "HeatCpu=x", "HeatGpu=", "Refresh=abc", "HeatGuard=evet" })));
    }

    static void NewSettingsRoundTrip()
    {
        Settings s = new Settings();
        s.HeatGuard = true;
        s.HeatCpu = 95;
        s.HeatGpu = 70;
        s.HeatProfile = "Sessiz";
        s.Refresh = 2;
        s.UpdateCheck = false;
        s.UpdateLast = "2026-12-04";
        Is("yeni anahtarlar kaydet-oku sonrasi ayni", "True/95/70/Sessiz/2/False/2026-12-04",
            NewKeys(Settings.Parse(s.ToLines())));
    }

    static void UpdateResultRoundTrip()
    {
        Settings s = new Settings();
        Is("guncelleme sonucu eski dosyada bos", "////", s.UpdateState + "/" + s.UpdateVersion + "/" + s.UpdateUrl + "/" + s.UpdateAt + "/" + s.UpdateNotified);
        s.UpdateState = "Newer";
        s.UpdateVersion = "1.0.1";
        s.UpdateUrl = "https://github.com/Antagonist1/pcCeiling/releases/tag/v1.0.1";
        s.UpdateAt = "2026-12-15 18:30";
        s.UpdateNotified = "1.0.1";
        Settings r = Settings.Parse(s.ToLines());
        Is("guncelleme sonucu kaydet-oku sonrasi ayni", "Newer/1.0.1/https://github.com/Antagonist1/pcCeiling/releases/tag/v1.0.1/2026-12-15 18:30/1.0.1",
            r.UpdateState + "/" + r.UpdateVersion + "/" + r.UpdateUrl + "/" + r.UpdateAt + "/" + r.UpdateNotified);
    }

    static string RamKeys(Settings s)
    {
        return s.RamGuard + "/" + s.RamStartMb + "/" + s.RamTargetMb + "/" + string.Join(",", s.RamExclude.ToArray());
    }

    static void RamSettingsDefaults()
    {
        Is("ram ayarlari eski dosyada varsayilan (kapali, 2,5 -> 3 GB, bos liste)", "False/2560/3072/",
            RamKeys(Settings.Parse(new string[] { "LastProfile=Oyun", "GpuMode=1" })));
    }

    static void RamSettingsClamp()
    {
        Is("ram esikleri alt sinira kirpilir", "True/512/1024/",
            RamKeys(Settings.Parse(new string[] { "RamGuard=1", "RamStartMb=10", "RamTargetMb=20" })));
        Is("ram esikleri ust sinira kirpilir", "False/7680/8192/",
            RamKeys(Settings.Parse(new string[] { "RamStartMb=99999", "RamTargetMb=99999" })));
        Is("ram bozuk deger varsayilana doner", "False/2560/3072/",
            RamKeys(Settings.Parse(new string[] { "RamGuard=evet", "RamStartMb=x", "RamTargetMb=" })));
    }

    static void RamSettingsTargetAboveStart()
    {
        Is("ram hedefi baslangictan en az 512 MB yuksek: hedef yukselir", "False/4096/4608/",
            RamKeys(Settings.Parse(new string[] { "RamStartMb=4096", "RamTargetMb=4096" })));
        Is("ram hedefi baslangictan dusukse hedef yukselir", "False/3000/3512/",
            RamKeys(Settings.Parse(new string[] { "RamStartMb=3000", "RamTargetMb=2000" })));
        Is("ram satir sirasi fark etmez (hedef once, baslangic sonra)", "False/3000/3512/",
            RamKeys(Settings.Parse(new string[] { "RamTargetMb=2000", "RamStartMb=3000" })));
        Is("ram yeterli aralikta hedef degismez", "False/2000/2512/",
            RamKeys(Settings.Parse(new string[] { "RamStartMb=2000", "RamTargetMb=2512" })));
    }

    static void RamSettingsList()
    {
        Is("ram listesi tekrarsiz ve bossuz okunur (buyuk/kucuk harf ve .exe farki sayilmaz)", "False/2560/3072/Vodka.exe,RustDesk.exe",
            RamKeys(Settings.Parse(new string[] { "RamExclude=Vodka.exe||vodka|RustDesk.exe|VODKA.EXE| " })));
    }

    static void RamSettingsRoundTrip()
    {
        Settings s = new Settings { RamGuard = true, RamStartMb = 2048, RamTargetMb = 4096 };
        s.RamExclude.Add("vodka.exe");
        s.RamExclude.Add("rustdesk.exe");
        Is("ram ayarlari kaydet-oku sonrasi ayni", "True/2048/4096/vodka.exe,rustdesk.exe", RamKeys(Settings.Parse(s.ToLines())));
    }

    static void RamSettingsResetToDefaults()
    {
        Settings old = new Settings { RamGuard = true, RamStartMb = 2048, RamTargetMb = 4096 };
        old.RamExclude.Add("vodka.exe");
        Is("varsayilanlara donunce ram ayarlari da ilk haline doner", "False/2560/3072/", RamKeys(Settings.ResetKeeping(old)));
    }

    static void ProfileGpuMatching()
    {
        Profile keep = new Profile { GpuMode = -1 };
        Profile free = new Profile { GpuMode = 0 };
        Profile power = new Profile { GpuMode = 1, GpuValue = 60 };
        Profile clock = new Profile { GpuMode = 2, GpuValue = 1500 };
        Check("dokunmayan profil her ayarla uyusur", keep.GpuMatches(1, 60, 0) && keep.GpuMatches(0, 0, 0), "uyusmadi");
        Check("serbest profil yalniz sinirsizla uyusur", free.GpuMatches(0, 60, 1500) && !free.GpuMatches(1, 0, 0), "yanlis");
        Check("guc profili ayni watt ister",
            power.GpuMatches(1, 60, 900) && !power.GpuMatches(1, 65, 0) && !power.GpuMatches(2, 60, 60), "yanlis");
        Check("frekans profili ayni MHz ister",
            clock.GpuMatches(2, 60, 1500) && !clock.GpuMatches(2, 0, 1515) && !clock.GpuMatches(0, 0, 1500), "yanlis");
    }

    // ---- ortak parcalar: sicaklik rengi, rozet ----

    static void TempColorThreshold()
    {
        Check("79,9 derece normal yazi rengi", Theme.ForTemp(79.9) == Theme.Text, "");
        Check("80 derece dikkat rengi", Theme.ForTemp(80) == Theme.Warn, "");
    }

    static void BadgeFitsText()
    {
        string bad = "";
        using (Font f = new Font("Segoe UI", 11.5f, FontStyle.Regular, GraphicsUnit.Pixel))
            foreach (System.Reflection.FieldInfo fi in typeof(BadgeText).GetFields())
            {
                int w = Badge.Measure((string)fi.GetRawConstantValue(), f).Width;
                if (w <= 0 || w >= 200) bad += " " + fi.Name + "=" + w;
            }
        Check("rozet yazilari 200 pikselden dar", bad.Length == 0, bad);
    }

    // ---- Hiz siniri "Su an" karti ----

    static NowState Now()
    {
        return new NowState { capAc = 3600, capDc = 3600, gpuPresent = true, gpuMode = GpuLimiter.ModePower,
                              gpuTargetW = 60, gpuNowW = 60, gameLimited = true, fanText = "3200 RPM" };
    }

    static NowRow Find(List<NowRow> rows, string title)
    {
        foreach (NowRow r in rows) if (r.Title == title) return r;
        return null;
    }

    static void NowRowsNoGpu()
    {
        NowState s = Now();
        s.gpuPresent = false;
        List<NowRow> rows = MainForm.NowRows(s);
        Check("NowRowsNoGpu: ekran karti yoksa 3 satir, Ekran karti satiri yok",
            rows.Count == 3 && Find(rows, "Ekran kartı") == null, rows.Count + " satir");
        Check("NowRowsNoGpu: ekran kartiyla 4 satir", MainForm.NowRows(Now()).Count == 4, "" + MainForm.NowRows(Now()).Count);
    }

    static void NowRowsCapSame()
    {
        NowRow r = Find(MainForm.NowRows(Now()), "Prizde");
        Check("NowRowsCapSame: tavan 3,60 GHz ve Pilde ayni", r.Value == "3,60 GHz" && r.Sub == "Pilde aynı" && r.Kind == null,
            r.Value + " / " + r.Sub);
        NowState s = Now();
        s.capAc = 0; s.capDc = 0;
        r = Find(MainForm.NowRows(s), "Prizde");
        Check("NowRowsCapSame: tavan yoksa Neutral sinir yok rozeti", r.Kind == BadgeKind.Neutral && r.Value == BadgeText.NoLimit,
            r.Value + " " + r.Kind);
    }

    static void NowRowsCapDiffers()
    {
        NowState s = Now();
        s.capDc = 2000;
        NowRow r = Find(MainForm.NowRows(s), "Prizde");
        Check("NowRowsCapDiffers: pil tavani farkliysa yan bilgide yazilir", r.Sub == "Pilde 2,00 GHz", r.Sub);
    }

    static void NowRowsTarget()
    {
        NowState s = Now();
        s.gpuNowW = 62;
        NowRow r = Find(MainForm.NowRows(s), "Ekran kartı");
        Check("NowRowsTarget: 62 W hedefte (Ok)", r.Kind == BadgeKind.Ok && r.Value == "60 W " + BadgeText.OnTarget && r.Sub == "şu an 62 W",
            r.Kind + " " + r.Value + " / " + r.Sub);
        s.gpuNowW = 70;
        r = Find(MainForm.NowRows(s), "Ekran kartı");
        Check("NowRowsTarget: 70 W hedefin ustunde (Warn)", r.Kind == BadgeKind.Warn && r.Value == BadgeText.OverTarget, r.Kind + " " + r.Value);
        s.gpuNowW = 40;
        r = Find(MainForm.NowRows(s), "Ekran kartı");
        Check("NowRowsTarget: 40 W hedefin altinda (Ok)", r.Kind == BadgeKind.Ok && r.Value == BadgeText.UnderTarget, r.Kind + " " + r.Value);
        s.gpuNowW = double.NaN;
        r = Find(MainForm.NowRows(s), "Ekran kartı");
        Check("NowRowsTarget: guc okunamazsa okunamadi yazar, W degil", r.Sub == "şu an okunamadı", r.Sub);
        s.gpuNowW = 60;
        s.gpuMode = GpuLimiter.ModeNone;
        r = Find(MainForm.NowRows(s), "Ekran kartı");
        Check("NowRowsTarget: sinir yoksa Neutral sinir yok", r.Kind == BadgeKind.Neutral && r.Value == BadgeText.NoLimit, r.Kind + " " + r.Value);
        s.gpuMode = GpuLimiter.ModeClock;
        s.gpuCapMhz = 1500;
        r = Find(MainForm.NowRows(s), "Ekran kartı");
        Check("NowRowsTarget: frekans modunda MHz tavan yazar", r.Kind == null && r.Value == "1500 MHz tavan", r.Value);
    }

    static void NowRowsGame()
    {
        NowState s = Now();
        NowRow r = Find(MainForm.NowRows(s), "Oyunlarda");
        Check("NowRowsGame: Oyun Modu kapaliysa sinir gecerli (Ok)", r.Kind == BadgeKind.Ok && r.Value == BadgeText.GameLimited,
            r.Kind + " " + r.Value);
        s.gameLimited = false;
        r = Find(MainForm.NowRows(s), "Oyunlarda");
        Check("NowRowsGame: Oyun Modu aciksa yok sayiliyor (Warn)", r.Kind == BadgeKind.Warn && r.Value == BadgeText.GameIgnored,
            r.Kind + " " + r.Value);
        s.fanText = null;
        r = Find(MainForm.NowRows(s), "Fan");
        Check("NowRowsGame: fan okunamazsa Neutral okunamadi", r.Kind == BadgeKind.Neutral && r.Value == BadgeText.Unreadable,
            r.Kind + " " + r.Value);
    }

    // ---- iki duzen: kart tablolari ----

    static string Box(Rectangle r) { return r.X + "," + r.Y + " " + r.Width + "x" + r.Height; }

    // Tabloda bos yuva kalmadi; PageGrid.Arrange'in bos yuva kurali yapma tabloyla sinanir
    static void GridEmptySlotHidesCard()
    {
        using (Panel page = new Panel())
        {
            page.CreateControl();
            Panel a = new Panel(), b = new Panel();
            page.Controls.Add(a); page.Controls.Add(b);
            PageGrid.Arrange(page, new Control[] { a, b }, new Rectangle[] { new Rectangle(0, 0, 10, 10), Rectangle.Empty });
            Check("bos yuvadaki kart gizli", a.Visible && !b.Visible, a.Visible + " " + b.Visible);
        }
    }

    static string Boxes(Rectangle[] r)
    {
        return string.Join(" | ", Array.ConvertAll(r, Box));
    }

    // Sistem izleyici: tasarimdaki yuva tablosu (serit, islemci, ekran karti, fps, depolama, ag, liste)
    static void MonitorSlotsMatchDesign()
    {
        Is("izleyici yuvalari genis",
           "12,12 1110x72 | 12,92 362x452 | 386,92 362x452 | 760,494 362x194 | 760,92 362x193 | 760,293 362x193 | 12,552 736x136",
           Boxes(PageGrid.Slots(PageKind.Monitor, LayoutMode.Wide)));
        Is("izleyici yuvalari uzun",
           "12,12 736x188 | 12,208 362x514 | 386,208 362x514 | 12,730 736x223 | 12,961 362x223 | 386,961 362x223 | 12,1192 736x136",
           Boxes(PageGrid.Slots(PageKind.Monitor, LayoutMode.Tall)));
    }

    // Ayarlar: yuva sirasi [baslangic, gorunum, davranis, sicaklik, profiller, hakkinda]
    static void SettingsSlotsMatchDesign()
    {
        Is("ayarlar yuvalari genis",
           "12,12 362x240 | 12,260 362x240 | 386,12 362x304 | 386,324 362x304 | 760,12 362x304 | 760,324 362x240 | 12,508 362x176",
           Boxes(PageGrid.Slots(PageKind.Settings, LayoutMode.Wide)));
        Is("ayarlar yuvalari uzun",
           "12,12 362x240 | 12,572 362x240 | 12,260 362x304 | 386,12 362x304 | 386,324 362x304 | 386,636 362x240 | 12,820 362x176",
           Boxes(PageGrid.Slots(PageKind.Settings, LayoutMode.Tall)));
    }

    // ---- izleyicinin alt kartlari: saf yazilar (MonitorText) ----

    static string Row(NowRow r) { return r.Value + " " + (r.Kind.HasValue ? r.Kind.ToString() : "Plain"); }

    static string Groups(List<int[]> groups)
    {
        List<string> parts = new List<string>();
        foreach (int[] g in groups) parts.Add(string.Join(",", Array.ConvertAll(g, x => x.ToString())));
        return string.Join(" ", parts.ToArray());
    }

    static void MonitorCpuTexts()
    {
        Is("kisa islemci adi", "AMD Ryzen 7 7840HS", MonitorText.ShortCpuName("AMD Ryzen 7 7840HS w/ Radeon 780M Graphics  "));
        Is("ek yoksa ad ayni", "Intel(R) Core(TM) i7-12700H", MonitorText.ShortCpuName("Intel(R) Core(TM) i7-12700H"));
        Is("tavan rozeti", "tavan 3,6 GHz Neutral", Row(MonitorText.CpuBadge(3600, false)));
        Is("tavan yok", BadgeText.NoLimit + " Neutral", Row(MonitorText.CpuBadge(0, false)));
        Is("tavan okunamadi", BadgeText.Unreadable + " Neutral", Row(MonitorText.CpuBadge(3600, true)));
        Is("cubuk olcegi tavan", "3600", MonitorText.BarScaleMhz(3600, 5100, 3800).ToString());
        Is("cubuk olcegi tavansiz", "5100", MonitorText.BarScaleMhz(0, 5100, 3800).ToString());
        Is("cubuk olcegi ilk an", "3800", MonitorText.BarScaleMhz(0, 0, 3800).ToString());
    }

    static void MonitorCoreGroups()
    {
        List<int> ids = new List<int>(); for (int i = 0; i < 16; i++) ids.Add(i);
        Is("16 is parcacigi 8 cekirdek", "0,1 2,3 4,5 6,7 8,9 10,11 12,13 14,15", Groups(MonitorText.CoreGroups(ids, 2)));
        Is("SMT yok", "0 1 2 3", Groups(MonitorText.CoreGroups(new List<int> { 0, 1, 2, 3 }, 1)));
        Is("ikinci islemci grubu (64+)", "0,1 2,3", Groups(MonitorText.CoreGroups(new List<int> { 0, 1, 64, 65 }, 2)));
        ids.Clear(); for (int i = 0; i < 24; i++) ids.Add(i);
        Is("en cok 8 kutu", "8", MonitorText.CoreGroups(ids, 2).Count.ToString());
        Is("perCore 0 tek tek", "0 1", Groups(MonitorText.CoreGroups(new List<int> { 0, 1 }, 0)));
    }

    static void MonitorGpuTexts()
    {
        Is("guc hedefli", "48 W|/ 50 W hedef", string.Join("|", MonitorText.GpuPower(48.2, 50, 120)));
        Is("guc hedefsiz", "16 W|/ 120 W en çok", string.Join("|", MonitorText.GpuPower(16, 0, 120)));
        Is("guc okunamadi", "—|", string.Join("|", MonitorText.GpuPower(-1, 50, 120)));
        Is("sinir da hedef de yok", "16 W|", string.Join("|", MonitorText.GpuPower(16, 0, -1)));
        Is("pcie", "PCIe 4 ×8", MonitorText.Pcie(4, 8));
        Is("pcie okunamadi", "—", MonitorText.Pcie(0, 0));
        Is("yuzde", "%0", MonitorText.Percent(0));
        Is("yuzde okunamadi", "—", MonitorText.Percent(-1));
        NowState s = new NowState { gpuPresent = true, gpuMode = GpuLimiter.ModePower, gpuTargetW = 50, gpuNowW = 48 };
        Is("gpu rozeti Su an ile ayni", "50 W " + BadgeText.OnTarget + " Ok", Row(NowText.GpuBadge(s)));
        s.gpuNowW = 70;
        Is("gpu rozeti ustunde", BadgeText.OverTarget + " Warn", Row(NowText.GpuBadge(s)));
    }

    static void MonitorFpsTexts()
    {
        Is("fps yok", "—|oyun yok||", string.Join("|", MonitorText.Fps(new FpsSample())));
        FpsSample f = new FpsSample { Process = "Valheim", FrameMs = 16.66, WorstMs = 24.1 };
        Is("fps var", "16,7 ms|Valheim|en kötü kare|24,1 ms", string.Join("|", MonitorText.Fps(f)));
        Is("kare suresi olculemedi", "—|Valheim||", string.Join("|", MonitorText.Fps(new FpsSample { Process = "Valheim" })));
        long q = 1000;   // 1 tik = 1 ms
        List<long> st = new List<long> { 0, 16, 33, 60, 76 };
        Is("en kotu kare", "27", FrameCounter.WorstMs(st, 0, q).ToString());
        Is("yalniz son pencere", "16", FrameCounter.WorstMs(st, 60, q).ToString());
        Is("tek kare", "0", FrameCounter.WorstMs(new List<long> { 5 }, 0, q).ToString());
    }

    static string FanText(FanRead state, int[] rpm, int index)
    {
        bool strong;
        string[] t;
        try { t = MonitorText.Fan(state, rpm, index, out strong); }
        catch (IndexOutOfRangeException) { return "dizi disi"; }   // cokme degil, kirmizi test
        return t == null ? "yok" : string.Join("|", t) + (strong ? " koyu" : " soluk");
    }

    static void MonitorFanTexts()
    {
        int[] two = { 4100, 4500 };
        Is("fan arayuzu yoksa yazi yok", "yok", FanText(FanRead.Absent, null, 0));
        Is("fan yonetici modu kapali", "fan|kapalı soluk", FanText(FanRead.Off, null, 0));
        Is("fan okunamadi", "fan|" + BadgeText.Unreadable + " soluk", FanText(FanRead.Failed, null, 0));
        Is("fan dizisi yoksa yazi yok", "yok", FanText(FanRead.Ok, null, 0));
        Is("tek fanda ekran karti fani yok", "yok", FanText(FanRead.Ok, new int[] { 4100 }, MonitorText.GpuFanIndex));
        Is("fan duruyor", "fan|duruyor koyu", FanText(FanRead.Ok, new int[] { 0, 4500 }, 0));
        Is("islemci fani birinci", "fan|4100 RPM koyu", FanText(FanRead.Ok, two, MonitorText.CpuFanIndex));
        Is("ekran karti fani ikinci", "fan|4500 RPM koyu", FanText(FanRead.Ok, two, MonitorText.GpuFanIndex));
    }

    static void MonitorFanStates()
    {
        int[] two = { 4100, 4500 };
        Is("fan kapaliyken durum Off", "Off", MonitorText.FanState(false, null, false).ToString());
        Is("HP BIOS yoksa durum Absent", "Absent", MonitorText.FanState(true, null, true).ToString());
        Is("gecici hatada durum Failed", "Failed", MonitorText.FanState(true, null, false).ToString());
        Is("bos fan dizisi Failed", "Failed", MonitorText.FanState(true, new int[0], false).ToString());
        Is("okunan fanda durum Ok", "Ok", MonitorText.FanState(true, two, false).ToString());
    }

    // HP olmayan bilgisayarda WMI sinifi hic yoktur: sorgu bos donmez, hata firlatir
    static void MissingHpInterfaceIsAbsent()
    {
        HpFan.BiosClass = "hpqBIntM_olmayan_sinif";
        try
        {
            Check("HP WMI sinifi yoksa okuma bos doner", HpFan.Read() == null, "sayi dondu");
            Check("HP WMI sinifi yoksa arayuz yok sayilir", HpFan.Unavailable, "gecici hata sayildi");
        }
        finally { HpFan.BiosClass = "hpqBIntM"; }
    }

    // 80 px kutuda en uzun degerler kesilmez
    static void MiniTileTextFits()
    {
        using (Font f = new Font("Segoe UI", 9f))
        using (MiniTile t = new MiniTile())
        {
            t.Font = f;
            t.Width = 80;
            string bad = "";
            foreach (string[] v in new string[][] { new string[] { "bağlantı", "PCIe 5 ×16", "" }, new string[] { "bellek saati", "10501 MHz", "" },
                                                    new string[] { "kod çözücü", "%100", "" }, new string[] { "Çekirdek 8", "5,40", "GHz" } })
            {
                t.Title = v[0]; t.Value = v[1]; t.Unit = v[2];
                if (!t.TextFits()) bad += " " + v[0] + " " + v[1];
            }
            Check("kucuk kutuda en uzun degerler sigar", bad.Length == 0, bad);
            t.Value = "PCIe 5 ×16 ve fazlasi";
            Check("kucuk kutu sigmayani soyler", !t.TextFits(), "sigdi dedi");
        }
    }

    // Akis kartinda en uzun buyuk deger sagdaki iki satira binmez, satirlar kendi eninde kalir
    static void FlowCardTextsFit()
    {
        using (Font big = new Font("Segoe UI", 20f, FontStyle.Bold))
        using (Font small = new Font("Segoe UI", 9f))
        {
            int rightLeft = PageGrid.Width - 12 - MonitorPanel.RightWidth;
            string bad = "";
            foreach (string v in new string[] { "↓ " + Fmt.Bits(999.9e6), "%100 etkin" })
            {
                int w = TextRenderer.MeasureText(v, big).Width + 2;
                if (10 + w > rightLeft) bad += " " + v + "=" + w;
            }
            string aside = MonitorText.NetAside(999.9e6, 99.99 * 1024 * 1024 * 1024, 999 * 1024 * 1024.0) + "\n" +
                           MonitorText.DiskAside(9999.9 * 1024 * 1024, 9999.9 * 1024 * 1024);
            foreach (string line in aside.Split('\n'))
            {
                int w = TextRenderer.MeasureText(line, small).Width;
                if (w > MonitorPanel.RightWidth) bad += " '" + line + "'=" + w;
            }
            Check("akis karti yazilari sigar", bad.Length == 0, bad);
        }
    }

    static readonly PageKind[] AllPages = { PageKind.Limit, PageKind.Monitor, PageKind.Settings };
    static readonly LayoutMode[] AllModes = { LayoutMode.Wide, LayoutMode.Tall };

    static void GridSizes()
    {
        Is("duzen boylari", "1134x700 760x1340",
            PageGrid.SizeFor(LayoutMode.Wide).Width + "x" + PageGrid.SizeFor(LayoutMode.Wide).Height + " " +
            PageGrid.SizeFor(LayoutMode.Tall).Width + "x" + PageGrid.SizeFor(LayoutMode.Tall).Height);
    }

    static void GridSlotsInsideAndApart()
    {
        string bad = "";
        foreach (LayoutMode m in AllModes)
            foreach (PageKind p in AllPages)
            {
                Rectangle[] s = PageGrid.Slots(p, m);
                Rectangle page = new Rectangle(Point.Empty, PageGrid.SizeFor(m));
                for (int i = 0; i < s.Length; i++)
                {
                    if (s[i].IsEmpty) continue;
                    if (!page.Contains(s[i])) bad += " " + m + p + i + " disarida";
                    for (int j = i + 1; j < s.Length; j++)
                        if (!s[j].IsEmpty && s[i].IntersectsWith(s[j])) bad += " " + m + p + i + "-" + j + " cakisiyor";
                }
            }
        Check("yuvalar sayfanin icinde ve cakismaz", bad.Length == 0, bad);
    }

    static void GridSettingsRamSlot()
    {
        // RAM bekcisi karti (7. yuva) sayfanin altindan 12 px pay birakir
        string bad = "";
        foreach (LayoutMode m in AllModes)
        {
            Rectangle[] s = PageGrid.Slots(PageKind.Settings, m);
            if (s.Length != 7) bad += " " + m + " yuva sayisi=" + s.Length;
            else if (s[6].Bottom > PageGrid.SizeFor(m).Height - 12) bad += " " + m + " alt=" + s[6].Bottom;
        }
        Check("ayarlar 7. yuva (RAM bekcisi) sayfaya sigar", bad.Length == 0, bad);
    }

    static void GridColumnsAlign()
    {
        string bad = "";
        foreach (LayoutMode m in AllModes)
            foreach (PageKind p in AllPages)
                foreach (Rectangle r in PageGrid.Slots(p, m))
                {
                    if (r.IsEmpty) continue;
                    if (r.X != 12 && r.X != 386 && r.X != 760) bad += " " + m + p + " x=" + r.X;
                    if (r.Right != 374 && r.Right != 748 && r.Right != 1122) bad += " " + m + p + " sag=" + r.Right;
                }
        Check("kartlar uc sutun cizgisine oturur", bad.Length == 0, bad);
    }

    static void GridPagesFillHeight()
    {
        string bad = "";
        foreach (LayoutMode m in AllModes)
            foreach (PageKind p in new PageKind[] { PageKind.Limit, PageKind.Monitor })
            {
                int bottom = 0;
                foreach (Rectangle r in PageGrid.Slots(p, m)) bottom = Math.Max(bottom, r.Bottom);
                if (bottom != PageGrid.SizeFor(m).Height - 12) bad += " " + m + p + " alt=" + bottom;
            }
        Check("sayfa en alta kadar dolu (bos kose yok)", bad.Length == 0, bad);
    }

    static void ModeForScreens()
    {
        // Duzen yalniz genislige gore: boy sigmazsa Wide kaydirilir (kaydirma cubugu payi dahil), Tall'a dusmez
        Size frame = new Size(16, 109);
        int sb = SystemInformation.VerticalScrollBarWidth;
        List<string> got = new List<string>();
        foreach (int[] a in new int[][] { new int[] { 1920, 1040 }, new int[] { 1080, 1872 }, new int[] { 1366, 728 },
                                          new int[] { 1366, 768 }, new int[] { 1150, 809 }, new int[] { 1149, 900 },
                                          new int[] { 1150, 808 }, new int[] { 1150 + sb, 808 }, new int[] { 1149 + sb, 808 } })
            got.Add("" + PageGrid.ModeFor(new Rectangle(0, 0, a[0], a[1]), frame));
        Is("duzen ekrana gore", "Wide Tall Wide Wide Wide Tall Tall Wide Tall", string.Join(" ", got.ToArray()));
    }

    static void GridArrangeHidesEmpty()
    {
        foreach (LayoutMode m in AllModes)
            using (Panel page = new Panel())
            {
                page.Size = new Size(300, 300);
                page.CreateControl();
                Rectangle[] slots = PageGrid.Slots(PageKind.Monitor, m);
                Control[] cards = new Control[slots.Length];
                for (int i = 0; i < cards.Length; i++) { cards[i] = new Panel(); cards[i].Visible = false; page.Controls.Add(cards[i]); }
                PageGrid.Arrange(page, cards, slots);
                if (m == LayoutMode.Wide)
                    Check("Wide'da 7. kart gorunur", cards[6].Visible && cards[5].Visible, "");
                else
                    Is("Tall'da 7. kart gorunur ve yerinde", "True 12,1192 736x136", cards[6].Visible + " " + Box(cards[6].Bounds));
                // kaydirilmis sayfada konum ofsete gore
                page.AutoScroll = true;
                page.AutoScrollMinSize = new Size(0, 1340);
                page.AutoScrollPosition = new Point(0, 100);
                int offset = page.AutoScrollPosition.Y;
                PageGrid.Arrange(page, cards, slots);
                Is("kaydirilmis sayfada konum kaydirma kadar yukarida (" + m + ")", "-100 " + (slots[1].Y - 100),
                    offset + " " + cards[1].Top);
            }
    }

    // ---- gecmis grafigi: sabit olcek ve hedef cizgisi (guc grafigi) ----

    static void GraphGridThinsWhenShort()
    {
        Is("kisa grafikte olcek yazilari seyrelir", "1000 2000 2000 4000",
            GraphPanel.GridStep(6000, 354) + " " + GraphPanel.GridStep(6000, 42) + " " +
            GraphPanel.GridStep(8000, 354) + " " + GraphPanel.GridStep(8000, 42));
    }

    static void GraphScale()
    {
        Near("sabit olcek kullanilir", 120, Sparkline.ScaleMax(50, false, 120));
        Near("tepe sabit olcegin ustundeyse olcek buyur", 136.5, Sparkline.ScaleMax(130, false, 120));
        Near("sabit olcek otomatik olcekten once gelir", 120, Sparkline.ScaleMax(50, true, 120));
        Near("sabit yokken otomatik olcek tepenin ustu", 57.5, Sparkline.ScaleMax(50, true, 0));
        Check("otomatik olcek veri yokken sifir olmaz", Sparkline.ScaleMax(0, true, 0) > 0, "" + Sparkline.ScaleMax(0, true, 0));
        Near("sabit ve otomatik yokken olcek 100", 100, Sparkline.ScaleMax(50, false, 0));
    }

    static void Near(string name, double expected, double actual)
    {
        Check(name, Math.Abs(expected - actual) < 0.001, "beklenen " + expected + ", gelen " + actual);
    }

    // 200 x 120 grafik: cizim alani y = 2..118
    static Sparkline TestGraph()
    {
        Sparkline s = new Sparkline();
        s.SetBounds(0, 0, 200, 120);
        s.LineColor = Color.Magenta;
        s.BackColor = Color.White;
        return s;
    }

    // Verilen renge yakin pikseli olan en ust satir; yoksa -1
    static int TopRow(Sparkline s, Func<Color, bool> match)
    {
        using (Bitmap b = new Bitmap(s.Width, s.Height))
        {
            s.DrawToBitmap(b, new Rectangle(0, 0, s.Width, s.Height));
            for (int y = 0; y < b.Height; y++)
                for (int x = 0; x < b.Width; x++)
                    if (match(b.GetPixel(x, y))) return y;
        }
        return -1;
    }

    static bool IsLine(Color c) { return c.R > 200 && c.B > 200 && c.G < 90; }
    static bool IsTarget(Color c) { return c.R > 180 && c.G < 120 && c.B < 120; }

    static void GraphFixedScaleKeepsValuesAbove100()
    {
        using (Sparkline s = TestGraph())
        {
            s.FixedMax = 120;
            for (int i = 0; i < 40; i++) s.Add(110);   // gorunur uzunlukta duz cizgi
            int row = TopRow(s, IsLine);   // 110 / 120 -> y = 118 - 106 = 12; 100'de kirpilsaydi 21
            Check("sabit olcekte 100 ustu deger kirpilmaz", row >= 9 && row <= 14, "en ust satir " + row);
        }
    }

    static void GraphTargetLine()
    {
        using (Sparkline s = TestGraph())
        {
            Same("hedef yokken cizgi yok", -1, TopRow(s, IsTarget));
            s.FixedMax = 120;
            s.RefLine = 90;                 // y = 118 - 0.75 * 116 = 31
            int row = TopRow(s, IsTarget);
            Check("hedef cizgisi olcege gore yerinde, veri yokken de", row >= 29 && row <= 32, "satir " + row);
            s.RefLine = 150;                // HP siniri hedefin altina inerse
            Check("olcegi asan hedef cizgisi de gorunur", TopRow(s, IsTarget) >= 0, "cizilmedi");
        }
    }

    // Dar (362 px) kartta en uzun canli yazilar alt satira tasmaz (9 pt etiket, 338 x 18)
    static void LiveTextsFitTheirCards()
    {
        using (Font f = new Font("Segoe UI", 9f))
        {
            string text = MainForm.FreqText(3800, 5040, 3600);
            Size need = TextRenderer.MeasureText(text, f, new Size(338, 10000),
                TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl);
            Check("tavan varken frekans satiri tek satira sigar", need.Height <= 18 && need.Width <= 338,
                need + " <- " + text);
        }
    }

    // ---- ozet seridi metinleri (Sistem izleyici) ----

    static void SummaryFpsNoGame()
    {
        string[] t = SummaryText.Fps(null, 0, 0);
        Check("SummaryFpsNoGame: oyun yoksa deger 'oyun yok', alt yazi bos, 0 FPS yazilmaz",
            t[0] == "oyun yok" && t[1] == "", t[0] + " / " + t[1]);
    }

    static void SummaryFps()
    {
        string[] t = SummaryText.Fps("Cyberpunk", 143.6, 98);
        Check("SummaryFps: 143,6 FPS -> 144, alt yazi %1 dusuk 98", t[0] == "144" && t[1] == "%1 düşük 98", t[0] + " / " + t[1]);
    }

    static void SummaryCpu()
    {
        string[] t = SummaryText.Cpu(62.4, 3806, 23.6);
        Check("SummaryCpu: buyuk yazi kullanim, yaninda sicaklik ve GHz",
            t[0] == "%24" && t[1] == "62 °C" && t[2] == " · 3,81 GHz", string.Join("|", t));
        t = SummaryText.Cpu(double.NaN, 3806, 23.6);
        Check("SummaryCpuNoTemp: sicaklik yoksa yan yazida yalniz frekans", t[1] == "" && t[2] == "3,81 GHz", string.Join("|", t));
        t = SummaryText.Cpu(62, 0, double.NaN);
        Check("SummaryCpuUnknown: kullanim okunamazsa cizgi, frekans yoksa ayrac kalmaz",
            t[0] == "—" && t[1] == "62 °C" && t[2] == "", string.Join("|", t));
    }

    static void SummaryGpu()
    {
        string[] t = SummaryText.Gpu(true, 58, 1920, 47);
        Check("SummaryGpu: islemciyle ayni bicim", t[0] == "%47" && t[1] == "58 °C" && t[2] == " · 1,92 GHz", string.Join("|", t));
        t = SummaryText.Gpu(true, -1, -1, -1);
        Check("SummaryGpuUnknown: okunamayan deger cizgi, yan yazi bos", t[0] == "—" && t[1] == "" && t[2] == "", string.Join("|", t));
        t = SummaryText.Gpu(false, 58, 1920, 47);
        Check("SummaryGpuAbsent: kart yoksa 'yok'", t[0] == "yok" && t[1] == "" && t[2] == "", string.Join("|", t));
    }

    // Iki parcali yan yazi, tek parca yazilmis gibi gorunur (sicaklik ile "·" arasinda fazladan bosluk yok)
    static void SummarySideSpacing()
    {
        using (Font form = new Font("Segoe UI", 9f))
        using (StatBox two = new StatBox("x"))
        using (StatBox one = new StatBox("x"))
        using (Bitmap a = new Bitmap(232, 72))
        using (Bitmap b = new Bitmap(232, 72))
        {
            two.Font = one.Font = form;
            two.Size = one.Size = a.Size;
            two.Set("%38", " · 3,04 GHz", StatTone.Text, StatTone.Muted, "54 °C", StatTone.Muted);
            one.Set("%38", "54 °C · 3,04 GHz", StatTone.Text, StatTone.Muted);
            two.DrawToBitmap(a, new Rectangle(Point.Empty, a.Size));
            one.DrawToBitmap(b, new Rectangle(Point.Empty, b.Size));
            int differ = 0, ink = 0;
            for (int x = 0; x < a.Width; x++)
                for (int y = 0; y < a.Height; y++)
                {
                    if (a.GetPixel(x, y) != b.GetPixel(x, y)) differ++;
                    if (b.GetPixel(x, y) != b.GetPixel(2, 2)) ink++;
                }
            Check("SummarySideSpacing: iki parcali yan yazi tek parca gibi cizilir", ink > 100 && differ < 10,
                differ + " farkli nokta, " + ink + " yazi noktasi");
        }
    }

    static void SummaryMemComma()
    {
        using (SummaryStrip s = new SummaryStrip())
        {
            s.SetMem(96, 14.64, 15.31);
            Check("SummaryMemComma: bellek sayfanin geri kalani gibi virgullu", s.MemBox.Value == "%96" && s.MemBox.Sub == "14,6 / 15,3 GB",
                s.MemBox.Value + " " + s.MemBox.Sub);
        }
    }

    static void SummaryTempWarn()
    {
        using (SummaryStrip s = new SummaryStrip())
        {
            s.SetCpu(80, 3806, 100);
            StatBox b = s.CpuBox;
            Check("SummaryTempWarn: 80 derecede yalniz sicaklik parcasi sari, yuk %100 duz yazi",
                b.Value == "%100" && b.Tone == StatTone.Text && b.Lead == "80 °C" && b.LeadTone == StatTone.Warn && b.SubTone == StatTone.Muted,
                b.Value + " " + b.Tone + " / " + b.Lead + " " + b.LeadTone + " / " + b.SubTone);
            s.SetCpu(79, 3806, 100);
            Check("SummaryTempCool: 79 derecede sicaklik soluk", b.LeadTone == StatTone.Muted, "" + b.LeadTone);
            s.SetGpu(true, 83, 1920, 47);
            b = s.GpuBox;
            Check("SummaryTempWarnGpu: ekran karti ayni kural", b.Value == "%47" && b.Tone == StatTone.Text && b.LeadTone == StatTone.Warn,
                b.Value + " " + b.Tone + " / " + b.LeadTone);
            s.SetGpu(false, 0, 0, 0);
            Check("SummaryGpuAbsentBox: kart yoksa soluk 'yok', yan yazi yok", b.Value == "yok" && b.Tone == StatTone.Muted && b.Lead == "" && b.Sub == "",
                b.Value + " " + b.Tone + " / " + b.Lead + b.Sub);

            // Gercek pencerenin yazi tipi ve genis duzendeki serit boyu: dort kutu da en uzun degerleriyle kesilmez
            using (Font form = new Font("Segoe UI", 9f))
            {
                s.Font = form;
                s.Size = PageGrid.Slots(PageKind.Monitor, LayoutMode.Wide)[0].Size;
                s.Arrange(LayoutMode.Wide);
                s.SetFps("deneme", 999, 999);
                s.SetCpu(100, 5990, 100);
                s.SetGpu(true, 100, 2990, 100);
                s.SetMem(100, 63.9, 63.9);
                string bad = "";
                foreach (StatBox box in new StatBox[] { s.FpsBox, s.CpuBox, s.GpuBox, s.MemBox })
                    if (!box.TextFits()) bad += box.Value + " " + box.Lead + box.Sub + " (" + box.Width + " px); ";
                Check("SummaryFitsWide: genis duzende dort kutu da en uzun degerlerle sigar", bad == "", bad);
                s.Font = null;
            }

            s.CpuBox.Size = new Size(110, 72);
            Check("SummaryFitsNarrow: dar kutuda sigmadigi anlasilir", !s.CpuBox.TextFits(), "sigdi sanildi");
        }
    }

    // ---- iki parcali secici ----

    // Acilir listede fare gezince SelectedIndex kayar; kalin/mavi "secili" satir acilistaki secimde kalmali, yoksa gezilen her satir izli kalir
    static void ComboHoverKeepsChosenRow()
    {
        Check("acilir liste: acikken fare 3. satira gelse de secili satir acilistaki", ThemedCombo.ChosenRow(true, 1, 3) == 1, "gezilen satir secili sayildi");
        Check("acilir liste: acilista secim yoksa hicbir satir secili degil", ThemedCombo.ChosenRow(true, -1, 4) == -1, "gezilen satir secili sayildi");
        Check("acilir liste: kapaliyken secili satir SelectedIndex", ThemedCombo.ChosenRow(false, 1, 3) == 3, "kapali kutu yanlis satir");
    }

    // Frekans grafiginin basligi ile lejanti yan yana sigar; dar panelde sigmaz (Ingilizce sozler Turkceden uzun)
    static void GraphLegendFits()
    {
        UiLang old = Lang.Current;
        try
        {
            foreach (UiLang l in new UiLang[] { UiLang.Tr, UiLang.En })
            {
                Lang.Current = l;
                using (GraphPanel g = new GraphPanel())
                {
                    g.Size = new Size(334, 330);
                    Check("grafik lejanti (" + l + "): CPU kartinin genisliginde baslikla sigar", g.LegendFits(), "binisti");
                    g.Size = new Size(120, 330);
                    Check("grafik lejanti (" + l + "): dar panelde sigmaz", !g.LegendFits(), "sigdi sanildi");
                }
            }
        }
        finally { Lang.Current = old; }
    }

    // Secici yazisi parcasina sigar; sigmazsa deneme (UiDrive) yakalar: Ingilizce uzun soz Turkceden genis cikabilir
    static void SegmentedTextFits()
    {
        using (SegmentedControl s = new SegmentedControl("Auto", "Light", "Dark"))
        {
            s.SetBounds(0, 0, 232, 28);
            Check("secici: kisa yazilar parcaya sigar", s.TextFits(), "sigmadi");
        }
        using (SegmentedControl s = new SegmentedControl("Auto", "Light", "A very long option that cannot fit"))
        {
            s.SetBounds(0, 0, 232, 28);
            Check("secici: uzun yazi parcaya sigmaz", !s.TextFits(), "sigdi sanildi");
        }
    }

    static void SegmentedSelectsWithArrowsAndClick()
    {
        using (SegmentedControl s = new SegmentedControl("Güç hedefi", "Frekans tavanı"))
        {
            s.SetBounds(0, 0, 230, 28);
            int changes = 0;
            s.SelectedIndexChanged += delegate { changes++; };

            bool used = s.HandleKey(Keys.Right);
            Check("sag ok sonraki parcayi secer", used && s.SelectedIndex == 1, "secili " + s.SelectedIndex);
            s.HandleKey(Keys.Right);
            Same("son parcada sag ok tasmaz", 1, s.SelectedIndex);
            s.HandleKey(Keys.Left);
            Same("sol ok onceki parcayi secer", 0, s.SelectedIndex);
            s.SelectedIndex = 0;   // secili parcaya yeniden tiklamak
            Same("yalnizca gercek degisimde olay verir", 2, changes);
            Check("baska tuslar yutulmaz", !s.HandleKey(Keys.Tab), "Tab yutuldu");
            Check("tiklanan x hangi parcadaysa o", s.IndexAt(10) == 0 && s.IndexAt(200) == 1 && s.IndexAt(229) == 1,
                s.IndexAt(10) + "/" + s.IndexAt(200) + "/" + s.IndexAt(229));
        }
    }

    // ---- GPU guc okumasi (Sistem izleyici, "590 / 80 W" hatasi) ----

    static void GpuPowerSpikeIsIgnored()
    {
        // Gercek vaka: 80 W sinirli kartta surucu bir anlik 590 W dondurdu
        double r = NvGpu.SanePower(590, 80, 45);
        Check("imkansiz guc okumasi yok sayilir, son gecerli deger kalir", r == 45, "beklenen 45, gelen " + r);
    }

    static void GpuPowerNormalReadingKept()
    {
        double r = NvGpu.SanePower(62.5, 80, 45);
        Check("normal guc okumasi aynen gosterilir", r == 62.5, "beklenen 62.5, gelen " + r);
    }

    static void GpuPowerWithinBoostHeadroomKept()
    {
        // Dynamic Boost ile anlik olarak sinirin biraz ustu gorulebilir
        double r = NvGpu.SanePower(110, 80, 45);
        Check("sinirin biraz ustu (1,5 kat icinde) kabul edilir", r == 110, "beklenen 110, gelen " + r);
    }

    static void GpuPowerFirstReadingInvalidIsUnknown()
    {
        // Ilk okuma bozuksa onceki deger yok: "bilinmiyor" (-1) gosterilir
        double r = NvGpu.SanePower(590, 80, -1);
        Check("ilk okuma bozuksa deger bilinmiyor olur", r == -1, "beklenen -1, gelen " + r);
    }

    static void GpuPowerUnknownLimitStillRejectsAbsurd()
    {
        double r = NvGpu.SanePower(4294967, -1, 30);
        Check("sinir okunamasa da sacma buyuk deger yok sayilir", r == 30, "beklenen 30, gelen " + r);
    }

    // ---- Surum notlari: CHANGELOG.md ayristirici, madde bolme, gomulu kaynak ----

    const string SampleLog = "# Changelog\n## [Unreleased]\n### Added\n- gizli: gorunmemeli\n## [0.2.0] - 2026-12-05\nKısa özet\nikinci satır\n### Added\n- ortak profiller: işlemci ve ekran kartı [0.2.0.103]\n### Changed\n### Fixed\n- uyku: sınırlar yeniden uygulanıyor\n## [0.1]\n### Added\n- ilk sürüm\n";

    static string Describe(List<NoteVersion> v)
    {
        System.Text.StringBuilder b = new System.Text.StringBuilder();
        foreach (NoteVersion x in v)
        {
            b.Append(x.Version + "|" + (x.Date.HasValue ? x.Date.Value.ToString("yyyy-MM-dd") : "-") + "|" + x.Summary + "|");
            foreach (NoteGroup g in x.Groups)
            {
                b.Append(g.Name + "/" + g.Kind + ":");
                foreach (NoteItem i in g.Items) b.Append(i.Title + "=" + i.Detail + ";");
            }
            b.Append("#");
        }
        return b.ToString();
    }

    static void NotesParse()
    {
        string want = "0.2.0|2026-12-05|Kısa özet ikinci satır|Yeni/New:Ortak profiller=İşlemci ve ekran kartı;Düzeltilen/Fixed:Uyku=Sınırlar yeniden uygulanıyor;#0.1|-||Yeni/New:İlk sürüm=;#";
        Is("NotesParse: LF", want, Describe(ReleaseNotes.Parse(SampleLog)));
        Is("NotesParse: CRLF aynı sonuç", want, Describe(ReleaseNotes.Parse(SampleLog.Replace("\n", "\r\n"))));
        Is("NotesParse: baştaki BOM sorun çıkarmaz", want, Describe(ReleaseNotes.Parse("\uFEFF" + SampleLog)));
        Is("NotesParse: Unreleased atlanır", "0.2.0,0.1", string.Join(",", ReleaseNotes.Parse(SampleLog).ConvertAll<string>(delegate(NoteVersion v) { return v.Version; }).ToArray()));
    }

    static void NotesItemSplit()
    {
        NoteItem a = NoteItem.Of("ortak profiller: işlemci ve ekran kartı");
        Is("NotesItemSplit: başlık", "Ortak profiller", a.Title);
        Is("NotesItemSplit: ayrıntı", "İşlemci ve ekran kartı", a.Detail);
        Is("NotesItemSplit: Türkçe büyük harf", "İlk sürüm", NoteItem.Of("ilk sürüm").Title);
        Is("NotesItemSplit: saat 14:00 bölünmez", "", NoteItem.Of("saat 14:00 oldu").Detail);
        Is("NotesItemSplit: 81 karakterlik ilk parça bölünmez", "", NoteItem.Of(new string('a', 81) + ": x").Detail);
        Is("NotesItemSplit: 80 karakterlik ilk parça bölünür", "X", NoteItem.Of(new string('a', 80) + ": x").Detail);
        Is("NotesItemSplit: kısa ilk parça bölünmez", "", NoteItem.Of("ab: x").Detail);
        Is("NotesItemSplit: sonrası boşsa bölünmez", "", NoteItem.Of("başlık:").Detail);
        Is("NotesItemSplit: derleme numarası silinir", "Madde", NoteItem.Of("madde [0.2.0.103]").Title);
        Is("NotesItemSplit: üç parçalı köşeli sürüm kalır", "Madde [0.2.0]", NoteItem.Of("madde [0.2.0]").Title);
        Is("NotesItemSplit: nokta ve büyük harf bölür", "Yeni cümle", NoteItem.Of("ilk cümle. Yeni cümle").Detail);
    }

    static void NotesHeading()
    {
        List<NoteVersion> v = ReleaseNotes.Parse(SampleLog);
        Is("NotesHeading: listedeki sürüm", "0.1", ReleaseNotes.Heading(v, "0.1"));
        Is("NotesHeading: listede yoksa ilk sürüm", "0.2.0", ReleaseNotes.Heading(v, "9.9"));
        Is("NotesHeading: boş listede boş", "", ReleaseNotes.Heading(new List<NoteVersion>(), "0.1"));
    }

    // Ingilizce notlar: ayri gomulu dosya; ayni surumler, ayni sira, her surumde ayni sayida grup
    static void NotesEnglishEmbedded()
    {
        List<NoteVersion> tr = ReleaseNotes.Load(UiLang.Tr), en = ReleaseNotes.Load(UiLang.En);
        string a = "", b = "";
        foreach (NoteVersion v in tr) a += v.Version + ":" + v.Groups.Count + " ";
        foreach (NoteVersion v in en) b += v.Version + ":" + v.Groups.Count + " ";
        Check("NotesEnglish: iki dilde ayni surumler ve gruplar", en.Count > 0 && a == b, "tr: " + a + " en: " + b);
        string tr0 = tr.Count > 0 && tr[0].Groups.Count > 0 && tr[0].Groups[0].Items.Count > 0 ? tr[0].Groups[0].Items[0].Title : "";
        string en0 = en.Count > 0 && en[0].Groups.Count > 0 && en[0].Groups[0].Items.Count > 0 ? en[0].Groups[0].Items[0].Title : "";
        Check("NotesEnglish: Ingilizce kaynak Ingilizce, Turkce kaynak Turkce", tr0.Length > 0 && en0.Length > 0 && tr0 != en0 && !HasTurkishLetter(en0 + en[0].Groups[0].Name), "tr: " + tr0 + " en: " + en0);
        UiLang old = Lang.Current;
        try
        {
            Lang.Current = UiLang.En;
            Is("NotesEnglish: Load() dile gore", en[0].Version + "/" + en0, ReleaseNotes.Load()[0].Version + "/" + ReleaseNotes.Load()[0].Groups[0].Items[0].Title);
            Is("NotesEnglish: guncellendi basligi English", "pcCeiling updated to 0.12.1", NotesNews.UpdatedTitle("pcCeiling", "0.12.1"));
        }
        finally { Lang.Current = old; }
    }

    static void NotesEmbedded()
    {
        List<NoteVersion> v = ReleaseNotes.Load();
        object[] attrs = System.Reflection.Assembly.GetExecutingAssembly()
            .GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false);
        string version = attrs.Length > 0 ? ((System.Reflection.AssemblyInformationalVersionAttribute)attrs[0]).InformationalVersion : "";
        Check("NotesEmbedded: CHANGELOG.md exe'ye gömülü", v.Count > 0, "kaynak yok ya da boş");
        Check("NotesEmbedded: ilk sürüm programın sürümü", v.Count > 0 && v[0].Version == version, (v.Count > 0 ? v[0].Version : "boş") + " <> " + version);
        string bad = "";
        for (int i = 0; i < v.Count; i++)
        {
            int items = 0;
            foreach (NoteGroup g in v[i].Groups) items += g.Items.Count;
            if (items == 0) bad += " " + v[i].Version + " maddesiz";
            if (i > 0 && ReleaseNotes.Compare(v[i - 1].Version, v[i].Version) <= 0) bad += " " + v[i].Version + " sırasız";
        }
        Check("NotesEmbedded: sürümler azalan sırada, her sürümde madde var", bad.Length == 0, bad);
    }

    // ---- "Yeni surum" haberi: kim, ne zaman haber alir ----

    static string News(bool existed, string seen, string announced, string current)
    {
        return NotesNews.ShouldAnnounce(existed, seen, announced, current) + "/" + NotesNews.ShowNewPill(existed, seen, current);
    }

    static void NotesNewsCases()
    {
        Is("NotesNewsFreshInstall: ayar dosyasi yokken haber yok, hap yok", "False/False", News(false, "", "", "0.12.1"));
        Is("NotesNewsUpgradeFromOld: eski kurulum (gorulen yok) bir kez haber alir", "True/True", News(true, "", "", "0.12.1"));
        Is("NotesNewsOnce: haber verildiyse bir daha yok, hap kalir", "False/True", News(true, "", "0.12.1", "0.12.1"));
        Is("NotesNewsSeen: gorulduyse haber de hap da yok", "False/False", News(true, "0.12.1", "0.12.1", "0.12.1"));
        Is("NotesNewsDowngrade: eski surume donulunce haber yok", "False/False", News(true, "0.13.0", "0.13.0", "0.12.1"));
        Is("NotesNewsNewer: gorulen eskiyse haber ve hap", "True/True", News(true, "0.12.0", "0.12.0", "0.12.1"));
    }

    static void NotesUpdatedTitle()
    {
        Is("NotesUpdatedTitle: 0 -> 'a", "pcCeiling 0.13.0'a güncellendi", NotesNews.UpdatedTitle("pcCeiling", "0.13.0"));
        Is("NotesUpdatedTitle: 1 -> 'e", "pcCeiling 0.12.1'e güncellendi", NotesNews.UpdatedTitle("pcCeiling", "0.12.1"));
        Is("NotesUpdatedTitle: 2 -> 'ye", "pcCeiling 0.12.2'ye güncellendi", NotesNews.UpdatedTitle("pcCeiling", "0.12.2"));
        Is("NotesUpdatedTitle: 3 -> 'e", "pcCeiling 0.12.3'e güncellendi", NotesNews.UpdatedTitle("pcCeiling", "0.12.3"));
        Is("NotesUpdatedTitle: 4 -> 'e", "pcCeiling 0.12.4'e güncellendi", NotesNews.UpdatedTitle("pcCeiling", "0.12.4"));
        Is("NotesUpdatedTitle: 5 -> 'e", "pcCeiling 0.12.5'e güncellendi", NotesNews.UpdatedTitle("pcCeiling", "0.12.5"));
        Is("NotesUpdatedTitle: 6 -> 'ya", "pcCeiling 0.12.6'ya güncellendi", NotesNews.UpdatedTitle("pcCeiling", "0.12.6"));
        Is("NotesUpdatedTitle: 7 -> 'ye", "pcCeiling 0.12.7'ye güncellendi", NotesNews.UpdatedTitle("pcCeiling", "0.12.7"));
        Is("NotesUpdatedTitle: 8 -> 'e", "pcCeiling 0.12.8'e güncellendi", NotesNews.UpdatedTitle("pcCeiling", "0.12.8"));
        Is("NotesUpdatedTitle: 9 -> 'a", "pcCeiling 0.12.9'a güncellendi", NotesNews.UpdatedTitle("pcCeiling", "0.12.9"));
    }

    static void NotesSettingsRoundTrip()
    {
        Settings s = new Settings { NotesSeen = "0.12.1", NotesAnnounced = "0.12.0" };
        Settings r = Settings.Parse(s.ToLines());
        Is("surum notu ayarlari: kaydedilip okunur", "0.12.1/0.12.0", r.NotesSeen + "/" + r.NotesAnnounced);
        Settings old = Settings.Parse(new string[] { "ThemeMode=1" });
        Is("surum notu ayarlari: eski dosyada bos", "/", old.NotesSeen + "/" + old.NotesAnnounced);
    }
}
