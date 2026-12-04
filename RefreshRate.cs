using System;

// Ana zamanlayicinin hizi (Ayarlar > Gorunum > Yenileme). Saf kural; birim testiyle sinanir.
// (Adi "Refresh" degil: Form.Refresh ile karisir.)
static class RefreshRate
{
    public const int SlowMs = 5000;
    static readonly int[] Choices = { 1000, 2000, SlowMs };

    // choice: 0, 1, 2 -> 1, 2, 5 sn. Pencere gorunmuyorsa ve pildeyse en az 5 sn. Ekran karti guc
    // dongusu calisirken secilen hiz korunur (seyrek okursa hedefi kacirir).
    public static int TickMs(int choice, bool visible, bool onAc, bool gpuLoop)
    {
        int ms = Choices[Math.Max(0, Math.Min(Choices.Length - 1, choice))];
        return !visible && !onAc && !gpuLoop ? Math.Max(ms, SlowMs) : ms;
    }

    // Saniye sayaci before'dan after'a ilerlerken period'un bir kati gecildi mi
    public static bool Crossed(int before, int after, int period)
    {
        return before / period != after / period;
    }
}
