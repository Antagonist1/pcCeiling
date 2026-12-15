import io, os, shutil, subprocess, sys, glob, tempfile
sys.stdout.reconfigure(encoding='utf-8', errors='replace')   # derleyici iletisi cp1254'te cozulemeyen karakter icerebilir

proj = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))).replace('\\', '/')   # betigin yerinden: tests/tools/mutate.py -> proje koku
out = proj + '/tests/tools/out'
mut = out + '/mut'
exe = out + '/mutate-t.exe'
os.makedirs(out, exist_ok=True)
fw = os.environ['WINDIR'] + '/Microsoft.NET/Framework64/v4.0.30319'

# (dosya, eski, yeni, kirmizi olmasi beklenen test adi parcasi)
M = [
 ('Monitor.cs', 'if (users == 0 || --users > 0) return;', 'if (users == 0) return; users = 0;', 'digeri icin acik kalir'),
 ('Gpu.cs', 'Floor(from * targetW / powerW)', 'Floor(from)', 'orantili iner'),
 ('Gpu.cs', 'Math.Min(Floor(from * targetW / powerW), Floor(from - StepMhz))', 'Floor(from * targetW / powerW)', 'en az 15 MHz'),
 ('Gpu.cs', 'targetW * 1.03', 'targetW * 1.0', 'hemen ustunde'),
 ('Gpu.cs', 'targetW * 0.90', 'targetW * 1.0', 'hemen altinda'),
 ('Gpu.cs', 'RaiseMhz = 45', 'RaiseMhz = 30', '45 MHz yukselir'),
 ('Gpu.cs', 'return maxMhz > 0 && up >= maxMhz ? 0 : up;', 'return up;', 'kilit kaldirilir'),
 ('Gpu.cs', 'if (powerW < 0) return currentCapMhz;', '', 'guc bilinmiyorsa'),
 ('Gpu.cs', 'return Math.Max(MinCapMhz, next);', 'return next;', '300 MHz altina'),
 ('Gpu.cs', 'Math.Max(MinCapMhz, Floor(currentCapMhz + RaiseMhz))', 'currentCapMhz + RaiseMhz', '15\'in kati'),
 ('Gpu.cs', 'value < maxMhz))', 'value <= maxMhz))', 'frekans modu sabit tavan'),
 ('Gpu.cs', 'if (next != CapMhz)', 'if (true)', 'yalnizca tavan degisince'),
 ('Gpu.cs', 'if (!NeedsRetry) return;', 'return;', 'bosta yeniden denenir'),
 ('Gpu.cs', '&& retries < MaxRetries', '', 'deneme sinirli'),
 ('Gpu.cs', 'retries = 0;   // yeni secim', '', 'denemeleri yeniden baslatir'),
 ('Gpu.cs', 'wanted > 0 ? CapMhz : wanted', 'wanted > 0 ? wanted : wanted', 'eldeki tavani yazar'),
 ('Gpu.cs', '|| NeedsRetry; }', '; }', 'kart izlenir'),
 ('Gpu.cs', '|| value > Value);', ');', 'hedef yukselince'),
 ('Gpu.cs', 'if (Error != 0) return;', '', 'tavan eski kalir'),
 ('Program.cs', 'public int GpuMode = -1;    // -1', 'public int GpuMode = 0;    // -1', 'bilinmeyen gpu modu'),
 ('Program.cs', 'p.GpuValue = Math.Max(0, Settings.ToInt(parts[8], 0));', '', 'guc hedefini okur'),
 ('Program.cs', 'if (mode >= GpuLimiter.ModeNone && mode <= GpuLimiter.ModeClock)', 'if (mode >= -1)', 'bilinmeyen gpu modu'),
 ('Program.cs', 'if (parts.Length != 9 || parts[0].Length == 0) return null;', 'if (parts[0].Length == 0) return null; if (parts.Length != 9) return new Profile { Name = parts[0] };', 'eski bicim satir atlanir'),
 ('Program.cs', 'lines.Add("GpuWatt=" + GpuWatt);', '', 'ekran karti secimi kaydet-oku'),
 ('Program.cs', 'lines.Add("Profile=" + p.ToLine());', 'lines.Add("Profile=" + p.Name);', 'profiller kaydet-oku'),
 ('Program.cs', 'else if (key == "TaskExePath") s.TaskExePath = val;', '', 'genel ayarlar kaydet-oku'),
 ('Program.cs', 'if (GpuMode != mode) return false;', '', 'serbest profil'),
 ('Program.cs', 'GpuValue == (mode == GpuLimiter.ModePower ? watt : mhz)', 'true', 'ayni watt'),
 ('Program.cs', 'SelectedIndex = selected + (key == Keys.Right ? 1 : -1);', '', 'sag ok sonraki'),
 ('Program.cs', 'part - 8)', 'part + 800)', 'uzun yazi parcaya sigmaz'),
 ('Program.cs', 'g.MeasureString(Lang.T("Frekans", "Frequency"), bold).Width + 6;', '0;', 'dar panelde sigmaz'),
 ('Program.cs', 'return left >= 10 +', 'return true || left >= 10 +', 'dar panelde sigmaz'),
 ('Program.cs', 'int part = (i + 1) * Width / items.Length - i * Width / items.Length;', 'int part = 0;', 'kisa yazilar parcaya sigar'),
 ('Program.cs', 'if (value == selected || value < 0 || value >= items.Length) return;', 'if (value < 0 || value >= items.Length) return;', 'gercek degisimde olay'),
 ('Program.cs', 'x * items.Length / Math.Max(1, Width)', '0', 'tiklanan x'),
 ('Program.cs', 'if (key != Keys.Left && key != Keys.Right) return false;', 'if (key != Keys.Left && key != Keys.Right) return true;', 'baska tuslar yutulmaz'),
 ('Program.cs', 'return t >= 80 ? Warn : Text;', 'return t >= 90 ? Warn : Text;', 'dikkat rengi'),
 ('Program.cs', 'lines.Add("LastPageTall=" + LastPageTall);', '', 'son sayfalar kaydet-oku'),
 ('Program.cs', 'public int LastPageTall = 1;', 'public int LastPageTall = 0;', 'son sayfalar 0 ve 1'),
 ('Layout.cs', 'w.Width + frame.Width + bar <= workArea.Width', 'w.Width + frame.Width + bar < workArea.Width', 'duzen ekrana gore'),
 ('Layout.cs', 'int bar = w.Height + frame.Height <= workArea.Height ? 0 :', 'int bar = 0 * (w.Height + frame.Height <= workArea.Height ? 0 : 1) +', 'duzen ekrana gore'),
 ('Layout.cs', 'int bar = w.Height + frame.Height <= workArea.Height ? 0 :', 'int bar = w.Height + frame.Height <= workArea.Height ? 1 << 30 :', 'duzen ekrana gore'),
 ('Layout.cs', 'Margin + col * (Width + Margin)', 'Margin + col * (Width + Gap)', 'sutun cizgisine oturur'),
 ('Layout.cs', 'R(0, 1, 920, 408), R(1, 1, 920, 408)', 'R(0, 1, 912, 408), R(1, 1, 912, 408)', 'bos kose yok'),
 ('Layout.cs', 'r.Offset(page.AutoScrollPosition);', '', 'kaydirilmis sayfada'),
 ('Layout.cs', 'if (r.IsEmpty) { cards[i].Visible = false; continue; }', 'if (r.IsEmpty) continue;', 'gizli'),
 ('Layout.cs', 'cards[i].Visible = true;', '', 'gorunur ve yerinde'),
 ('Monitor.cs', 'peak * 1.05', 'peak', 'tepe sabit olcegin ustundeyse'),
 ('Monitor.cs', 'if (fixedMax > 0) return', 'if (fixedMax < 0) return', 'sabit olcek kullanilir'),
 ('Monitor.cs', 'AutoMax || FixedMax > 0 ? Math.Max', 'AutoMax ? Math.Max', '100 ustu deger kirpilmaz'),
 ('Monitor.cs', 'double peak = Math.Max(0, RefLine);', 'double peak = 0;', 'olcegi asan hedef'),
 ('Monitor.cs', 'float y = r.Bottom - (float)(RefLine / max * r.Height);', 'float y = r.Top + r.Height / 2;', 'olcege gore yerinde'),
 ('Monitor.cs', 'if (RefLine >= 0)', 'if (RefLine > -2)', 'hedef yokken cizgi yok'),
 ('Program.cs', 'return s.Length == 0 ? BadgeText.NoLimit : s;', 'return s;', 'sinirsiz profilde sinir yok'),
 ('Program.cs', 'Math.Min(ListMax, screenRoom)', 'screenRoom', 'en cok 380'),
 ('Now.cs', 'OnTargetTolerance = 5;', 'OnTargetTolerance = 0;', 'NowRowsTarget: 62 W hedefte'),
 ('Now.cs', 'if (s.gpuPresent) rows.Add(GpuRow(s));', 'rows.Add(GpuRow(s));', 'NowRowsNoGpu'),
 ('Now.cs', 's.capAc == s.capDc ? Lang.T("Pilde aynı"', 'false ? Lang.T("Pilde aynı"', 'NowRowsCapSame'),
 ('Now.cs', 's.gameLimited ? BadgeKind.Ok : BadgeKind.Warn', 's.gameLimited ? BadgeKind.Warn : BadgeKind.Ok', 'NowRowsGame'),
 ('Program.cs', 'return string.Join(" · ", parts.ToArray());   // dar kartta tek satir', 'return string.Join("  ·  ", parts.ToArray());   // dar kartta tek satir', 'tek satira sigar'),
 ('Cpu.cs', 'if (Percent >= 0 && Percent < 100) parts.Add(Lang.Pct(Percent));', '', 'ozet: CPU ve yuzde'),
 ('Program.cs', 'parts.Add("GPU " + GpuValue + " W");', 'parts.Add("GPU " + GpuValue + "W");', 'ozet: GPU guc'),
 ('Cpu.cs', 'if (CapMhz > 0) parts.Add(Profile.Ghz1(CapMhz));', 'if (CapMhz > 0) parts.Add("");', 'ozet: yalniz CPU'),
 ('Program.cs', 'if (BaseDeleted) lines.Add("BaseDeleted=1");', '', 'silinen Sessiz kaydet-oku'),
 ('Program.cs', '(!s.BaseDeleted && SameName(name, Profile.QuietName))', '(SameName(name, Profile.QuietName))', 'Sessiz silinmisse'),
 ('Program.cs', 'if (tip.Length <= MaxLength) return tip;', 'if (tip.Length <= MaxLength + 100) return tip;', 'simge yazisi: degisti ile 63'),
 ('Program.cs', 'if (first.Length <= MaxLength) return first;', '', 'simge yazisi: cok uzun ad'),
 ('Program.cs', 'if (gpuTempC >= 0) temps.Add', 'if (gpuTempC >= -5) temps.Add', 'simge yazisi: sinir yok, sicaklik yok'),
 ('Program.cs', '!string.IsNullOrEmpty(mi.ShortcutKeyDisplayString) && e.Text', 'mi.ShortcutKeyDisplayString.Length > 0 && e.Text', 'tepsi menusu cizilir'),
 ('Program.cs', 'public const string Url = "https://github.com/Antagonist1";', 'public const string Url = "https://github.com/";', 'imza baglantisi GitHub sayfasi'),
 ('ThemedControls.cs', 'decimal v = Math.Round(Math.Max(min, Math.Min(max, value)), decimals);', 'decimal v = value;', 'sayi kutusu: ustten kirpilir'),
 ('ThemedControls.cs', 'NativePaint.InvalidateRect(Handle, IntPtr.Zero, false);', '', 'kismi yenilemede de tamami'),
 ('ThemedControls.cs', 'bool changed = v != val;', 'bool changed = true;', 'sayi kutusu: yalniz gercek degisimde olay'),
 ('Summary.cs', 'if (game == null) return new string[] { Lang.T("oyun yok", "no game"), "" };', '', 'SummaryFpsNoGame'),
 ('Summary.cs', 'if (temp.Length > 0 && freq.Length > 0) freq =', 'freq =', 'SummaryCpuNoTemp'),
 ('Summary.cs', 'string use = usePct >= 0 ?', 'string use = true ?', 'SummaryCpuUnknown'),
 ('Summary.cs', 'return present ? Cpu(', 'return !present ? Cpu(', 'SummaryGpu'),
 ('Summary.cs', 'Theme.ForTemp(tempC) == Theme.Warn ? StatTone.Warn : StatTone.Muted);', 'StatTone.Muted);', 'SummaryTempWarn'),
 ('Summary.cs', '<= Width - 2 * Pad;', '<= Width * 10;', 'SummaryFitsNarrow'),
 ('Summary.cs', '(w - 4 * gap) * 0.22)', '(w - 4 * gap) * 0.30)', 'SummaryFitsWide'),
 ('Summary.cs', 'x + WidthOf(lead + sub, Font) - WidthOf(sub, Font)', 'x + WidthOf(lead, Font)', 'SummarySideSpacing'),
 ('Summary.cs', 'usedGb.ToString("F1", tr)', 'usedGb.ToString("F1", CultureInfo.InvariantCulture)', 'SummaryMemComma'),
 ('Program.cs', 'return mode == 2 || (mode != 1 && systemDark);', 'return mode == 2 || systemDark;', 'tema acik: Windows koyu olsa da acik'),
 ('Program.cs', 'return mode == 2 || (mode != 1 && systemDark);', 'return mode == 2;', 'tema otomatik: Windows koyuysa koyu'),
 ('Program.cs', 'lines.Add("ThemeMode=" + ThemeMode);', '', 'tema secimi kaydet-oku'),
 ('Program.cs', 's.ThemeMode = Math.Max(0, Math.Min(2, ToInt(val, 0)));', 's.ThemeMode = ToInt(val, 0);', 'tema secimi bozuk deger'),
 ('Cpu.cs', 'ac = when == CpuWhen.BatteryOnly ? v.Freed() : v;', 'ac = v;', 'yalniz pilde: sarj tarafi sinirsiza'),
 ('Cpu.cs', 'dc = when == CpuWhen.AcOnly ? v.Freed() : v;', 'dc = v;', 'yalniz prizde: pil tarafi'),
 ('Cpu.cs', 'Math.Max(1, Boost)', 'Boost', 'yalniz pilde: sarj tarafi sinirsiza'),
 ('Cpu.cs', 'if (ac != null && dc != null && ac.Same(dc))', 'if (ac == null && dc == null)', 'tek yazma'),
 ('Cpu.cs', 'if (error == null && dc != null)', 'if (dc != null)', 'ikinci denenmez'),
 ('Cpu.cs', 'return onAc ? ac : dc;', 'return ac;', 'pil degeri iki tarafa'),
 ('Cpu.cs', 'if (split) return tabAc;', '', 'ayri modda sekme'),
 ('Cpu.cs', 'if (split) { ac = p.Ac; dc = p.Dc; }', 'if (split && p.Name == null) { ac = p.Ac; dc = p.Dc; }', 'profilin iki tarafi yazilir'),
 ('Cpu.cs', '(want.Boost < 0 || actual.Boost < 0 || want.Boost == actual.Boost)', 'true', 'farkliysa uymaz'),
 ('Cpu.cs', 'multiplier >= maxMultiplier ? 0 : multiplier * busMhz', 'multiplier * busMhz', 'en sagda sinirsiz'),
 ('Cpu.cs', 'return new CpuSide(Math.Max(0, CapMhz), Boost, Percent < 0 ? 100 : Percent);', 'return this;', 'uydurma yazilmaz'),
 ('Cpu.cs', 'if (CapMhz > 0) parts.Add(Profile.Ghz1(CapMhz));', 'if (CapMhz > 0) parts.Add(Profile.Ghz1(CapMhz)); if (Percent < 0) parts.Add("%?");', 'okunamayan yuzde'),
 ('Program.cs', 'public bool TwoSided { get { return !Ac.Same(Dc); } }', 'public bool TwoSided { get { return false; } }', 'iki tarafi farkli profil taninir'),
 ('Program.cs', 'dc.Length == 0 ? "CPU " + Lang.T("şarjda ", "plugged in ") + ac', 'dc.Length == 0 ? "CPU " + ac', 'yalniz sarjda sinir'),
 ('Program.cs', 'lines.Add("CpuWhen=" + (int)When);', '', 'Ne zaman ve ayri mod'),
 ('Program.cs', 'else if (key == "CpuSplit") s.CpuSplit = val == "1";', '', 'Ne zaman ve ayri mod'),
 ('Program.cs', 'step / top * plotHeight < MinLabelGap', 'false', 'olcek yazilari seyrelir'),
 ('ReleaseNotes.cs', 'if (p != q) return p.CompareTo(q);', 'if (p != q) return q.CompareTo(p);', 'NotesEmbedded'),
 ('ReleaseNotes.cs', 'skip = string.Equals(m.Groups["v"].Value, "Unreleased", StringComparison.OrdinalIgnoreCase);', 'skip = false;', 'NotesParse'),
 ('ReleaseNotes.cs', 'MinTitle = 3, MaxTitle = 80;', 'MinTitle = 3, MaxTitle = 800;', 'NotesItemSplit'),
 ('ReleaseNotes.cs', '(\.\d+){3}', '(\.\d+){2}', 'NotesItemSplit'),
 ('ReleaseNotes.cs', 'return ShowNewPill(settingsExisted, seen, current) && announced != current;', 'return ShowNewPill(settingsExisted, seen, current);', 'NotesNewsOnce'),
 ('ReleaseNotes.cs', 'if (!settingsExisted) return false;', '', 'NotesNewsFreshInstall'),
 ('ReleaseNotes.cs', 'return ReleaseNotes.Compare(seen, current) < 0;', 'return ReleaseNotes.Compare(seen, current) != 0;', 'NotesNewsDowngrade'),
 ('ReleaseNotes.cs', "case '6': suffix = \"ya\"; break;", "", 'NotesUpdatedTitle: 6'),
 ('Program.cs', 'else if (key == "NotesSeen") s.NotesSeen = val;', '', 'surum notu ayarlari: kaydedilip okunur'),
 ('Program.cs', 'PeakMhz = old.PeakMhz,\n            NotesSeen = old.NotesSeen, NotesAnnounced = old.NotesAnnounced', 'PeakMhz = old.PeakMhz', 'gorulen surum notlari'),
 ('ReleaseNotes.cs', 'ResourceName = "CHANGELOG.md", ResourceNameEn', 'ResourceName = "X.md", ResourceNameEn', 'NotesEmbedded'),
 ('ReleaseNotes.cs', 'if (v.Version == informationalVersion) return v.Version;', 'if (v.Version == informationalVersion) return "";', 'NotesHeading'),
 ('MonitorText.cs', '" w/ "', '" x/ "', 'kisa islemci adi'),
 ('MonitorText.cs', 'Math.Max(seenMaxMhz, baseMhz)', 'baseMhz', 'tavansiz'),
 ('MonitorText.cs', 'ids[i] / perCore', 'ids[i]', '8 cekirdek'),
 ('MonitorText.cs', 'groups.Count < MaxCoreTiles', 'true', 'en cok 8 kutu'),
 ('MonitorText.cs', '"/ " + targetW + Lang.T(" W hedef", " W target")', '"/ " + targetW + " W"', 'guc hedefli'),
 ('Lang.cs', 'return windowsTr ? UiLang.Tr : UiLang.En;', 'return windowsTr ? UiLang.En : UiLang.Tr;', 'dil otomatik: Windows Turkce'),
 ('Lang.cs', 'if (choice == 2) return UiLang.En;', '', 'dil English: Windows Turkce'),
 ('Lang.cs', 'return Current == UiLang.En ? en : tr;', 'return tr;', 'yazi English dilinde'),
 ('Program.cs', 'return BuiltIn && Name == QuietName ? Lang.T("Sessiz", "Quiet") : Name;', 'return Name;', 'gorunen ad English: hazir Sessiz'),
 ('Program.cs', 'string.Equals(n, "Quiet", StringComparison.OrdinalIgnoreCase)', 'false', 'profil adi English: Quiet'),
 ('Lang.cs', 'if (Resolve(choice, windowsTr) != running) return NoteKind.Restart;', '', 'dil satiri: Turkce calisirken English'),
 ('Lang.cs', 'return choice == 1 || choice == 2 ? NoteKind.Manual : NoteKind.Auto;', 'return NoteKind.Auto;', 'dil satiri: elle secim'),
 ('CommandLine.cs', 'return FromTask || EnableFan || Restart;', 'return FromTask || EnableFan;', 'komut satiri --restart'),
 ('CommandLine.cs', 'return !FromTask && !EnableFan && !Restart;', 'return !FromTask && !EnableFan;', 'komut satiri --restart'),
 ('ReleaseNotes.cs', 'ResourceNameEn = "CHANGELOG.en.md";', 'ResourceNameEn = "CHANGELOG.md";', 'NotesEnglish'),
 ('ReleaseNotes.cs', 'lang == UiLang.En ? asm.GetManifestResourceStream(ResourceNameEn) : null', 'null', 'NotesEnglish'),
 ('Lang.cs', 'Current == UiLang.En ? "en-US" : "tr-TR"', '"tr-TR"', 'sayi English dilinde noktali'),
 ('Program.cs', 'return (mhz / 1000.0).ToString("F1", Lang.Culture) + " GHz";', 'return (mhz / 1000.0).ToString("F1", CultureInfo.GetCultureInfo("tr-TR")) + " GHz";', 'GHz bicimi English'),
 ('Program.cs', 'lines.Add("Language=" + Language);', '', 'dil ayari kaydet-oku'),
 ('Program.cs', 's.Language = Math.Max(0, Math.Min(2, ToInt(val, 0)));', 's.Language = ToInt(val, 0);', 'dil ayari bozuk deger'),
 ('Program.cs', 'NotesAnnounced = old.NotesAnnounced, Language = old.Language', 'NotesAnnounced = old.NotesAnnounced', 'sifirlamada dil korunur'),
 ('Tests.cs', 'if (Array.IndexOf(PendingTranslation, file) >= 0) continue;', 'if (true) continue;', 'kacak yazi: taranan dosya sayisi'),
 ('Tests.cs', 'bool langFirst = b >= 6 && t.Substring(b - 6, 7) == "Lang.T(";', 'bool langFirst = false;', 'kacak taramasi: Lang.T ilk parametresi'),
 ('Tests.cs', "t[i + 1] == '/') { while (i < t.Length", "t[i + 1] == '#') { while (i < t.Length", 'kacak taramasi: yorum ve karakter'),
 ('Lang.cs', 'if (choice == 1) return UiLang.Tr;', 'if (choice == 1) return UiLang.Tr; string kacak = "ağ";', 'kacak yazi: Lang.cs'),
 ('MonitorText.cs', 'if (rpm[index] == 0) return new string[] { "fan", Lang.T("duruyor", "stopped") };', '', 'fan duruyor'),
 ('MonitorText.cs', 'if (state == FanRead.Absent) return null;', 'if (state == FanRead.Absent) state = FanRead.Off;', 'arayuzu yoksa'),
 ('MonitorText.cs', 'index >= rpm.Length', 'index > rpm.Length', 'tek fanda'),
 ('MonitorText.cs', 'return noBios ? FanRead.Absent : FanRead.Failed;', 'return FanRead.Failed;', 'durum Absent'),
 ('Program.cs', 'if (ex.ErrorCode == ManagementStatus.InvalidClass) unavailable = true;', '', 'arayuz yok sayilir'),
 ('Fps.cs', 'if (d > worst) worst = d;', '', 'en kotu kare'),
 ('Layout.cs', 'R(0, 2, 552, 136)', 'R(0, 2, 552, 130)', 'izleyici yuvalari genis'),
 ('Monitor.cs', 'bold = new Font("Segoe UI", 9f, FontStyle.Bold);', 'bold = new Font("Segoe UI", 11f, FontStyle.Bold);', 'kucuk kutuda'),
 ('Monitor.cs', 'public const int RightWidth = 150;', 'public const int RightWidth = 120;', 'akis karti yazilari'),
 ('Program.cs', 'return matches ? ProfileKind.Active : ProfileKind.Edited;', 'return matches ? ProfileKind.Edited : ProfileKind.Active;', 'profil durumu: uyuyorsa etkin'),
 ('Program.cs', 'if (cur == null) return ProfileKind.None;', '', 'profil durumu: profil yoksa yok'),
 ('Program.cs', 'if (edited) return StartupAction.Keep;', '', 'acilis: degismis ayar korunur'),
 ('Program.cs', 'return baseExists ? StartupAction.ApplyBase : StartupAction.Nothing;', 'return StartupAction.Nothing;', 'acilis: eski dosya'),
 ('Program.cs', 'else if (key == "ProfileEdited") s.ProfileEdited = val == "1";', '', 'degismis ayar geri okunur'),
 ('Program.cs', 'lines.Add("ProfileEdited=" + (ProfileEdited ? "1" : "0"));', '', 'degismis ayar satiri yazilir'),
 ('Program.cs', 's.ProfileEdited = val == "1";', 's.ProfileEdited = val != "0";', 'bozuk deger degismis sayilmaz'),
 ('Program.cs', 'edited ? profileName + " · " + BadgeText.Edited : profileName', 'profileName', 'simge yazisi: degismis profil'),
 ('Program.cs', 'profileName == null ? NoProfileName :', 'profileName == null ? "Ayar" :', 'simge yazisi: profil yoksa'),
 ('Program.cs', 'return Sub(edited && live != null ? live : saved);', 'return Sub(saved);', 'alt satir: degismisse canli ozet'),
 ('Program.cs', 'Edited { get { return Lang.T("değişti", "edited"); } }', 'Edited { get { return Lang.T("kaydedilmedi", "not saved"); } }', 'rozet sozu: degisti'),
 ('Program.cs', 'if (string.Compare(n, Profile.FullName, true, tr) == 0) return NameCheck.Reserved;', '', 'profil adi: Full Speed hazir profile ait'),
 ('Program.cs', 'if (!baseDeleted && (string.Compare(n, Profile.QuietName, true, tr) == 0', 'if ((string.Compare(n, Profile.QuietName, true, tr) == 0', 'profil adi: Sessiz silinmisse serbest'),
 ('Program.cs', "return (name ?? \"\").Replace('|', ' ').Replace('=', ' ').Trim();", "return (name ?? \"\").Replace('|', ' ').Trim();", 'profil adi: temiz ad'),
 ('Program.cs', 'if (string.Compare(c.Name, n, true, tr) == 0) return NameCheck.Exists;', 'if (string.Compare(c.Name, n, false, tr) == 0) return NameCheck.Exists;', 'profil adi: var olan ad (buyuk-kucuk fark etmez)'),
 ('Program.cs', 'else if (key == "HeatCpu") s.HeatCpu = Math.Max(HeatMin, Math.Min(HeatMax, ToInt(val, 90)));', 'else if (key == "HeatCpu") s.HeatCpu = ToInt(val, 90);', 'sicaklik siniri ve yenileme ust'),
 ('Program.cs', 'public int HeatGpu = 85;', 'public int HeatGpu = 80;', 'eski dosyada varsayilan'),
 ('Program.cs', 'else if (key == "UpdateCheck") s.UpdateCheck = val != "0";', '', 'yeni anahtarlar kaydet-oku'),
 ('Program.cs', 'lines.Add("HeatProfile=" + HeatProfile);', '', 'yeni anahtarlar kaydet-oku'),
 ('Layout.cs', 'R(0, 1, 260, 240), R(1, 1, 12, 304)', 'R(0, 1, 260, 239), R(1, 1, 12, 304)', 'ayarlar yuvalari genis'),
 ('Layout.cs', 'R(0, 1, 572, 240)', 'R(0, 1, 571, 240)', 'ayarlar yuvalari uzun'),
 ('RefreshRate.cs', '!visible && !onAc && !gpuLoop', '!visible && !onAc', 'guc dongusu calisirken'),
 ('RefreshRate.cs', '!visible && !onAc && !gpuLoop', '!visible && !gpuLoop', 'prizde pencere kapaliyken'),
 ('RefreshRate.cs', '? Math.Max(ms, SlowMs) : ms;', '? ms : ms;', 'en az 5 sn'),
 ('RefreshRate.cs', 'before / period != after / period', 'after % period == 0', 'fan her tikte'),
 ('Gpu.cs', 'if (Mode == ModeNone) return;', '', 'sinir yokken uyanista'),
 ('Gpu.cs', 'retries = 0;   // uyanis', '', 'uyanis yeni deneme'),
 ('Gpu.cs', 'Write(Mode == ModePower ? CapMhz : wanted);', 'Write(CapMhz);', 'yazilamamis tavan'),
 ('HeatGuard.cs', 'HotSeconds = 10', 'HotSeconds = 9', 'araliksiz asinca bir kez'),
 ('HeatGuard.cs', 'CoolSeconds = 120', 'CoolSeconds = 100', 'altinda 2 dk kalinca'),
 ('HeatGuard.cs', 'CoolMargin = 10', 'CoolMargin = 0', 'altina inmeden sogumus'),
 ('HeatGuard.cs', 'cpu && cpuC > CpuLimit', 'cpu && cpuC >= CpuLimit', 'sinirin kendisi asim degil'),
 ('HeatGuard.cs', '{ over = null; return HeatEvent.None; }', '{ return HeatEvent.None; }', 'arada inince sayac'),
 ('HeatGuard.cs', 'if (!cool) { under = null; return HeatEvent.None; }', 'if (!cool) { return HeatEvent.None; }', 'soguma arasinda isinirsa'),
 ('HeatGuard.cs', 'if (Hot && userChanged) abandoned = true;', '', 'birakilan donem soguyunca'),
 ('HeatGuard.cs', 'Hot = abandoned = false;\n        under = null;', 'Hot = false;\n        under = null;', 'birakilandan sonraki donem'),
 ('HeatGuard.cs', 'if (!cpu && !gpu) return HeatEvent.None;', '', 'hic okuma yokken'),
 ('HeatGuard.cs', 'TotalSeconds > GapSeconds) over = under = null;', 'TotalSeconds > 100000) over = under = null;', 'uzun aradan'),
 ('HeatGuard.cs', 'if (p.Name != Profile.FullName) names.Add(p.Name);', 'names.Add(p.Name);', 'Full Speed yok'),
 ('HeatGuard.cs', 'Targets(profiles).Contains(saved) ? saved : ""', 'saved', 'silinen profil'),
 ('ProfileFile.cs', 'if (p == null || Settings.IsReserved(s, p.Name)) continue;', 'if (p == null) continue;', 'hazir adlar ve bozuk satirlar'),
 ('ProfileFile.cs', 'Settings.SameName(q.Name, p.Name)', 'q.Name == p.Name', '1 eklenen 1 degisen'),
 ('ProfileFile.cs', 's.Custom[at] = p;', 's.Custom.Add(p);', 'yerinde degisir'),
 ('ProfileFile.cs', 'if (at >= 0) s.ProfileOrder[at] = name;', '', 'sira ve secimler'),
 ('ProfileFile.cs', 'foreach (Profile p in profiles) lines.Add(Key + p.ToLine());', 'foreach (Profile p in profiles) lines.Add(Key + p.Name);', 'ayni profiller'),
 ('ProfileFile.cs', 'Lang.T("{0} profil değişti", "{1} changed"), n.Changed, Profiles(n.Changed));', 'Lang.T("{0} profil değişti", "{1} changed"), n.Added, Profiles(n.Changed));', 'yalniz degisen'),
 ('Program.cs', 'FanEnabled = old.FanEnabled, ', '', 'sifirlamada korunanlar'),
 ('Program.cs', 'HandoffTray = old.HandoffTray, PeakMhz = old.PeakMhz', 'HandoffTray = old.HandoffTray, PeakMhz = old.PeakMhz, ThemeMode = old.ThemeMode', 'ilk haline doner'),
 ('Updates.cs', '|| !url.StartsWith(Site, StringComparison.Ordinal)) return Of(UpdateState.Failed)', ') return Of(UpdateState.Failed)', 'GitHub disi adres'),
 ('Updates.cs', 'url == null || !url.StartsWith(Site, StringComparison.Ordinal))\n            return Of(UpdateState.NotChecked)', 'url == null)\n            return Of(UpdateState.NotChecked)', 'guncelleme: kayitli adres GitHub'),
 ('Updates.cs', 'if (a[i] != b[i]) return a[i] > b[i];', 'if (a[i] > b[i]) return true;', 'sayisal karsilastirir'),
 ('Updates.cs', 'for (int i = 0; i < 3; i++)\n            if (a[i] != b[i])', 'for (int i = 1; i < 3; i++)\n            if (a[i] != b[i])', 'buyuk surum yeni'),
 ('Updates.cs', "Version = tag.TrimStart('v', 'V')", 'Version = tag', 'yayin sayfasi okunur'),
 ('Updates.cs', 'return last != Day(today);', 'return true;', 'bugun bakildiysa'),
 ('Updates.cs', 'out n[i])) return null;', 'out n[i])) n[i] = 0;', 'bozuk etiket'),
 ('Program.cs', 'Text = elevated ? AppInfo.Name + Lang.T(" — yönetici", " — admin") : AppInfo.Name;', 'Text = elevated ? AppInfo.Name + Lang.T(" — yönetici", " — admin") : "CPU Throttle";', 'eski ad kaynakta yok'),
 ('Program.cs', 'const string MutexName = "Local\\\\" + AppInfo.Name + ".SingleInstance";', 'const string MutexName = "Local\\\\CpuThrottle.SingleInstance";', 'eski ad kaynakta yok'),
 ('Program.cs', 'const string ValueName = AppInfo.Name;', 'const string ValueName = "pcCeiling";', 'yalniz AppInfo.cs'),
 ('ProfileFile.cs', 'if (!line.StartsWith(Key, StringComparison.Ordinal)) continue;', 'if (line.StartsWith("# ") && !line.Contains(AppInfo.Name)) break; if (!line.StartsWith(Key, StringComparison.Ordinal)) continue;', 'eski adla disa aktarilan'),
 ('AppInfo.cs', 'Category = "CPU & GPU throttling for Windows laptops"', 'Category = ""', 'kategori: AppInfo.Category'),
 ('Program.cs', '[assembly: System.Reflection.AssemblyDescription(AppInfo.Category)]', '', 'exe aciklamasi'),
 ('Reset.cs', 'try { removeRun(); }', 'try { }', '--reset: ekran karti, Run ve gorev birer kez'),
 ('Reset.cs', 'return new CpuSide(0, boost, 100);', 'return new CpuSide(-1, boost, 100);', '--reset: islemci tavani'),
 ('Reset.cs', '== 0) boost = 1;', '== 0) boost = -1;', '--reset: kapali turbo'),
 ('Reset.cs', 'if (code != 0) failed.Add(Lang.T("ekran karti: NVML ", "GPU: NVML ") + code);', '', '--reset: hatalar adlariyla'),
 ('Reset.cs', 'catch (Exception ex) { failed.Add(Lang.T("Windows ile baslat: ", "Start with Windows: ") + ex.Message); }', 'catch (Exception ex) { throw; }', '--reset: ekran karti ve Run patlasa'),
 ('RamGuard.cs', 'CooldownSeconds = 60', 'CooldownSeconds = 59', 'bosaltmadan 59 sn sonra bekler'),
 ('RamGuard.cs', '>= CooldownSeconds', '> CooldownSeconds', 'bosaltmadan 60 sn sonra yeniden'),
 ('RamGuard.cs', 'if (availMb >= StartMb) return false;', 'if (availMb > StartMb) return false;', 'esigin kendisinde bosaltilmaz'),
 ('RamGuard.cs', 'p.Pid == foregroundPid || ', '', 'on pencere atlanir'),
 ('RamGuard.cs', '{ "dwm", ', '{ ', 'dwm ve audiodg her durumda'),
 ('RamGuard.cs', 'b.WorkingSet.CompareTo(a.WorkingSet)', 'a.WorkingSet.CompareTo(b.WorkingSet)', 'buyukten kucuge siralar'),
 ('RamGuard.cs', 'MinBytes = 50L * 1024 * 1024', 'MinBytes = 0', '50 MB alti atlanir'),
 ('RamGuard.cs', 'return n.EndsWith(".exe") ? n.Substring(0, n.Length - 4) : n;', 'return n;', 'buyuk/kucuk harf ve .exe farkina bakmadan'),
 ('RamGuard.cs', '.Trim().ToLowerInvariant()', '.Trim()', 'buyuk/kucuk harf ve .exe farkina bakmadan'),
 ('Program.cs', 'Math.Max(RamMinMb, Math.Min(RamMaxMb - global::RamGuard.GapMb, ToInt(val, 2560)))', 'ToInt(val, 2560)', 'ram esikleri alt sinira kirpilir'),
 ('Program.cs', 'Math.Min(RamMaxMb, ToInt(val, 3072))', 'ToInt(val, 3072)', 'ram esikleri ust sinira kirpilir'),
 ('Program.cs', 's.RamTargetMb = Math.Max(s.RamTargetMb, s.RamStartMb + global::RamGuard.GapMb);', '', 'ram hedefi baslangictan'),
 ('Program.cs', 'seen.Add(global::RamGuard.Norm(n))', 'true', 'ram listesi tekrarsiz'),
 ('Program.cs', 'n.Trim().Length > 0 && ', '', 'ram listesi tekrarsiz'),
 ('Program.cs', 'lines.Add("RamExclude=" + string.Join("|", RamExclude.ToArray()));', '', 'ram ayarlari kaydet-oku'),
 ('Program.cs', 'lines.Add("RamTargetMb=" + RamTargetMb);', '', 'ram ayarlari kaydet-oku'),
 ('Program.cs', 'public int RamStartMb = 2560;', 'public int RamStartMb = 2048;', 'ram ayarlari eski dosyada varsayilan'),
 ('RamGuard.cs', 'if (toTarget && estimate >= targetMb) break;', '', 'hedefe varinca durur'),
 ('RamGuard.cs', 'estimate += p.WorkingSet / (1024.0 * 1024);', '', 'hedefe varinca durur'),
 ('RamGuard.cs', 'if (count > 0) mem.Settle();', '', 'bekleyisten sonra'),
 ('RamGuard.cs', 'if (count > 0) mem.Settle();', 'mem.Settle();', 'hic surec bosaltilmadiysa beklenmez'),
 ('RamGuard.cs', 'if (!mem.Trim(p.Pid)) continue;', 'mem.Trim(p.Pid);', 'acilamayan surec sayilmaz'),
 ('RamGuard.cs', 'Math.Max(0, after - before)', 'after - before', 'acilan bellek eksi cikmaz'),
 ('RamGuard.cs', 'Reached = after >= targetMb', 'Reached = true', 'hedefe ulasilmadi'),
 ('Layout.cs', 'R(2, 1, 324, 240), R(0, 1, 508, 176) }', 'R(2, 1, 324, 240), R(0, 1, 490, 176) }', 'ayarlar yuvalari genis'),
 ('Layout.cs', 'R(0, 1, 820, 176) };', 'R(0, 1, 1200, 176) };', 'ayarlar 7. yuva'),
 ('RamGuard.cs', 'today == 1 ? "once today"', 'today == 0 ? "once today"', 'bugun bir kez'),
 ('RamGuard.cs', 'if (last.Reached)', 'if (!last.Reached)', 'son bosaltma'),
 ('RamGuard.cs', 'toTarget ? string.Format(', 'true ? string.Format(', 'elle, hepsi'),
 ('RamGuard.cs', '(mb / 1024).ToString("F1"', '(mb / 1000).ToString("F1"', 'ram yazi: ozet satiri'),
 ('RamGuard.cs', 'Lang.Current == UiLang.En ? (today == 1', 'Lang.Current != UiLang.En ? (today == 1', 'ram yazi: son bosaltma'),
 ('ThemedControls.cs', 'Value = val + d * inc;', 'Value = val + d;', 'ondalikli sayi kutusu: ok 0,1 adim'),
 ('ThemedControls.cs', 'Math.Round(Math.Max(min, Math.Min(max, value)), decimals)', 'Math.Max(min, Math.Min(max, value))', 'bir ondaliga yuvarlanir'),
 ('ThemedControls.cs', 'val.ToString("F" + decimals, Lang.Culture)', 'val.ToString("F" + decimals, CultureInfo.InvariantCulture)', 'ondalikli sayi kutusu: yazi virgullu'),
 ('RamGuard.cs', 'targetGb - startGb >= 0.5m', 'targetGb - startGb >= 0.4m', 'hedef baslangictan en az 0,5 GB'),
 ('RamGuard.cs', 'return (int)Math.Round(gb * 1024m);', 'return (int)Math.Round(gb * 1000m);', 'GB -> MB'),
 ('Updates.cs', 'state == UpdateState.NoRelease;', 'state == UpdateState.NoRelease || state == UpdateState.Failed;', 'guncelleme: basarisiz bakis gunu harcamaz'),
 ('Updates.cs', '        if (!IsNewer(version, current)) return Of(UpdateState.Current);\n        return new UpdateResult { State = UpdateState.Newer, Version = version.TrimStart', '        return new UpdateResult { State = UpdateState.Newer, Version = version.TrimStart', 'guncelleme: kayitli yeni surum kuruluya'),
 ('Updates.cs', 'r.Version != notified', 'true', 'guncelleme: ayni surum ikinci kez'),
 ('Updates.cs', 'if (!Spends(r.State)) return false;', '', 'guncelleme: basarisiz sonuc ayara yazilmaz'),
 ('Updates.cs', 's.UpdateState = r.State.ToString();', '', 'guncelleme: guncel sonuc gunu harcar ve yazilir'),
 ('Updates.cs', 'if (!DateTime.TryParseExact(s.UpdateAt, AtFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out at)) return Of(UpdateState.NotChecked);', 'at = DateTime.MinValue;', 'guncelleme: saati olmayan kayit'),
 ('Program.cs', 'else if (key == "UpdateUrl") s.UpdateUrl = val;', '', 'guncelleme sonucu kaydet-oku sonrasi ayni'),
 ('ThemedControls.cs', 'return dropped ? openIndex : selectedIndex;', 'return selectedIndex;', 'acilir liste: acikken fare'),
 ('RamGuard.cs', 'return Math.Round(mb / 1024m, 1);', 'return Math.Round(mb / 1000m, 1);', 'MB -> GB'),
]

refs = ['/r:' + fw + '/' + n + '.dll' for n in
        ['mscorlib', 'System', 'System.Core', 'System.Drawing', 'System.Windows.Forms', 'System.Management']]

# Hepsi tek klasorde (tests/tools/out): Norton istisnasi tek yere verilir, %TEMP%'e exe birakilmaz.
# Birbirine karismayan bozmalar TEK derlemede birlikte denenir (43 ayri exe yerine birkac);
# grupta yakalanmayan olursa o bozma tek basina yeniden denenir. `--tek`: hepsi ayri ayri.
TEK = '--tek' in sys.argv

orig = {}
for src in glob.glob(proj + '/*.cs') + [proj + '/tests/Tests.cs']:
    orig[os.path.basename(src)] = io.open(src, encoding='utf-8', newline='').read()

derleme = 0


def dene(grup):
    """grup: [(i, dosya, eski, yeni, beklenen, bas, son)]. Doner: ({i: kirmizi mi}, hata metni ya da None)."""
    global derleme
    if os.path.isdir(mut):
        shutil.rmtree(mut)
    os.makedirs(mut)
    metin = dict(orig)
    for (i, f, old, new, expect, a, b) in grup:
        metin[f] = metin[f].replace(old, new)
    for ad, s in metin.items():
        io.open(mut + '/' + ad, 'w', encoding='utf-8', newline='').write(s)
    shutil.copy(proj + '/CHANGELOG.md', mut + '/CHANGELOG.md')
    shutil.copy(proj + '/CHANGELOG.en.md', mut + '/CHANGELOG.en.md')
    if os.path.exists(exe):
        os.remove(exe)
    derleme += 1
    c = subprocess.run([fw + '/csc.exe', '/nologo', '/noconfig', '/nostdlib+', '/langversion:5', '/codepage:65001',
                        '/target:exe', '/main:Tests', '/resource:CHANGELOG.md,CHANGELOG.md', '/resource:CHANGELOG.en.md,CHANGELOG.en.md', '/out:' + exe.replace('/', '\\')] + refs +
                       [os.path.basename(x) for x in glob.glob(mut + '/*.cs')], cwd=mut, capture_output=True)
    if c.returncode != 0:
        return None, c.stdout.decode('utf-8', 'replace')[:300]
    r = subprocess.run([exe], cwd=mut, capture_output=True, timeout=120)   # AppNameSingleSource bozulmus kaynaklari okur
    satirlar = r.stdout.decode('utf-8', 'replace').splitlines()
    # Test kosucusu cokerse (islenmeyen istisna) cikis kodu 0/1 disinda olur: tek bozmada bu da kirmizidir
    # (bozma kodu bozduguna gore); grupta kimin yuzunden coktugu belli olmaz, tek tek yeniden denenir.
    cokme = r.returncode not in (0, 1)
    return dict((g[0], r.returncode != 0 and (any('HATA' in l and g[4] in l for l in satirlar) or (cokme and len(grup) == 1))) for g in grup), None


bad = 0
sonuc = {}
adaylar = []
for i, (f, old, new, expect) in enumerate(M):
    s = orig.get(f, '')
    if s.count(old) != 1:
        sonuc[i] = 'ESLESME YOK/COK (%d): %s' % (s.count(old), old); bad += 1
        continue
    a = s.index(old)
    adaylar.append((i, f, old, new, expect, a, a + len(old)))

# Ayni dosyada ust uste binen bozmalar ayri turlara gider; her tur tek derleme.
turlar = []
for m in adaylar:
    yer = None
    if not TEK:
        for t in turlar:
            if all(not (x[1] == m[1] and m[5] < x[6] and x[5] < m[6]) for x in t):
                yer = t; break
    if yer is None:
        yer = []; turlar.append(yer)
    yer.append(m)

for t in turlar:
    kirmizi, hata = dene(t)
    if kirmizi is None and len(t) > 1:
        kirmizi, hata = {}, None          # grup derlenmedi: hepsi tek tek
    for m in t:
        if kirmizi.get(m[0]):
            sonuc[m[0]] = 'kirmizi'
            continue
        if len(t) > 1:                    # grupta yakalanmadi: tek basina dogrula
            k1, h1 = dene([m])
            if k1 and k1.get(m[0]):
                sonuc[m[0]] = 'kirmizi'; continue
            hata = h1 if k1 is None else None
        sonuc[m[0]] = ('DERLENMEDI: %s -> %s\n%s' % (m[2], m[3], hata)) if hata else 'YAKALANMADI  %s' % m[4]
        bad += 1

for i in sorted(sonuc):
    d = sonuc[i]
    print('%2d kirmizi  %s' % (i, M[i][3]) if d == 'kirmizi' else '%2d %s' % (i, d))
if os.path.isdir(mut):
    shutil.rmtree(mut)
if os.path.exists(exe):
    os.remove(exe)
print('bozma sayisi %d, yakalanmayan %d, derleme %d' % (len(M), bad, derleme))
sys.exit(1 if bad else 0)  # kontrol.bat kapisi icin: yakalanmayan bozma varsa cikis 1
