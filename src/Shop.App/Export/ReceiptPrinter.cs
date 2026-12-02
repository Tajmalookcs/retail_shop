using Shop.App.Data;
#if WINDOWS
using System.Runtime.InteropServices;
#endif
#if ANDROID
using Android.Bluetooth;
#endif

namespace Shop.App.Export;

public record PrinterChoice(string Name, string Id);

/// <summary>
/// Sends raw ESC/POS bytes to the receipt printer.
/// Windows: any installed printer (USB / network thermal printer with its Windows driver).
/// Android: a paired Bluetooth thermal printer.
/// </summary>
public static class ReceiptPrinter
{
    /// <summary>True when a real receipt (thermal) printer is chosen.</summary>
    public static bool IsSet => AppSettings.PrinterId.Length > 0 && !IsVirtual(AppSettings.PrinterName);

    /// <summary>
    /// "Printers" that make files (Microsoft Print to PDF, XPS, OneNote, Fax) can't take receipt-printer
    /// commands; sending them raw data makes broken files. For those, the app opens the PDF instead.
    /// </summary>
    public static bool IsVirtual(string name) =>
        new[] { "PDF", "XPS", "OneNote", "Fax", "Send To" }.Any(w => name.Contains(w, StringComparison.OrdinalIgnoreCase));

    public static string Hint =>
        DeviceInfo.Platform == DevicePlatform.Android
            ? "Pair the printer in Android Bluetooth settings first, then choose it here."
            : "Install the thermal printer's Windows driver first (it then appears in Windows Printers), then choose it here. " +
              "PDF printers are not listed: without a thermal printer, Print opens the receipt as a PDF that you can save or print on any printer.";

    public static async Task<List<PrinterChoice>> ListAsync()
    {
#if WINDOWS
        await Task.CompletedTask;
        return Win.ListPrinters().Where(n => !IsVirtual(n)).Select(n => new PrinterChoice(n, n)).ToList();
#elif ANDROID
        if (!await EnsureBluetoothPermission()) throw new InvalidOperationException("Bluetooth permission is needed to use the printer.");
        var adapter = Adapter() ?? throw new InvalidOperationException("This phone has no Bluetooth.");
        if (!adapter.IsEnabled) throw new InvalidOperationException("Please turn on Bluetooth.");
        return (adapter.BondedDevices ?? new List<BluetoothDevice>())
            .Select(d => new PrinterChoice(d.Name ?? d.Address ?? "Printer", d.Address ?? "")).ToList();
#else
        await Task.CompletedTask;
        return new List<PrinterChoice>();
#endif
    }

    public static async Task PrintAsync(byte[] data)
    {
        if (!IsSet) throw new InvalidOperationException("No receipt printer is chosen. Go to Settings → Receipt printer.");
#if WINDOWS
        await Task.Run(() => Win.SendRaw(AppSettings.PrinterId, data));
#elif ANDROID
        if (!await EnsureBluetoothPermission()) throw new InvalidOperationException("Bluetooth permission is needed to print.");
        var adapter = Adapter() ?? throw new InvalidOperationException("This phone has no Bluetooth.");
        if (!adapter.IsEnabled) throw new InvalidOperationException("Please turn on Bluetooth.");
        var device = adapter.BondedDevices?.FirstOrDefault(d => d.Address == AppSettings.PrinterId)
                     ?? throw new InvalidOperationException("The chosen printer is not paired any more. Choose it again in Settings.");
        await Task.Run(async () =>
        {
            adapter.CancelDiscovery();
            using var socket = device.CreateRfcommSocketToServiceRecord(Java.Util.UUID.FromString("00001101-0000-1000-8000-00805F9B34FB"))
                               ?? throw new InvalidOperationException("Could not open the printer connection.");
            await socket.ConnectAsync();
            var stream = socket.OutputStream ?? throw new InvalidOperationException("Printer connection failed.");
            // Send in small pieces; cheap printers have tiny buffers.
            for (int i = 0; i < data.Length; i += 512)
            {
                await stream.WriteAsync(data.AsMemory(i, Math.Min(512, data.Length - i)));
                await stream.FlushAsync();
                await Task.Delay(20);
            }
            await Task.Delay(300);
            socket.Close();
        });
#else
        await Task.CompletedTask;
        throw new PlatformNotSupportedException();
#endif
    }

#if ANDROID
    private static BluetoothAdapter? Adapter() =>
        (Android.App.Application.Context.GetSystemService(Android.Content.Context.BluetoothService) as BluetoothManager)?.Adapter;

    private class BluetoothConnect : Permissions.BasePlatformPermission
    {
        public override (string androidPermission, bool isRuntime)[] RequiredPermissions =>
            OperatingSystem.IsAndroidVersionAtLeast(31)
                ? new[] { (Android.Manifest.Permission.BluetoothConnect, true) }
                : Array.Empty<(string, bool)>();
    }

    private static async Task<bool> EnsureBluetoothPermission()
    {
        if (!OperatingSystem.IsAndroidVersionAtLeast(31)) return true;
        var status = await MainThread.InvokeOnMainThreadAsync(() => Permissions.RequestAsync<BluetoothConnect>());
        return status == PermissionStatus.Granted;
    }
#endif

#if WINDOWS
    private static class Win
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct DOC_INFO_1
        {
            public string pDocName;
            public string? pOutputFile;
            public string pDatatype;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct PRINTER_INFO_4
        {
            public IntPtr pPrinterName;
            public IntPtr pServerName;
            public int Attributes;
        }

        [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool OpenPrinter(string pPrinterName, out IntPtr phPrinter, IntPtr pDefault);
        [DllImport("winspool.drv", SetLastError = true)]
        private static extern bool ClosePrinter(IntPtr hPrinter);
        [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern int StartDocPrinter(IntPtr hPrinter, int level, ref DOC_INFO_1 pDocInfo);
        [DllImport("winspool.drv", SetLastError = true)]
        private static extern bool EndDocPrinter(IntPtr hPrinter);
        [DllImport("winspool.drv", SetLastError = true)]
        private static extern bool StartPagePrinter(IntPtr hPrinter);
        [DllImport("winspool.drv", SetLastError = true)]
        private static extern bool EndPagePrinter(IntPtr hPrinter);
        [DllImport("winspool.drv", SetLastError = true)]
        private static extern bool WritePrinter(IntPtr hPrinter, byte[] pBytes, int dwCount, out int dwWritten);
        [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool EnumPrinters(int flags, string? name, int level, IntPtr pPrinterEnum, int cbBuf, out int pcbNeeded, out int pcReturned);

        public static List<string> ListPrinters()
        {
            const int Local = 2, Connections = 4;
            EnumPrinters(Local | Connections, null, 4, IntPtr.Zero, 0, out var needed, out _);
            if (needed <= 0) return new List<string>();
            var buffer = Marshal.AllocHGlobal(needed);
            try
            {
                if (!EnumPrinters(Local | Connections, null, 4, buffer, needed, out _, out var count)) return new List<string>();
                var size = Marshal.SizeOf<PRINTER_INFO_4>();
                var list = new List<string>();
                for (int i = 0; i < count; i++)
                {
                    var info = Marshal.PtrToStructure<PRINTER_INFO_4>(buffer + i * size);
                    var name = Marshal.PtrToStringUni(info.pPrinterName);
                    if (!string.IsNullOrEmpty(name)) list.Add(name);
                }
                return list.OrderBy(n => n).ToList();
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }

        public static void SendRaw(string printer, byte[] data)
        {
            if (!OpenPrinter(printer, out var h, IntPtr.Zero))
                throw new InvalidOperationException($"Could not open printer \"{printer}\". Is it switched on and connected?");
            try
            {
                var doc = new DOC_INFO_1 { pDocName = "Receipt", pOutputFile = null, pDatatype = "RAW" };
                if (StartDocPrinter(h, 1, ref doc) == 0) throw new InvalidOperationException("The printer refused the job.");
                StartPagePrinter(h);
                WritePrinter(h, data, data.Length, out _);
                EndPagePrinter(h);
                EndDocPrinter(h);
            }
            finally
            {
                ClosePrinter(h);
            }
        }
    }
#endif
}
