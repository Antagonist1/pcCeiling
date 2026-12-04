using System;

// GPU siniri: sabit frekans tavani ya da yazilimla guc hedefi.
//
// Bu dizustunde surucu watt sinirini degistirmeye izin vermiyor; guc hedefinde program gercek
// gucu saniyede bir olcup cekirdek frekansi kilidinin ust sinirini ayarlar (bkz. NvGpu).
// Kilit bilgisayar yeniden baslayana kadar kalir; program kapaninca otomatik ayar durur.
class GpuLimiter
{
    public const int ModeNone = 0, ModePower = 1, ModeClock = 2;
    public const int MinCapMhz = 300, StepMhz = 15, RaiseMhz = 45;

    readonly Func<int, int> write;   // tavan MHz (0 = kilidi kaldir) -> NVML hata kodu

    public int Mode { get; private set; }
    public int Value { get; private set; }    // guc modunda watt, frekans modunda MHz
    public int CapMhz { get; private set; }   // uygulanan tavan, 0 = yok
    public int Error { get; private set; }    // son yazmanin NVML hata kodu

    // Surucu arada bir yazmayi reddediyor (or. 999). Kart bostayken yeni yazma olmadigi icin
    // basarisiz yazma saniyede bir, sinirli sayida yeniden denenir.
    public const int MaxRetries = 10;
    int wanted, retries;
    public bool NeedsRetry { get { return Error != 0 && retries < MaxRetries; } }
    public bool NeedsPolling { get { return Mode == ModePower || NeedsRetry; } }   // Step cagrilmali mi

    public static string ErrorText(int code, bool retrying)
    {
        if (code == 4) return Lang.T("yönetici yetkisi yok", "no admin permission");
        if (code == 3) return Lang.T("sürücü bu kartta desteklemiyor", "the driver doesn't support this on this card");
        return retrying ? Lang.T("sürücü yanıt vermedi, yeniden deneniyor", "the driver didn't respond, retrying")
                        : Lang.T("bilgisayarı yeniden başlatın · hata ", "restart the computer · error ") + code;
    }

    public GpuLimiter(Func<int, int> write)
    {
        this.write = write;
    }

    // Olculen guce gore yeni frekans tavani; 0 = kilit yok. powerW < 0: bilinmiyor.
    // Hedefin %90'i ile %103'u arasi olu bant: tavan degismez (salinim olmasin).
    public static int NextCap(double powerW, double targetW, int currentCapMhz, int clockMhz, int maxMhz)
    {
        if (powerW < 0) return currentCapMhz;

        if (powerW > targetW * 1.03)
        {
            // Asim: hedef/guc oraninda in (en az bir adim)
            int from = currentCapMhz > 0 ? currentCapMhz : clockMhz > 0 ? clockMhz : maxMhz;
            if (from <= 0) return currentCapMhz;
            int next = Math.Min(Floor(from * targetW / powerW), Floor(from - StepMhz));
            return Math.Max(MinCapMhz, next);
        }

        if (powerW < targetW * 0.90 && currentCapMhz > 0)
        {
            // Altinda: yavasca yukselt; en yuksege varinca kilit gereksiz
            int up = Math.Max(MinCapMhz, Floor(currentCapMhz + RaiseMhz));
            return maxMhz > 0 && up >= maxMhz ? 0 : up;
        }

        return currentCapMhz;
    }

    static int Floor(double mhz)
    {
        return (int)(mhz / StepMhz) * StepMhz;
    }

    // Kullanicinin secimi. Yalnizca yonetici iken cagrilir (kilit yazmak yetki ister).
    public void Apply(int mode, int value, int maxMhz)
    {
        // Guc moduna girerken eski kilit kaldirilir. Hedef yukseltilince de: 45'er MHz cikmak
        // yavas, anlik saatten yeniden inmek 1-2 saniye surer.
        bool release = mode == ModePower && (Mode != ModePower || value > Value);
        Mode = mode;
        Value = value;
        retries = 0;   // yeni secim

        if (mode == ModePower)
        {
            if (release) Write(0);
        }
        else if (mode == ModeClock && value > 0 && (maxMhz <= 0 || value < maxMhz))
        {
            Write(value);
        }
        else
        {
            Write(0);
        }
    }

    // Uykudan donunce surucu kilidi unutmus olabilir: eldeki tavan yeniden yazilir, deneme sayaci sifirlanir.
    public void Reapply()
    {
        if (Mode == ModeNone) return;
        retries = 0;   // uyanis
        Write(Mode == ModePower ? CapMhz : wanted);
    }

    // Saniyede bir, NeedsPolling iken.
    public void Step(double powerW, int clockMhz, int maxMhz)
    {
        if (Mode == ModePower)
        {
            int next = NextCap(powerW, Value, CapMhz, clockMhz, maxMhz);
            if (next != CapMhz)
            {
                Write(next);
                return;
            }
        }
        if (!NeedsRetry) return;
        retries++;
        // Guc modunda eski bir tavan istegi degil, eldeki tavan yazilir
        Write(Mode == ModePower && wanted > 0 ? CapMhz : wanted);
    }

    void Write(int cap)
    {
        wanted = cap;
        Error = write(cap);
        if (Error != 0) return;
        CapMhz = cap;
        retries = 0;
    }
}
