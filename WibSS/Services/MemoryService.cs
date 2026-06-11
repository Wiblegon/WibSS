using System;
using System.Runtime.InteropServices;

namespace WibSS.Services
{
    /// <summary>
    /// Boşta bellek kullanımını düşük tutar. WPF açılışta büyük bir çalışma kümesi
    /// (working set) ayırır; çöp toplama + SetProcessWorkingSetSize ile kullanılmayan
    /// sayfalar işletim sistemine iade edilir. Pencereler kapandığında ve belirli
    /// aralıklarla çağrılır.
    /// </summary>
    public static class MemoryService
    {
        [DllImport("kernel32.dll")]
        private static extern IntPtr GetCurrentProcess();

        [DllImport("kernel32.dll")]
        private static extern bool SetProcessWorkingSetSize(IntPtr hProcess,
            IntPtr dwMinimumWorkingSetSize, IntPtr dwMaximumWorkingSetSize);

        public static void Trim()
        {
            try
            {
                GC.Collect(2, GCCollectionMode.Forced, blocking: true, compacting: true);
                GC.WaitForPendingFinalizers();
                GC.Collect(2, GCCollectionMode.Forced, blocking: true, compacting: true);

                // Kullanılmayan bellek sayfalarını işletim sistemine geri ver
                SetProcessWorkingSetSize(GetCurrentProcess(),
                    new IntPtr(-1), new IntPtr(-1));
            }
            catch { /* bellek kırpma kritik değil */ }
        }
    }
}
